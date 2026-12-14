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
        internal const int MaximumObstacles = 64;
        internal const int ThreadGroupSize = 4;
        internal const GraphicsFormat Format = GraphicsFormat.R16G16_SFloat;
        internal const int ParameterCount = 7;
        private const float MaximumDeltaTime = 0.1f;
        private const float Half = 0.5f;
        private const float ObstacleMargin = 1.5f;
        private const string KernelName = "Simulate";
        private const string FieldName = "RetroPSX.FogField";

        private readonly ComputeShader shader;
        private readonly int kernel;
        private readonly RenderTexture[] textures = new RenderTexture[2];
        private readonly RTHandle[] handles = new RTHandle[2];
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
        private NativeArray<RetroFogObstacleData> obstacleData;
        private GraphicsBuffer obstacles;
        private int current;
        private bool hasPrevious;
        private Vector3 origin;
        private float cellSize = 1f;
        private int lastFrame = -1;
        private int lastGameFrame = int.MinValue;
        private float lastTime;

        internal RetroFogSimulation(ComputeShader shader)
        {
            this.shader = shader;
            kernel = shader != null && shader.HasKernel(KernelName) ? shader.FindKernel(KernelName) : -1;
        }

        internal bool IsSupported => kernel >= 0 && SystemInfo.supportsComputeShaders && SystemInfo.supports3DRenderTextures;
        internal bool IsReady => lastFrame >= 0 && textures[current] != null;
        internal ComputeShader Shader => shader;
        internal int Kernel => kernel;
        internal RTHandle Previous => handles[1 - current];
        internal RTHandle Current => handles[current];
        internal RenderTexture PreviousTexture => textures[1 - current];
        internal RenderTexture CurrentTexture => textures[current];
        internal GraphicsBuffer Obstacles => obstacles;
        internal int ObstacleCount { get; private set; }
        internal int[] ParameterIds => parameterIds;
        internal Vector4[] Parameters => parameters;
        internal Vector4 GridOrigin => new(origin.x, origin.y, origin.z, cellSize);
        internal Vector4 GridSize => new(Width, Height, Depth, IsReady ? 1f : 0f);
        internal static Vector3Int ThreadGroups => new(Width / ThreadGroupSize, Height / ThreadGroupSize, Depth / ThreadGroupSize);

        internal bool ShouldSimulate(CameraType type, int frame)
        {
            if (type == CameraType.Game)
                lastGameFrame = frame;
            if (frame == lastFrame)
                return false;
            return type == CameraType.Game || (type == CameraType.SceneView && frame - lastGameFrame > 1);
        }

        internal void Prepare(Vector3 anchor, RetroFogProfile fog, float time, int frame, List<RetroFogObstacle> items)
        {
            EnsureResources();
            float deltaTime = lastFrame >= 0 ? Mathf.Clamp(time - lastTime, 0f, MaximumDeltaTime) : 0f;
            Vector3 previousOrigin = origin;
            bool valid = hasPrevious && Mathf.Approximately(cellSize, fog.CellSize);
            cellSize = fog.CellSize;
            Vector3 extent = new Vector3(Width, Height, Depth) * cellSize;
            Vector3 corner = anchor - extent * Half;
            origin = new Vector3(Mathf.Floor(corner.x / cellSize), Mathf.Floor(corner.y / cellSize), Mathf.Floor(corner.z / cellSize)) * cellSize;
            current = 1 - current;

            int count = 0;
            if (items != null)
            {
                for (int index = 0; index < items.Count; index++)
                {
                    RetroFogObstacle item = items[index];
                    if (item == null || !item.isActiveAndEnabled)
                        continue;
                    RetroFogObstacleData data = item.Capture(deltaTime);
                    if (count < MaximumObstacles && Overlaps(data, extent))
                        obstacleData[count++] = data;
                }
            }
            if (count > 0)
                obstacles.SetData(obstacleData, 0, 0, count);
            ObstacleCount = count;

            Vector3 wind = fog.WindVelocity;
            parameters[0] = GridOrigin;
            parameters[1] = new Vector4(Width, Height, Depth, valid ? 1f : 0f);
            parameters[2] = new Vector4(previousOrigin.x, previousOrigin.y, previousOrigin.z, deltaTime);
            parameters[3] = new Vector4(wind.x, wind.y, wind.z, time);
            parameters[4] = new Vector4(fog.NoiseScale, fog.NoiseStrength, fog.Turbulence, fog.Recovery);
            parameters[5] = new Vector4(fog.BaseHeight, fog.HeightFalloff, count, 0f);
            parameters[6] = new Vector4(fog.MotionReaction, fog.ObstacleReaction, 0f, 0f);

            hasPrevious = true;
            lastFrame = frame;
            lastTime = time;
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
            for (int index = 0; index < textures.Length; index++)
            {
                handles[index]?.Release();
                handles[index] = null;
                CoreUtils.Destroy(textures[index]);
                textures[index] = null;
            }
            obstacles?.Release();
            obstacles = null;
            if (obstacleData.IsCreated)
                obstacleData.Dispose();
            hasPrevious = false;
            lastFrame = -1;
        }

        private bool Overlaps(RetroFogObstacleData data, Vector3 extent)
        {
            Vector4 size = data.HalfExtentsBlockFog;
            float reach = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * ObstacleMargin + cellSize;
            Vector4 position = data.PositionShape;
            return position.x > origin.x - reach && position.x < origin.x + extent.x + reach
                && position.y > origin.y - reach && position.y < origin.y + extent.y + reach
                && position.z > origin.z - reach && position.z < origin.z + extent.z + reach;
        }

        private void EnsureResources()
        {
            if (!obstacleData.IsCreated)
                obstacleData = new NativeArray<RetroFogObstacleData>(MaximumObstacles, Allocator.Persistent);
            obstacles ??= new GraphicsBuffer(GraphicsBuffer.Target.Structured, MaximumObstacles, RetroFogObstacleData.Stride);
            for (int index = 0; index < textures.Length; index++)
            {
                if (textures[index] != null && textures[index].IsCreated())
                    continue;
                handles[index]?.Release();
                CoreUtils.Destroy(textures[index]);
                var descriptor = new RenderTextureDescriptor(Width, Height, Format, GraphicsFormat.None)
                {
                    dimension = TextureDimension.Tex3D,
                    volumeDepth = Depth,
                    enableRandomWrite = true,
                    msaaSamples = 1,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                var texture = new RenderTexture(descriptor)
                {
                    name = FieldName,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                texture.Create();
                textures[index] = texture;
                handles[index] = RTHandles.Alloc(texture);
                hasPrevious = false;
            }
        }
    }
}
