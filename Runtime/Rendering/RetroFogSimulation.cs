using System;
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
        internal const int ThreadGroupSize = 4;
        internal const GraphicsFormat Format = GraphicsFormat.R16_SFloat;
        internal const int ParameterCount = 5;
        private const float Half = 0.5f;
        private const int NeverSimulated = int.MinValue;
        private const string KernelName = "Simulate";
        private const string FieldName = "RetroPSX.FogField";

        private readonly ComputeShader shader;
        private readonly int kernel;
        private readonly int[] parameterIds =
        {
            RetroPSXShaderIDs.FogGridOrigin,
            RetroPSXShaderIDs.FogGridSize,
            RetroPSXShaderIDs.FogWind,
            RetroPSXShaderIDs.FogNoise,
            RetroPSXShaderIDs.FogShape
        };
        private readonly Vector4[] parameters = new Vector4[ParameterCount];
        private RenderTexture texture;
        private RTHandle handle;
        private bool ready;
        private Vector3 origin;
        private Vector3 gridAnchor;
        private float cellSize = 1f;
        private int lastFrame = NeverSimulated;
        private int lastGameFrame = NeverSimulated;

        internal RetroFogSimulation(ComputeShader shader)
        {
            this.shader = shader;
            kernel = shader != null && shader.HasKernel(KernelName) ? shader.FindKernel(KernelName) : -1;
        }

        internal bool IsSupported => kernel >= 0 && SystemInfo.supportsComputeShaders && SystemInfo.supports3DRenderTextures;
        internal bool IsReady => ready && texture != null && texture.IsCreated();
        internal ComputeShader Shader => shader;
        internal int Kernel => kernel;
        internal RTHandle Current => handle;
        internal RenderTexture CurrentTexture => texture;
        internal int[] ParameterIds => parameterIds;
        internal Vector4[] Parameters => parameters;
        internal Vector4 GridOrigin => new(origin.x, origin.y, origin.z, cellSize);
        internal Vector4 GridAnchor => new(gridAnchor.x, gridAnchor.y, gridAnchor.z, 0f);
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

        internal void Prepare(Vector3 anchor, RetroFogProfile fog, float time, int frame)
        {
            EnsureResources();
            lastFrame = frame;
            cellSize = fog.CellSize;
            Vector3 extent = new Vector3(Width, Height, Depth) * cellSize;
            gridAnchor = anchor;
            Vector3 corner = anchor - extent * Half;
            origin = new Vector3(Mathf.Floor(corner.x / cellSize), Mathf.Floor(corner.y / cellSize), Mathf.Floor(corner.z / cellSize)) * cellSize;

            Vector3 wind = fog.WindVelocity;
            parameters[0] = GridOrigin;
            parameters[1] = new Vector4(Width, Height, Depth, 1f);
            parameters[2] = new Vector4(wind.x, wind.y, wind.z, time);
            parameters[3] = new Vector4(fog.NoiseScale, fog.NoiseStrength, fog.Turbulence, 0f);
            parameters[4] = new Vector4(fog.BaseHeight, fog.HeightFalloff, 0f, 0f);
            ready = true;
        }

        internal void DispatchImmediate()
        {
            for (int index = 0; index < ParameterCount; index++)
                shader.SetVector(parameterIds[index], parameters[index]);
            shader.SetTexture(kernel, RetroPSXShaderIDs.FogCurrent, texture);
            Vector3Int groups = ThreadGroups;
            shader.Dispatch(kernel, groups.x, groups.y, groups.z);
        }

        public void Dispose()
        {
            handle?.Release();
            handle = null;
            CoreUtils.Destroy(texture);
            texture = null;
            ready = false;
            lastFrame = NeverSimulated;
            lastGameFrame = NeverSimulated;
        }

        private void EnsureResources()
        {
            if (texture != null && texture.IsCreated())
                return;
            handle?.Release();
            CoreUtils.Destroy(texture);
            var descriptor = new RenderTextureDescriptor(Width, Height, Format, GraphicsFormat.None)
            {
                dimension = TextureDimension.Tex3D,
                volumeDepth = Depth,
                enableRandomWrite = true,
                msaaSamples = 1,
                useMipMap = false,
                autoGenerateMips = false
            };
            texture = new RenderTexture(descriptor)
            {
                name = FieldName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.Create();
            handle = RTHandles.Alloc(texture);
        }
    }
}
