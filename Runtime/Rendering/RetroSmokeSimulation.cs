using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace RetroPSX.Rendering
{
    internal enum RetroSmokeTier
    {
        Released,
        Frozen,
        Reduced,
        Full
    }

    internal interface IRetroSmokeCommands
    {
        void SetTexture(ComputeShader shader, int kernel, int nameID, int texture);
        void SetBuffer(ComputeShader shader, int kernel, int nameID, GraphicsBuffer buffer);
        void SetVector(ComputeShader shader, int nameID, Vector4 value);
        void Dispatch(ComputeShader shader, int kernel, Vector3Int groups);
    }

    internal sealed class RetroSmokeClock
    {
        internal const float TickRate = 30f;
        internal const float TickInterval = 1f / TickRate;
        private const float MaximumDelta = 0.25f;

        private float accumulator;

        internal int Ticks { get; private set; }

        internal bool Advance(float deltaTime)
        {
            if (deltaTime <= 0f)
                return false;
            accumulator += Mathf.Min(deltaTime, MaximumDelta);
            if (accumulator < TickInterval)
                return false;
            accumulator = Mathf.Min(accumulator - TickInterval, TickInterval);
            Ticks++;
            return true;
        }

        internal void Reset()
        {
            accumulator = 0f;
            Ticks = 0;
        }
    }

    internal sealed class RetroSmokeAtlas : IDisposable
    {
        internal const int Slots = 4;
        internal const int TextureCount = 9;
        internal const int Velocity = 0;
        internal const int Density = 2;
        internal const int Pressure = 4;
        internal const int Divergence = 6;
        internal const int Curl = 7;
        internal const int Solid = 8;
        private static readonly GraphicsFormat[] Formats =
        {
            GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormat.R16G16B16A16_SFloat,
            GraphicsFormat.R16G16_SFloat, GraphicsFormat.R16G16_SFloat,
            GraphicsFormat.R32_SFloat, GraphicsFormat.R32_SFloat,
            GraphicsFormat.R32_SFloat, GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormat.R16G16B16A16_SFloat
        };
        private static readonly string[] Names =
        {
            "Velocity0", "Velocity1", "Density0", "Density1", "Pressure0", "Pressure1", "Divergence", "Curl", "Solid"
        };

        internal readonly RetroSmokeMode Mode;
        internal readonly RetroSmokeVolume[] Owners = new RetroSmokeVolume[Slots];
        internal readonly bool[] Fresh = new bool[Slots];
        internal readonly RetroSmokeTier[] Tiers = new RetroSmokeTier[Slots];
        private readonly RenderTexture[] textures = new RenderTexture[TextureCount];
        private readonly RTHandle[] handles = new RTHandle[TextureCount];
        private readonly string prefix;

        internal RetroSmokeAtlas(RetroSmokeMode mode)
        {
            Mode = mode;
            prefix = mode == RetroSmokeMode.Plume ? "RetroPSX.SmokePlume." : "RetroPSX.SmokeMist.";
        }

        internal int Resolution { get; private set; }
        internal int Current { get; private set; }
        internal bool Dispatch { get; set; }
        internal bool IsAllocated => textures[0] != null && textures[0].IsCreated();
        internal Vector3Int Dimensions => Mode == RetroSmokeMode.Plume
            ? new Vector3Int(Resolution, Resolution, Resolution * Slots)
            : new Vector3Int(Resolution, Resolution, Slots);
        internal Vector3Int ThreadGroups
        {
            get
            {
                Vector3Int dimensions = Dimensions;
                int size = RetroSmokeSimulation.ThreadGroupSize;
                return new Vector3Int(dimensions.x / size, dimensions.y / size, Mathf.Max(1, dimensions.z / size));
            }
        }

        internal RenderTexture Texture(int index) => textures[index];
        internal RTHandle Handle(int index) => handles[index];
        internal RenderTexture CurrentDensity => textures[Density + Current];

        internal int FindSlot(RetroSmokeVolume volume)
        {
            if (volume == null)
                return -1;
            for (int slot = 0; slot < Slots; slot++)
                if (ReferenceEquals(Owners[slot], volume))
                    return slot;
            return -1;
        }

        internal int Claim(RetroSmokeTier tier)
        {
            int best = -1;
            RetroSmokeTier lowest = tier;
            for (int slot = 0; slot < Slots; slot++)
            {
                if (Owners[slot] == null)
                    return slot;
                if (Tiers[slot] < lowest)
                {
                    lowest = Tiers[slot];
                    best = slot;
                }
            }
            return best;
        }

        internal void Assign(int slot, RetroSmokeVolume volume, RetroSmokeTier tier)
        {
            Owners[slot] = volume;
            Tiers[slot] = tier;
            Fresh[slot] = true;
        }

        internal void Clear(int slot)
        {
            Owners[slot] = null;
            Tiers[slot] = RetroSmokeTier.Released;
            Fresh[slot] = false;
        }

        internal int RequiredResolution()
        {
            int required = 0;
            for (int slot = 0; slot < Slots; slot++)
                if (Owners[slot] != null)
                    required = Mathf.Max(required, Owners[slot].GridResolution);
            return required;
        }

        internal bool Ensure(int resolution)
        {
            if (resolution <= 0 || (IsAllocated && resolution <= Resolution))
                return false;
            Resolution = Mathf.Max(resolution, Resolution);
            ReleaseTextures();
            Vector3Int dimensions = Dimensions;
            for (int index = 0; index < TextureCount; index++)
            {
                var descriptor = new RenderTextureDescriptor(dimensions.x, dimensions.y, Formats[index], GraphicsFormat.None)
                {
                    dimension = TextureDimension.Tex3D,
                    volumeDepth = dimensions.z,
                    enableRandomWrite = true,
                    msaaSamples = 1,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                var texture = new RenderTexture(descriptor)
                {
                    name = prefix + Names[index],
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                texture.Create();
                textures[index] = texture;
                handles[index] = RTHandles.Alloc(texture);
            }
            Current = 0;
            for (int slot = 0; slot < Slots; slot++)
                Fresh[slot] = Owners[slot] != null;
            return true;
        }

        internal int BeginStep()
        {
            int read = Current;
            Current = 1 - Current;
            return read;
        }

        public void Dispose()
        {
            ReleaseTextures();
            Resolution = 0;
            Current = 0;
            Dispatch = false;
            for (int slot = 0; slot < Slots; slot++)
                Clear(slot);
        }

        private void ReleaseTextures()
        {
            for (int index = 0; index < TextureCount; index++)
            {
                handles[index]?.Release();
                handles[index] = null;
                CoreUtils.Destroy(textures[index]);
                textures[index] = null;
            }
        }
    }

    internal sealed class RetroSmokeSimulation : IDisposable
    {
        internal const int MaximumEmitters = 32;
        internal const int MaximumDisturbers = 32;
        internal const int VisibleCapacity = 16;
        internal const int JacobiIterations = 16;
        internal const int ReducedInterval = 3;
        internal const int ThreadGroupSize = 4;
        internal const float NearDistance = 30f;
        internal const float ReleaseDistance = 80f;
        internal const int PlumeTextureOffset = 0;
        internal const int MistTextureOffset = RetroSmokeAtlas.TextureCount;
        private const float InfluenceMargin = 1.5f;
        private const float MaximumFrameDelta = 0.25f;
        private const int NeverSimulated = int.MinValue;
        private const int ObstaclesKernel = 0;
        private const int AdvectKernel = 1;
        private const int CurlKernel = 2;
        private const int ConfineKernel = 3;
        private const int DivergenceKernel = 4;
        private const int JacobiKernel = 5;
        private const int ProjectKernel = 6;
        internal static readonly string[] KernelNames =
        {
            "SmokeObstacles", "SmokeAdvect", "SmokeCurl", "SmokeConfine", "SmokeDivergence", "SmokeJacobi", "SmokeProject"
        };

        private readonly ComputeShader shader;
        private readonly int[] kernels = new int[7];
        private readonly RetroSmokeClock clock = new();
        private readonly bool kernelsFound;
        private NativeArray<RetroSmokeSlotData> slotData;
        private NativeArray<RetroSmokeEmitterData> emitterData;
        private NativeArray<RetroSmokeDisturberData> disturberData;
        private GraphicsBuffer slotBuffer;
        private GraphicsBuffer emitterBuffer;
        private GraphicsBuffer disturberBuffer;
        private int lastFrame = NeverSimulated;
        private int lastGameFrame = NeverSimulated;
        private int revision = int.MinValue;

        internal RetroSmokeSimulation(ComputeShader shader)
        {
            this.shader = shader;
            kernelsFound = shader != null;
            for (int index = 0; index < KernelNames.Length; index++)
            {
                kernels[index] = shader != null && shader.HasKernel(KernelNames[index]) ? shader.FindKernel(KernelNames[index]) : -1;
                kernelsFound &= kernels[index] >= 0;
            }
        }

        internal RetroSmokeAtlas Plume { get; } = new(RetroSmokeMode.Plume);
        internal RetroSmokeAtlas Mist { get; } = new(RetroSmokeMode.GroundMist);
        internal RetroSmokeClock Clock => clock;
        internal ComputeShader Shader => shader;
        internal bool IsSupported => kernelsFound && SystemInfo.supportsComputeShaders && SystemInfo.supports3DRenderTextures;
        internal bool Stepping { get; private set; }
        internal int EmitterCount { get; private set; }
        internal int DisturberCount { get; private set; }
        internal bool Dispatching => Plume.Dispatch || Mist.Dispatch;
        internal GraphicsBuffer SlotBuffer => slotBuffer;
        internal GraphicsBuffer EmitterBuffer => emitterBuffer;
        internal GraphicsBuffer DisturberBuffer => disturberBuffer;
        internal NativeArray<RetroSmokeSlotData> SlotData => slotData;
        internal NativeArray<RetroSmokeEmitterData> EmitterData => emitterData;
        internal NativeArray<RetroSmokeDisturberData> DisturberData => disturberData;
        internal Vector4 AtlasParameters => new(
            Plume.IsAllocated ? Plume.Resolution : 0f, RetroSmokeAtlas.Slots,
            Mist.IsAllocated ? Mist.Resolution : 0f, RetroSmokeAtlas.Slots);

        internal static RetroSmokeTier Classify(bool visible, float distance)
        {
            if (distance > ReleaseDistance)
                return RetroSmokeTier.Released;
            if (distance <= NearDistance)
                return visible ? RetroSmokeTier.Full : RetroSmokeTier.Reduced;
            return visible ? RetroSmokeTier.Reduced : RetroSmokeTier.Frozen;
        }

        internal static float DistanceTo(RetroSmokeVolume volume, Vector3 viewer) =>
            Mathf.Max(0f, Vector3.Distance(viewer, volume.WorldCenter) - volume.BoundingRadius);

        internal static float StepFor(RetroSmokeTier tier, int ticks, int slot)
        {
            if (tier == RetroSmokeTier.Full)
                return RetroSmokeClock.TickInterval;
            if (tier == RetroSmokeTier.Reduced && (ticks + slot) % ReducedInterval == 0)
                return RetroSmokeClock.TickInterval * ReducedInterval;
            return 0f;
        }

        internal RetroSmokeAtlas AtlasFor(RetroSmokeMode mode) => mode == RetroSmokeMode.Plume ? Plume : Mist;

        internal RenderTexture TextureAt(int index) =>
            index < MistTextureOffset ? Plume.Texture(index) : Mist.Texture(index - MistTextureOffset);

        internal bool ShouldSimulate(CameraType type, int frame)
        {
            if (type == CameraType.Game)
                lastGameFrame = frame;
            if (frame == lastFrame)
                return false;
            return type == CameraType.Game || (type == CameraType.SceneView && frame - lastGameFrame > 1);
        }

        internal void Update(
            Vector3 viewer,
            int frame,
            float deltaTime,
            float time,
            List<RetroSmokeVolume> volumes,
            List<RetroSmokeEmitter> emitters,
            List<RetroSmokeDisturber> disturbers)
        {
            EnsureBuffers();
            lastFrame = frame;
            deltaTime = Mathf.Clamp(deltaTime, 0f, MaximumFrameDelta);
            bool revisionChanged = revision != RetroPSXRevision.Value;
            revision = RetroPSXRevision.Value;
            bool tick = clock.Advance(deltaTime);

            if (disturbers != null)
                for (int index = 0; index < disturbers.Count; index++)
                    if (disturbers[index] != null && disturbers[index].isActiveAndEnabled)
                        disturbers[index].Track(deltaTime);

            Stepping = false;
            Assign(Plume, volumes, viewer, frame);
            Assign(Mist, volumes, viewer, frame);
            Build(Plume, 0, tick, time, revisionChanged);
            Build(Mist, RetroSmokeAtlas.Slots, tick, time, revisionChanged);
            Gather(emitters, disturbers);
        }

        internal int PackVisible(RetroSmokeVolume[] visible, int count, NativeArray<RetroSmokeVolumeData> output)
        {
            int packed = 0;
            for (int index = 0; index < count && packed < output.Length; index++)
            {
                RetroSmokeVolume volume = visible[index];
                if (volume == null)
                    continue;
                RetroSmokeAtlas atlas = AtlasFor(volume.Mode);
                int slot = atlas.IsAllocated ? atlas.FindSlot(volume) : -1;
                if (slot < 0 && volume.Mode == RetroSmokeMode.Plume)
                    continue;
                output[packed++] = volume.Pack(slot);
            }
            return packed;
        }

        internal void Record<T>(ref T commands) where T : struct, IRetroSmokeCommands
        {
            if (Plume.Dispatch)
                RecordAtlas(ref commands, Plume, 0, PlumeTextureOffset, Plume.BeginStep());
            if (Mist.Dispatch)
                RecordAtlas(ref commands, Mist, RetroSmokeAtlas.Slots, MistTextureOffset, Mist.BeginStep());
        }

        internal void RecordAtlas<T>(ref T commands, RetroSmokeAtlas atlas, int slotBase, int offset, int read) where T : struct, IRetroSmokeCommands
        {
            int write = 1 - read;
            commands.SetVector(shader, RetroPSXShaderIDs.SmokeSimParams,
                new Vector4(atlas.Resolution, RetroSmokeAtlas.Slots, atlas.Mode == RetroSmokeMode.GroundMist ? 1f : 0f, slotBase));
            commands.SetVector(shader, RetroPSXShaderIDs.SmokeCounts, new Vector4(EmitterCount, DisturberCount, 0f, 0f));
            for (int index = 0; index < kernels.Length; index++)
                commands.SetBuffer(shader, kernels[index], RetroPSXShaderIDs.SmokeSlots, slotBuffer);
            commands.SetBuffer(shader, kernels[ObstaclesKernel], RetroPSXShaderIDs.SmokeDisturbers, disturberBuffer);
            commands.SetBuffer(shader, kernels[AdvectKernel], RetroPSXShaderIDs.SmokeDisturbers, disturberBuffer);
            commands.SetBuffer(shader, kernels[AdvectKernel], RetroPSXShaderIDs.SmokeEmitters, emitterBuffer);
            Vector3Int groups = atlas.ThreadGroups;

            int kernel = kernels[ObstaclesKernel];
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeSolidOut, offset + RetroSmokeAtlas.Solid);
            commands.Dispatch(shader, kernel, groups);

            kernel = kernels[AdvectKernel];
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeVelocityIn, offset + RetroSmokeAtlas.Velocity + read);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeDensityIn, offset + RetroSmokeAtlas.Density + read);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeSolidIn, offset + RetroSmokeAtlas.Solid);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeVelocityOut, offset + RetroSmokeAtlas.Velocity + write);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeDensityOut, offset + RetroSmokeAtlas.Density + write);
            commands.Dispatch(shader, kernel, groups);

            kernel = kernels[CurlKernel];
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeVelocityIn, offset + RetroSmokeAtlas.Velocity + write);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeCurlOut, offset + RetroSmokeAtlas.Curl);
            commands.Dispatch(shader, kernel, groups);

            kernel = kernels[ConfineKernel];
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeVelocityIn, offset + RetroSmokeAtlas.Velocity + write);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeCurlIn, offset + RetroSmokeAtlas.Curl);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeVelocityOut, offset + RetroSmokeAtlas.Velocity + read);
            commands.Dispatch(shader, kernel, groups);

            kernel = kernels[DivergenceKernel];
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeVelocityIn, offset + RetroSmokeAtlas.Velocity + read);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeSolidIn, offset + RetroSmokeAtlas.Solid);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeDivergenceOut, offset + RetroSmokeAtlas.Divergence);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokePressureOut, offset + RetroSmokeAtlas.Pressure);
            commands.Dispatch(shader, kernel, groups);

            kernel = kernels[JacobiKernel];
            for (int iteration = 0; iteration < JacobiIterations; iteration++)
            {
                int source = iteration & 1;
                commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokePressureIn, offset + RetroSmokeAtlas.Pressure + source);
                commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeDivergenceIn, offset + RetroSmokeAtlas.Divergence);
                commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeSolidIn, offset + RetroSmokeAtlas.Solid);
                commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokePressureOut, offset + RetroSmokeAtlas.Pressure + 1 - source);
                commands.Dispatch(shader, kernel, groups);
            }

            kernel = kernels[ProjectKernel];
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeVelocityIn, offset + RetroSmokeAtlas.Velocity + read);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokePressureIn, offset + RetroSmokeAtlas.Pressure);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeSolidIn, offset + RetroSmokeAtlas.Solid);
            commands.SetTexture(shader, kernel, RetroPSXShaderIDs.SmokeVelocityOut, offset + RetroSmokeAtlas.Velocity + write);
            commands.Dispatch(shader, kernel, groups);
        }

        internal void DispatchImmediate()
        {
            if (!Dispatching)
                return;
            slotBuffer.SetData(slotData);
            emitterBuffer.SetData(emitterData);
            disturberBuffer.SetData(disturberData);
            var buffer = new CommandBuffer { name = "RetroPSX.SmokeImmediate" };
            var commands = new ImmediateCommands { Buffer = buffer, Simulation = this };
            Record(ref commands);
            Graphics.ExecuteCommandBuffer(buffer);
            buffer.Release();
        }

        public void Dispose()
        {
            Plume.Dispose();
            Mist.Dispose();
            slotBuffer?.Release();
            slotBuffer = null;
            emitterBuffer?.Release();
            emitterBuffer = null;
            disturberBuffer?.Release();
            disturberBuffer = null;
            if (slotData.IsCreated)
                slotData.Dispose();
            if (emitterData.IsCreated)
                emitterData.Dispose();
            if (disturberData.IsCreated)
                disturberData.Dispose();
            clock.Reset();
            lastFrame = NeverSimulated;
            lastGameFrame = NeverSimulated;
            revision = int.MinValue;
        }

        private void Assign(RetroSmokeAtlas atlas, List<RetroSmokeVolume> volumes, Vector3 viewer, int frame)
        {
            for (int slot = 0; slot < RetroSmokeAtlas.Slots; slot++)
            {
                RetroSmokeVolume owner = atlas.Owners[slot];
                if (owner == null || !owner.isActiveAndEnabled || owner.Mode != atlas.Mode)
                {
                    atlas.Clear(slot);
                    continue;
                }
                RetroSmokeTier tier = Classify(owner.VisibleFrame == frame, DistanceTo(owner, viewer));
                if (tier == RetroSmokeTier.Released)
                    atlas.Clear(slot);
                else
                    atlas.Tiers[slot] = tier;
            }

            if (volumes != null)
            {
                for (int index = 0; index < volumes.Count; index++)
                {
                    RetroSmokeVolume volume = volumes[index];
                    if (volume == null || !volume.isActiveAndEnabled || volume.Mode != atlas.Mode || atlas.FindSlot(volume) >= 0)
                        continue;
                    RetroSmokeTier tier = Classify(volume.VisibleFrame == frame, DistanceTo(volume, viewer));
                    if (tier < RetroSmokeTier.Reduced)
                        continue;
                    int slot = atlas.Claim(tier);
                    if (slot >= 0)
                        atlas.Assign(slot, volume, tier);
                }
            }

            if (IsSupported)
                atlas.Ensure(atlas.RequiredResolution());
        }

        private void Build(RetroSmokeAtlas atlas, int slotBase, bool tick, float time, bool revisionChanged)
        {
            bool any = false;
            for (int slot = 0; slot < RetroSmokeAtlas.Slots; slot++)
            {
                RetroSmokeVolume owner = atlas.Owners[slot];
                if (owner == null)
                {
                    slotData[slotBase + slot] = default;
                    continue;
                }
                if (revisionChanged)
                    atlas.Fresh[slot] = true;
                bool fresh = atlas.Fresh[slot];
                float deltaTime = tick ? StepFor(atlas.Tiers[slot], clock.Ticks, slot) : 0f;
                slotData[slotBase + slot] = owner.PackSlot(deltaTime, fresh, time);
                any |= fresh || deltaTime > 0f;
                Stepping |= !fresh && deltaTime > 0f;
            }
            atlas.Dispatch = any && atlas.IsAllocated && IsSupported;
            if (!atlas.Dispatch)
                return;
            for (int slot = 0; slot < RetroSmokeAtlas.Slots; slot++)
                atlas.Fresh[slot] = false;
        }

        private void Gather(List<RetroSmokeEmitter> emitters, List<RetroSmokeDisturber> disturbers)
        {
            EmitterCount = 0;
            DisturberCount = 0;
            if (!Stepping)
                return;

            if (emitters != null)
            {
                for (int index = 0; index < emitters.Count && EmitterCount < MaximumEmitters; index++)
                {
                    RetroSmokeEmitter emitter = emitters[index];
                    if (emitter == null || !emitter.Active || !Influences(emitter.WorldPosition, emitter.WorldRadius))
                        continue;
                    emitterData[EmitterCount++] = emitter.Consume();
                }
            }

            if (disturbers != null)
            {
                for (int index = 0; index < disturbers.Count && DisturberCount < MaximumDisturbers; index++)
                {
                    RetroSmokeDisturber disturber = disturbers[index];
                    if (disturber == null || !disturber.isActiveAndEnabled)
                        continue;
                    Vector3 extents = disturber.WorldHalfExtents;
                    if (!Influences(disturber.WorldPosition, Mathf.Max(extents.x, Mathf.Max(extents.y, extents.z)) * InfluenceMargin))
                        continue;
                    disturberData[DisturberCount++] = disturber.Pack();
                }
            }
        }

        private bool Influences(Vector3 position, float reach) => Influences(Plume, position, reach) || Influences(Mist, position, reach);

        private static bool Influences(RetroSmokeAtlas atlas, Vector3 position, float reach)
        {
            if (!atlas.Dispatch)
                return false;
            for (int slot = 0; slot < RetroSmokeAtlas.Slots; slot++)
            {
                RetroSmokeVolume owner = atlas.Owners[slot];
                if (owner == null)
                    continue;
                float limit = owner.BoundingRadius + reach;
                if ((owner.WorldCenter - position).sqrMagnitude <= limit * limit)
                    return true;
            }
            return false;
        }

        private void EnsureBuffers()
        {
            if (!slotData.IsCreated)
                slotData = new NativeArray<RetroSmokeSlotData>(RetroSmokeAtlas.Slots * 2, Allocator.Persistent);
            if (!emitterData.IsCreated)
                emitterData = new NativeArray<RetroSmokeEmitterData>(MaximumEmitters, Allocator.Persistent);
            if (!disturberData.IsCreated)
                disturberData = new NativeArray<RetroSmokeDisturberData>(MaximumDisturbers, Allocator.Persistent);
            slotBuffer ??= new GraphicsBuffer(GraphicsBuffer.Target.Structured, RetroSmokeAtlas.Slots * 2, RetroSmokeSlotData.Stride);
            emitterBuffer ??= new GraphicsBuffer(GraphicsBuffer.Target.Structured, MaximumEmitters, RetroSmokeEmitterData.Stride);
            disturberBuffer ??= new GraphicsBuffer(GraphicsBuffer.Target.Structured, MaximumDisturbers, RetroSmokeDisturberData.Stride);
        }

        private struct ImmediateCommands : IRetroSmokeCommands
        {
            public CommandBuffer Buffer;
            public RetroSmokeSimulation Simulation;

            public void SetTexture(ComputeShader computeShader, int kernel, int nameID, int texture) =>
                Buffer.SetComputeTextureParam(computeShader, kernel, nameID, Simulation.TextureAt(texture));

            public void SetBuffer(ComputeShader computeShader, int kernel, int nameID, GraphicsBuffer graphicsBuffer) =>
                Buffer.SetComputeBufferParam(computeShader, kernel, nameID, graphicsBuffer);

            public void SetVector(ComputeShader computeShader, int nameID, Vector4 value) =>
                Buffer.SetComputeVectorParam(computeShader, nameID, value);

            public void Dispatch(ComputeShader computeShader, int kernel, Vector3Int groups) =>
                Buffer.DispatchCompute(computeShader, kernel, groups.x, groups.y, groups.z);
        }
    }
}
