using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace RetroPSX.Rendering
{
    internal sealed class RetroSmokeSimulationPass : ScriptableRenderPass, IDisposable
    {
        internal const RenderPassEvent SimulationEvent = RenderPassEvent.BeforeRenderingOpaques;
        private const int TotalTextures = RetroSmokeAtlas.TextureCount * 2;

        private readonly RetroSmokeSimulation simulation;
        private readonly RetroLightCollector collector = new();
        private readonly RetroSmokeVolume[] visible = new RetroSmokeVolume[RetroSmokeSimulation.VisibleCapacity];
        private readonly Texture3D emptyAtlas;
        private readonly RTHandle emptyHandle;
        private NativeArray<RetroSmokeVolumeData> volumeData;
        private GraphicsBuffer volumeBuffer;
        private RetroPSXPipelineProfile profile;
        private float lastRealtime = -1f;

        internal RetroSmokeSimulationPass(ComputeShader smoke)
        {
            simulation = new RetroSmokeSimulation(smoke);
            renderPassEvent = SimulationEvent;
            volumeData = new NativeArray<RetroSmokeVolumeData>(RetroSmokeSimulation.VisibleCapacity, Allocator.Persistent);
            volumeBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, RetroSmokeSimulation.VisibleCapacity, RetroSmokeVolumeData.Stride);
            emptyAtlas = new Texture3D(1, 1, 1, GraphicsFormat.R16G16_SFloat, TextureCreationFlags.None)
            {
                name = "RetroPSX.SmokeEmpty",
                hideFlags = HideFlags.HideAndDontSave
            };
            emptyAtlas.SetPixel(0, 0, 0, Color.clear);
            emptyAtlas.Apply(false, true);
            emptyHandle = RTHandles.Alloc(emptyAtlas);
        }

        internal RetroSmokeSimulation Simulation => simulation;
        internal int VisibleCount { get; private set; }

        internal void SetProfile(RetroPSXPipelineProfile value) => profile = value;

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            Camera camera = cameraData.camera;
            int layerMask = profile != null ? profile.Volumetrics.LightLayers : ~0;
            int collected = collector.Collect(camera, RetroAtmosphereRegistry<RetroSmokeVolume>.Items, layerMask, RetroSmokeSimulation.VisibleCapacity, visible);

            int frame = Time.frameCount;
            bool simulate = simulation.IsSupported
                && RetroAtmosphereRegistry<RetroSmokeVolume>.Items.Count > 0
                && simulation.ShouldSimulate(cameraData.cameraType, frame);
            if (simulate)
            {
                for (int index = 0; index < collected; index++)
                    visible[index].VisibleFrame = frame;
                simulation.Update(
                    camera.transform.position,
                    frame,
                    FrameDelta(),
                    AtmosphereTime,
                    RetroAtmosphereRegistry<RetroSmokeVolume>.Items,
                    RetroAtmosphereRegistry<RetroSmokeEmitter>.Items,
                    RetroAtmosphereRegistry<RetroSmokeDisturber>.Items);
            }

            VisibleCount = simulation.PackVisible(visible, collected, volumeData);

            using var builder = renderGraph.AddComputePass<PassData>("RetroPSX / Smoke Simulation", out PassData data);
            data.Simulation = simulation;
            data.VolumeData = volumeData;
            data.VolumeBuffer = volumeBuffer;
            data.VolumeCount = VisibleCount;
            data.AtlasParameters = simulation.AtlasParameters;
            data.Textures ??= new TextureHandle[TotalTextures];
            TextureHandle empty = TextureHandle.nullHandle;
            data.PlumeRead = Prepare(renderGraph, builder, simulate, simulation.Plume, RetroSmokeSimulation.PlumeTextureOffset, data.Textures,
                RetroPSXShaderIDs.SmokeAtlas3D, ref empty);
            data.MistRead = Prepare(renderGraph, builder, simulate, simulation.Mist, RetroSmokeSimulation.MistTextureOffset, data.Textures,
                RetroPSXShaderIDs.SmokeMistAtlas, ref empty);
            builder.AllowPassCulling(false);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (PassData pass, ComputeGraphContext context) =>
            {
                RetroSmokeSimulation smoke = pass.Simulation;
                if (pass.VolumeCount > 0)
                    context.cmd.SetBufferData(pass.VolumeBuffer, pass.VolumeData, 0, 0, pass.VolumeCount);
                context.cmd.SetGlobalBuffer(RetroPSXShaderIDs.SmokeVolumes, pass.VolumeBuffer);
                context.cmd.SetGlobalInt(RetroPSXShaderIDs.SmokeVolumeCount, pass.VolumeCount);
                context.cmd.SetGlobalVector(RetroPSXShaderIDs.SmokeAtlasParams, pass.AtlasParameters);
                if (pass.PlumeRead < 0 && pass.MistRead < 0)
                    return;

                context.cmd.SetBufferData(smoke.SlotBuffer, smoke.SlotData);
                if (smoke.EmitterCount > 0)
                    context.cmd.SetBufferData(smoke.EmitterBuffer, smoke.EmitterData, 0, 0, smoke.EmitterCount);
                if (smoke.DisturberCount > 0)
                    context.cmd.SetBufferData(smoke.DisturberBuffer, smoke.DisturberData, 0, 0, smoke.DisturberCount);
                var commands = new GraphCommands { Buffer = context.cmd, Textures = pass.Textures };
                if (pass.PlumeRead >= 0)
                    smoke.RecordAtlas(ref commands, smoke.Plume, 0, RetroSmokeSimulation.PlumeTextureOffset, pass.PlumeRead);
                if (pass.MistRead >= 0)
                    smoke.RecordAtlas(ref commands, smoke.Mist, RetroSmokeAtlas.Slots, RetroSmokeSimulation.MistTextureOffset, pass.MistRead);
            });
        }

        public void Dispose()
        {
            collector.Dispose();
            simulation.Dispose();
            volumeBuffer?.Release();
            volumeBuffer = null;
            if (volumeData.IsCreated)
                volumeData.Dispose();
            emptyHandle?.Release();
            CoreUtils.Destroy(emptyAtlas);
        }

        private int Prepare(RenderGraph renderGraph, IComputeRenderGraphBuilder builder, bool simulate, RetroSmokeAtlas atlas, int offset,
            TextureHandle[] textures, int globalId, ref TextureHandle empty)
        {
            if (!atlas.IsAllocated)
            {
                if (!empty.IsValid())
                {
                    empty = renderGraph.ImportTexture(emptyHandle);
                    builder.UseTexture(empty, AccessFlags.Read);
                }
                builder.SetGlobalTextureAfterPass(empty, globalId);
                return -1;
            }

            if (!simulate || !atlas.Dispatch)
            {
                TextureHandle density = renderGraph.ImportTexture(atlas.Handle(RetroSmokeAtlas.Density + atlas.Current));
                builder.UseTexture(density, AccessFlags.Read);
                builder.SetGlobalTextureAfterPass(density, globalId);
                return -1;
            }

            int read = atlas.BeginStep();
            for (int index = 0; index < RetroSmokeAtlas.TextureCount; index++)
            {
                textures[offset + index] = renderGraph.ImportTexture(atlas.Handle(index));
                builder.UseTexture(textures[offset + index], AccessFlags.ReadWrite);
            }
            builder.SetGlobalTextureAfterPass(textures[offset + RetroSmokeAtlas.Density + atlas.Current], globalId);
            return read;
        }

        private float FrameDelta()
        {
            if (Application.isPlaying)
                return Time.deltaTime;
            float now = Time.realtimeSinceStartup;
            float delta = lastRealtime >= 0f ? now - lastRealtime : 0f;
            lastRealtime = now;
            return delta;
        }

        private static float AtmosphereTime => Application.isPlaying ? Time.time : Time.realtimeSinceStartup;

        private struct GraphCommands : IRetroSmokeCommands
        {
            public ComputeCommandBuffer Buffer;
            public TextureHandle[] Textures;

            public void SetTexture(ComputeShader shader, int kernel, int nameID, int texture) =>
                Buffer.SetComputeTextureParam(shader, kernel, nameID, Textures[texture]);

            public void SetBuffer(ComputeShader shader, int kernel, int nameID, GraphicsBuffer buffer) =>
                Buffer.SetComputeBufferParam(shader, kernel, nameID, buffer);

            public void SetVector(ComputeShader shader, int nameID, Vector4 value) =>
                Buffer.SetComputeVectorParam(shader, nameID, value);

            public void Dispatch(ComputeShader shader, int kernel, Vector3Int groups) =>
                Buffer.DispatchCompute(shader, kernel, groups.x, groups.y, groups.z);
        }

        private sealed class PassData
        {
            internal RetroSmokeSimulation Simulation;
            internal NativeArray<RetroSmokeVolumeData> VolumeData;
            internal GraphicsBuffer VolumeBuffer;
            internal int VolumeCount;
            internal Vector4 AtlasParameters;
            internal TextureHandle[] Textures;
            internal int PlumeRead;
            internal int MistRead;
        }
    }
}
