using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace RetroPSX.Rendering
{
    internal sealed class RetroFogSimulation : IDisposable
    {
        internal const int Width = 64;
        internal const int Height = 32;
        internal const int Depth = 64;
        internal const int LocalWidth = 32;
        internal const int LocalHeight = 16;
        internal const int LocalDepth = 32;
        internal const int LocalSlots = 16;
        internal const int MaximumObstacles = 64;
        internal const int ThreadGroupSize = 4;
        internal const GraphicsFormat Format = GraphicsFormat.R16G16_SFloat;
        internal const GraphicsFormat LocalFormat = GraphicsFormat.R16_SFloat;
        internal const int ParameterCount = 7;
        private const float MaximumDeltaTime = 0.1f;
        private const float Half = 0.5f;
        private const float ObstacleMargin = 1.5f;
        private const int NeverSimulated = int.MinValue;
        private const string KernelName = "Simulate";
        private const string LocalKernelName = "SimulateLocal";
        private const string FieldName = "RetroPSX.FogField";
        private const string LocalFieldName = "RetroPSX.LocalFogField";

        private readonly ComputeShader shader;
        private readonly int kernel;
        private readonly int localKernel;
        private readonly RenderTexture[] textures = new RenderTexture[2];
        private readonly RTHandle[] handles = new RTHandle[2];
        private readonly RenderTexture[] localTextures = new RenderTexture[2];
        private readonly RTHandle[] localHandles = new RTHandle[2];
        private readonly RetroLocalFogVolume[] slotOwners = new RetroLocalFogVolume[LocalSlots];
        private readonly int[] slotFrames = new int[LocalSlots];
        private readonly int[] parameterIds =
        {
            RetroPSXShaderIDs.FogGridOrigin,
            RetroPSXShaderIDs.FogGridSize,
            RetroPSXShaderIDs.FogPreviousOrigin,
            RetroPSXShaderIDs.FogWind,
            RetroPSXShaderIDs.FogNoise,
            RetroPSXShaderIDs.FogShape,
            RetroPSXShaderIDs.FogReaction
        };
        private readonly Vector4[] parameters = new Vector4[ParameterCount];
        private NativeArray<RetroFogObstacleData> captured;
        private NativeArray<RetroFogObstacleData> obstacleData;
        private GraphicsBuffer obstacles;
        private int capturedCount;
        private int current;
        private int localCurrent;
        private bool hasPrevious;
        private bool globalPrepared;
        private bool globalReady;
        private Vector3 origin;
        private Vector3 gridAnchor;
        private float cellSize = 1f;
        private int lastFrame = -1;
        private int previousStepFrame = NeverSimulated;
        private int lastGameFrame = int.MinValue;
        private float lastTime;
        private float deltaTime;
        private float time;
        private int revision = int.MinValue;
        private bool revisionChanged;

        internal RetroFogSimulation(ComputeShader shader)
        {
            this.shader = shader;
            kernel = shader != null && shader.HasKernel(KernelName) ? shader.FindKernel(KernelName) : -1;
            localKernel = shader != null && shader.HasKernel(LocalKernelName) ? shader.FindKernel(LocalKernelName) : -1;
            ResetSlots();
        }

        internal bool IsSupported => kernel >= 0 && SystemInfo.supportsComputeShaders && SystemInfo.supports3DRenderTextures;
        internal bool IsLocalSupported => localKernel >= 0 && SystemInfo.supportsComputeShaders && SystemInfo.supports3DRenderTextures;
        internal bool IsReady => globalReady && textures[current] != null;
        internal bool IsLocalReady => localTextures[localCurrent] != null;
        internal ComputeShader Shader => shader;
        internal int Kernel => kernel;
        internal int LocalKernel => localKernel;
        internal RTHandle Previous => handles[1 - current];
        internal RTHandle Current => handles[current];
        internal RenderTexture PreviousTexture => textures[1 - current];
        internal RenderTexture CurrentTexture => textures[current];
        internal RTHandle LocalPrevious => localHandles[1 - localCurrent];
        internal RTHandle LocalCurrent => localHandles[localCurrent];
        internal RenderTexture LocalCurrentTexture => localTextures[localCurrent];
        internal GraphicsBuffer Obstacles => obstacles;
        internal int ObstacleCount { get; private set; }
        internal int[] ParameterIds => parameterIds;
        internal Vector4[] Parameters => parameters;
        internal Vector4 LocalParameters { get; private set; }
        internal float Time => time;
        internal Vector4 GridOrigin => new(origin.x, origin.y, origin.z, cellSize);
        internal Vector4 GridAnchor => new(gridAnchor.x, gridAnchor.y, gridAnchor.z, 0f);
        internal Vector4 GridSize => new(Width, Height, Depth, IsReady ? 1f : 0f);
        internal static Vector3Int ThreadGroups => new(Width / ThreadGroupSize, Height / ThreadGroupSize, Depth / ThreadGroupSize);
        internal static Vector3Int LocalThreadGroups(int volumes) =>
            new(LocalWidth / ThreadGroupSize, LocalHeight / ThreadGroupSize, LocalDepth * volumes / ThreadGroupSize);

        internal bool ShouldSimulate(CameraType type, int frame)
        {
            if (type == CameraType.Game)
                lastGameFrame = frame;
            if (frame == lastFrame)
                return false;
            return type == CameraType.Game || (type == CameraType.SceneView && frame - lastGameFrame > 1);
        }

        internal void Prepare(Vector3 anchor, RetroFogProfile fog, float currentTime, int frame, List<RetroFogObstacle> items)
        {
            Step(currentTime, frame, items);
            PrepareGlobal(anchor, fog);
            CommitObstacles(default, 0);
        }

        internal void Step(float currentTime, int frame, List<RetroFogObstacle> items)
        {
            EnsureObstacleResources();
            deltaTime = lastFrame >= 0 ? Mathf.Clamp(currentTime - lastTime, 0f, MaximumDeltaTime) : 0f;
            revisionChanged = revision != RetroPSXRevision.Value;
            revision = RetroPSXRevision.Value;
            if (revisionChanged)
                hasPrevious = false;
            previousStepFrame = lastFrame;
            lastFrame = frame;
            lastTime = currentTime;
            time = currentTime;
            globalPrepared = false;

            capturedCount = 0;
            if (items == null)
                return;
            for (int index = 0; index < items.Count; index++)
            {
                RetroFogObstacle item = items[index];
                if (item == null || !item.isActiveAndEnabled)
                    continue;
                RetroFogObstacleData data = item.Capture(deltaTime);
                if (capturedCount < MaximumObstacles)
                    captured[capturedCount++] = data;
            }
        }

        internal void PrepareGlobal(Vector3 anchor, RetroFogProfile fog)
        {
            EnsureGlobalResources();
            Vector3 previousOrigin = origin;
            bool valid = hasPrevious && Mathf.Approximately(cellSize, fog.CellSize);
            cellSize = fog.CellSize;
            Vector3 extent = new Vector3(Width, Height, Depth) * cellSize;
            gridAnchor = anchor;
            Vector3 corner = anchor - extent * Half;
            origin = new Vector3(Mathf.Floor(corner.x / cellSize), Mathf.Floor(corner.y / cellSize), Mathf.Floor(corner.z / cellSize)) * cellSize;
            current = 1 - current;

            Vector3 wind = fog.WindVelocity;
            parameters[0] = GridOrigin;
            parameters[1] = new Vector4(Width, Height, Depth, valid ? 1f : 0f);
            parameters[2] = new Vector4(previousOrigin.x, previousOrigin.y, previousOrigin.z, deltaTime);
            parameters[3] = new Vector4(wind.x, wind.y, wind.z, time);
            parameters[4] = new Vector4(fog.NoiseScale, fog.NoiseStrength, fog.Turbulence, fog.Recovery);
            parameters[5] = new Vector4(fog.BaseHeight, fog.HeightFalloff, 0f, 0f);
            parameters[6] = new Vector4(fog.MotionReaction, fog.ObstacleReaction, 0f, 0f);
            hasPrevious = true;
            globalPrepared = true;
            globalReady = true;
        }

        internal void PrepareLocal()
        {
            EnsureLocalResources();
            localCurrent = 1 - localCurrent;
        }

        internal float ResolveSlot(RetroLocalFogVolume volume, bool simulate, out bool fresh)
        {
            fresh = false;
            if (!IsLocalSupported || volume == null)
                return RetroLocalFogVolume.NoSlot;
            int slot = FindSlot(volume);
            if (!simulate)
                return slot >= 0 && slotFrames[slot] == lastFrame && IsLocalReady ? slot : RetroLocalFogVolume.NoSlot;
            if (slot < 0)
            {
                slot = ClaimSlot();
                if (slot < 0)
                    return RetroLocalFogVolume.NoSlot;
                slotOwners[slot] = volume;
            }
            fresh = revisionChanged || slotFrames[slot] != previousStepFrame;
            slotFrames[slot] = lastFrame;
            return slot;
        }

        internal void CommitObstacles(NativeArray<RetroLocalFogVolumeData> locals, int localCount)
        {
            int count = 0;
            Vector3 extent = new Vector3(Width, Height, Depth) * cellSize;
            for (int index = 0; index < capturedCount; index++)
            {
                RetroFogObstacleData data = captured[index];
                if ((globalPrepared && OverlapsGrid(data, extent)) || OverlapsLocal(data, locals, localCount))
                    obstacleData[count++] = data;
            }
            if (count > 0)
                obstacles.SetData(obstacleData, 0, 0, count);
            ObstacleCount = count;
            Vector4 shape = parameters[5];
            shape.z = count;
            parameters[5] = shape;
            LocalParameters = new Vector4(localCount, deltaTime, time, count);
        }

        internal void DispatchImmediate()
        {
            for (int index = 0; index < ParameterCount; index++)
                shader.SetVector(parameterIds[index], parameters[index]);
            shader.SetTexture(kernel, RetroPSXShaderIDs.FogPrevious, PreviousTexture);
            shader.SetTexture(kernel, RetroPSXShaderIDs.FogCurrent, CurrentTexture);
            shader.SetBuffer(kernel, RetroPSXShaderIDs.FogObstacles, obstacles);
            Vector3Int groups = ThreadGroups;
            shader.Dispatch(kernel, groups.x, groups.y, groups.z);
        }

        public void Dispose()
        {
            ReleaseTextures(textures, handles);
            ReleaseTextures(localTextures, localHandles);
            obstacles?.Release();
            obstacles = null;
            if (obstacleData.IsCreated)
                obstacleData.Dispose();
            if (captured.IsCreated)
                captured.Dispose();
            hasPrevious = false;
            globalReady = false;
            lastFrame = -1;
            ResetSlots();
        }

        private int FindSlot(RetroLocalFogVolume volume)
        {
            for (int slot = 0; slot < LocalSlots; slot++)
                if (ReferenceEquals(slotOwners[slot], volume))
                    return slot;
            return -1;
        }

        private int ClaimSlot()
        {
            int best = -1;
            int oldest = int.MaxValue;
            for (int slot = 0; slot < LocalSlots; slot++)
            {
                if (slotOwners[slot] == null)
                    return slot;
                int frame = slotFrames[slot];
                if (frame != lastFrame && frame < oldest)
                {
                    oldest = frame;
                    best = slot;
                }
            }
            return best;
        }

        private void ResetSlots()
        {
            for (int slot = 0; slot < LocalSlots; slot++)
            {
                slotOwners[slot] = null;
                slotFrames[slot] = NeverSimulated;
            }
        }

        private bool OverlapsGrid(RetroFogObstacleData data, Vector3 extent)
        {
            float reach = Reach(data) + cellSize;
            Vector4 position = data.PositionShape;
            return position.x > origin.x - reach && position.x < origin.x + extent.x + reach
                && position.y > origin.y - reach && position.y < origin.y + extent.y + reach
                && position.z > origin.z - reach && position.z < origin.z + extent.z + reach;
        }

        private static bool OverlapsLocal(RetroFogObstacleData data, NativeArray<RetroLocalFogVolumeData> locals, int localCount)
        {
            float reach = Reach(data);
            Vector4 position = data.PositionShape;
            for (int index = 0; index < localCount; index++)
            {
                Vector4 sphere = locals[index].PositionRadius;
                float dx = position.x - sphere.x;
                float dy = position.y - sphere.y;
                float dz = position.z - sphere.z;
                float limit = sphere.w + reach;
                if (dx * dx + dy * dy + dz * dz < limit * limit)
                    return true;
            }
            return false;
        }

        private static float Reach(RetroFogObstacleData data)
        {
            Vector4 size = data.HalfExtentsBlockFog;
            return Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * ObstacleMargin;
        }

        private void EnsureObstacleResources()
        {
            if (!captured.IsCreated)
                captured = new NativeArray<RetroFogObstacleData>(MaximumObstacles, Allocator.Persistent);
            if (!obstacleData.IsCreated)
                obstacleData = new NativeArray<RetroFogObstacleData>(MaximumObstacles, Allocator.Persistent);
            obstacles ??= new GraphicsBuffer(GraphicsBuffer.Target.Structured, MaximumObstacles, RetroFogObstacleData.Stride);
        }

        private void EnsureGlobalResources()
        {
            if (EnsureTextures(textures, handles, Width, Height, Depth, Format, FieldName))
                hasPrevious = false;
        }

        private void EnsureLocalResources()
        {
            if (EnsureTextures(localTextures, localHandles, LocalWidth, LocalHeight, LocalDepth * LocalSlots, LocalFormat, LocalFieldName))
                ResetSlots();
        }

        private static bool EnsureTextures(RenderTexture[] targets, RTHandle[] targetHandles, int width, int height, int depth, GraphicsFormat format, string name)
        {
            bool created = false;
            for (int index = 0; index < targets.Length; index++)
            {
                if (targets[index] != null && targets[index].IsCreated())
                    continue;
                targetHandles[index]?.Release();
                CoreUtils.Destroy(targets[index]);
                var descriptor = new RenderTextureDescriptor(width, height, format, GraphicsFormat.None)
                {
                    dimension = TextureDimension.Tex3D,
                    volumeDepth = depth,
                    enableRandomWrite = true,
                    msaaSamples = 1,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                var texture = new RenderTexture(descriptor)
                {
                    name = name,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                texture.Create();
                targets[index] = texture;
                targetHandles[index] = RTHandles.Alloc(texture);
                created = true;
            }
            return created;
        }

        private static void ReleaseTextures(RenderTexture[] targets, RTHandle[] targetHandles)
        {
            for (int index = 0; index < targets.Length; index++)
            {
                targetHandles[index]?.Release();
                targetHandles[index] = null;
                CoreUtils.Destroy(targets[index]);
                targets[index] = null;
            }
        }
    }
}
