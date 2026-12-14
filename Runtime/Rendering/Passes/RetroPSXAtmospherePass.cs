using System;
using System.Runtime.InteropServices;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace RetroPSX.Rendering
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct RetroVolumetricLightData
    {
        internal const int Stride = 12 * 4 * sizeof(float);

        public Vector4 PositionRange;
        public Vector4 DirectionAngle;
        public Vector4 ColorDensity;
        public Vector4 Parameters;
        public Vector4 PatternTransform;
        public Vector4 PatternParams;
        public Vector4 PatternExtra;
        public Vector4 Stylization;
        public Vector4 ShaftShape;
        public Vector4 SourceTint;
        public Vector4 EndTint;
        public Vector4 Right;
    }

    internal sealed class RetroPSXAtmospherePass : ScriptableRenderPass, IDisposable
    {
        internal const int PatternSlots = 4;
        internal const int LocalFogVolumeCapacity = 16;
        private const float PointLight = 0f;
        private const float SpotLight = 1f;
        private const float ShaftLight = 2f;
        private const float NoPatternSlot = -1f;
        private const float NoShadow = -1f;
        private const float HalfAngle = 0.5f;
        private const float BeamEnabled = 1f;
        private static readonly Vector4 DefaultPatternTransform = new(1f, 1f, 0f, 0f);
        private static readonly Vector4 DefaultPatternParams = new(0f, 1f, 0.5f, 0.1f);
        private static readonly int CameraDepthTexture = Shader.PropertyToID("_CameraDepthTexture");
        private static readonly int[] PatternIds =
        {
            RetroPSXShaderIDs.Pattern0, RetroPSXShaderIDs.Pattern1, RetroPSXShaderIDs.Pattern2, RetroPSXShaderIDs.Pattern3
        };

        private readonly Material volumetricMaterial;
        private readonly Material compositeMaterial;
        private readonly Material meshLightMaterial;
        private readonly RetroFogSimulation fog;
        private readonly RetroLightCollector collector = new();
        private readonly RetroVolumetricLight[] visibleLights = new RetroVolumetricLight[RetroVolumetricProfile.LocalLightCapacity];
        private readonly RetroLocalFogVolume[] visibleFogVolumes = new RetroLocalFogVolume[LocalFogVolumeCapacity];
        private readonly Mesh[] meshLightMeshes = new Mesh[RetroVolumetricProfile.LocalLightCapacity];
        private readonly Matrix4x4[] meshLightMatrices = new Matrix4x4[RetroVolumetricProfile.LocalLightCapacity];
        private readonly MaterialPropertyBlock[] meshLightProperties = new MaterialPropertyBlock[RetroVolumetricProfile.LocalLightCapacity];
        private readonly Texture[] patternTextures = new Texture[PatternSlots];
        private readonly Texture3D emptyField;
        private NativeArray<RetroVolumetricLightData> lightData;
        private GraphicsBuffer lightBuffer;
        private NativeArray<RetroLocalFogVolumeData> localFogData;
        private GraphicsBuffer localFogBuffer;
        private RetroPSXPipelineProfile profile;
        private bool fullPipeline;
        private bool preserveAlpha;

        internal RetroPSXAtmospherePass(Material volumetric, Material composite, Material meshLight, ComputeShader fog3D)
        {
            volumetricMaterial = volumetric;
            compositeMaterial = composite;
            meshLightMaterial = meshLight;
            fog = new RetroFogSimulation(fog3D);
            for (int index = 0; index < meshLightProperties.Length; index++)
                meshLightProperties[index] = new MaterialPropertyBlock();
            emptyField = new Texture3D(1, 1, 1, GraphicsFormat.R16G16_SFloat, TextureCreationFlags.None) { hideFlags = HideFlags.HideAndDontSave };
            emptyField.SetPixel(0, 0, 0, new Color(0f, 1f, 0f, 0f));
            emptyField.Apply(false, true);
            lightData = new NativeArray<RetroVolumetricLightData>(RetroVolumetricProfile.LocalLightCapacity, Allocator.Persistent);
            lightBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, RetroVolumetricProfile.LocalLightCapacity, RetroVolumetricLightData.Stride);
            localFogData = new NativeArray<RetroLocalFogVolumeData>(LocalFogVolumeCapacity, Allocator.Persistent);
            localFogBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, LocalFogVolumeCapacity, RetroLocalFogVolumeData.Stride);
            requiresIntermediateTexture = true;
        }

        internal RetroFogSimulation Fog => fog;

        internal bool HasRequiredMaterials(RetroPSXPipelineProfile value)
        {
            if (value == null)
                return false;
            bool hasLocalFog = RetroAtmosphereRegistry<RetroLocalFogVolume>.Items.Count > 0;
            bool scattering = (value.Volumetrics.Enabled || value.Fog.IsVolume || hasLocalFog) && volumetricMaterial != null && compositeMaterial != null;
            bool meshLights = meshLightMaterial != null && RetroAtmosphereRegistry<RetroVolumetricLight>.Items.Count > 0;
            return scattering || meshLights;
        }

        internal void SetProfile(RetroPSXPipelineProfile value, bool useFullPipeline, bool preserveOutputAlpha)
        {
            profile = value;
            fullPipeline = useFullPipeline;
            preserveAlpha = preserveOutputAlpha;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (profile == null || !profile.IsComplete)
                return;

            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            if (resources.isActiveTargetBackBuffer || !resources.activeColorTexture.IsValid())
                return;
            TextureHandle depth = resources.cameraDepthTexture.IsValid() ? resources.cameraDepthTexture : resources.activeDepthTexture;
            if (!depth.IsValid())
                return;

            Camera camera = cameraData.camera;
            RetroVolumetricProfile volume = profile.Volumetrics;
            TextureHandle source = resources.activeColorTexture;
            int collectedLights = collector.Collect(
                camera,
                RetroAtmosphereRegistry<RetroVolumetricLight>.Items,
                volume.LightLayers,
                volume.MaximumLocalLights,
                visibleLights);
            bool meshLights = meshLightMaterial != null && collectedLights > 0;

            bool volumetrics = volume.Enabled && volumetricMaterial != null && compositeMaterial != null;
            bool fogVolume = profile.Fog.IsVolume && volumetricMaterial != null && compositeMaterial != null;
            int collectedFogVolumes = volumetricMaterial != null && compositeMaterial != null
                ? collector.Collect(
                    camera,
                    RetroAtmosphereRegistry<RetroLocalFogVolume>.Items,
                    volume.LightLayers,
                    LocalFogVolumeCapacity,
                    visibleFogVolumes)
                : 0;
            if (!volumetrics && !fogVolume && collectedFogVolumes == 0)
            {
                if (meshLights)
                    AddMeshLights(renderGraph, collectedLights, source);
                return;
            }

            TextureHandle fogField = fogVolume ? AddFogSimulation(renderGraph, cameraData) : TextureHandle.nullHandle;
            UniversalLightData lights = frameData.Get<UniversalLightData>();
            int shadowCascades = resources.mainShadowsTexture.IsValid() ? frameData.Get<UniversalShadowData>().mainLightShadowCascadesCount : 0;
            TextureDesc sourceDesc = renderGraph.GetTextureDesc(source);
            RetroRasterContext raster = RetroCameraUtility.BuildRasterContext(profile.Raster, sourceDesc.width, sourceDesc.height, fullPipeline);
            volume.GetQuality(out int divisor, out int steps);

            TextureDesc volumeDesc = sourceDesc;
            volumeDesc.name = "RetroPSX.VolumetricBuffer";
            volumeDesc.width = Mathf.Max(1, raster.InternalSize.x / divisor);
            volumeDesc.height = Mathf.Max(1, raster.InternalSize.y / divisor);
            volumeDesc.format = GraphicsFormat.R16G16B16A16_SFloat;
            volumeDesc.depthBufferBits = DepthBits.None;
            volumeDesc.msaaSamples = MSAASamples.None;
            volumeDesc.bindTextureMS = false;
            volumeDesc.useMipMap = false;
            volumeDesc.filterMode = FilterMode.Point;
            volumeDesc.clearBuffer = false;
            TextureHandle volumeTexture = renderGraph.CreateTexture(volumeDesc);
            var volumeTexelSize = new Vector4(1f / volumeDesc.width, 1f / volumeDesc.height, volumeDesc.width, volumeDesc.height);

            float reconstructionDepth = ConfigureVolumetricMaterial(
                camera,
                steps,
                lights,
                shadowCascades,
                volumetrics,
                fogVolume,
                fogField.IsValid(),
                collectedLights,
                collectedFogVolumes);
            volumetricMaterial.SetVector(RetroPSXShaderIDs.VolumeTexelSize, volumeTexelSize);
            RetroPSXBlit.Add(renderGraph, "RetroPSX / Volumetric Raymarch", depth, volumeTexture, volumetricMaterial,
                depth, resources.mainShadowsTexture, resources.additionalShadowsTexture, fogField, true, RetroPSXShaderIDs.VolumeTexture);

            TextureDesc compositeDesc = sourceDesc;
            compositeDesc.name = "RetroPSX.AtmosphereColor";
            compositeDesc.depthBufferBits = DepthBits.None;
            compositeDesc.msaaSamples = MSAASamples.None;
            compositeDesc.bindTextureMS = false;
            compositeDesc.useMipMap = false;
            compositeDesc.clearBuffer = false;
            TextureHandle composite = renderGraph.CreateTexture(compositeDesc);
            compositeMaterial.SetVector(RetroPSXShaderIDs.VolumeTexelSize, volumeTexelSize);
            compositeMaterial.SetVector(RetroPSXShaderIDs.VolumeParams3, new Vector4(
                volume.GeometryDepthBias, volume.DepthEdgeSharpness, reconstructionDepth, volume.Pixelated ? 1f : 0f));
            compositeMaterial.SetFloat(RetroPSXShaderIDs.PreserveAlpha, preserveAlpha ? 1f : 0f);
            RetroPSXBlit.Add(renderGraph, "RetroPSX / Atmosphere Composite", source, composite, compositeMaterial,
                volumeTexture, depth, TextureHandle.nullHandle, TextureHandle.nullHandle, false);
            if (meshLights)
                AddMeshLights(renderGraph, collectedLights, composite);

            if (cameraData.resolveFinalTarget)
                resources.cameraColor = composite;
            else
                renderGraph.AddBlitPass(composite, source, Vector2.one, Vector2.zero,
                    filterMode: RenderGraphUtils.BlitFilterMode.ClampNearest, passName: "RetroPSX / Atmosphere Stack Copy");
        }

        private void AddMeshLights(RenderGraph renderGraph, int collectedLights, TextureHandle color)
        {
            int count = 0;
            for (int index = 0; index < collectedLights; index++)
            {
                RetroVolumetricLight light = visibleLights[index];
                if (light == null || !light.UsesMeshCone)
                    continue;
                Transform cached = light.transform;
                meshLightMeshes[count] = light.ConeMesh;
                meshLightMatrices[count] = Matrix4x4.TRS(cached.position, cached.rotation, Vector3.one);
                light.ApplyMeshCone(meshLightProperties[count], FogExtinctionAt(cached.position.y));
                count++;
            }
            if (count == 0)
                return;

            using var builder = renderGraph.AddRasterRenderPass<MeshLightPassData>("RetroPSX / Mesh Lights", out MeshLightPassData data);
            data.Material = meshLightMaterial;
            data.Count = count;
            data.Meshes = meshLightMeshes;
            data.Matrices = meshLightMatrices;
            data.Properties = meshLightProperties;
            builder.SetRenderAttachment(color, 0, AccessFlags.ReadWrite);
            builder.UseGlobalTexture(CameraDepthTexture);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static (MeshLightPassData pass, RasterGraphContext context) =>
            {
                for (int index = 0; index < pass.Count; index++)
                    context.cmd.DrawMesh(pass.Meshes[index], pass.Matrices[index], pass.Material, 0, 0, pass.Properties[index]);
            });
        }

        private float FogExtinctionAt(float height)
        {
            RetroFogProfile fogProfile = profile.Fog;
            if (!fogProfile.IsVolume)
                return 0f;
            return fogProfile.Density * fogProfile.Strength * Mathf.Exp(-fogProfile.HeightFalloff * Mathf.Max(0f, height - fogProfile.BaseHeight));
        }

        private TextureHandle AddFogSimulation(RenderGraph renderGraph, UniversalCameraData cameraData)
        {
            if (!fog.IsSupported)
                return TextureHandle.nullHandle;

            int frame = Time.frameCount;
            bool simulate = fog.ShouldSimulate(cameraData.cameraType, frame);
            if (simulate)
            {
                float time = Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
                fog.Prepare(cameraData.camera.transform.position, profile.Fog, time, frame, RetroAtmosphereRegistry<RetroFogObstacle>.Items);
            }
            if (!fog.IsReady)
                return TextureHandle.nullHandle;

            TextureHandle current = renderGraph.ImportTexture(fog.Current);
            if (!simulate)
                return current;

            TextureHandle previous = renderGraph.ImportTexture(fog.Previous);
            using var builder = renderGraph.AddComputePass<FogPassData>("RetroPSX / Fog 3D Simulation", out FogPassData data);
            data.Simulation = fog;
            data.Previous = previous;
            data.Current = current;
            builder.UseTexture(previous, AccessFlags.Read);
            builder.UseTexture(current, AccessFlags.Write);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static (FogPassData pass, ComputeGraphContext context) =>
            {
                RetroFogSimulation simulation = pass.Simulation;
                ComputeShader shader = simulation.Shader;
                int kernel = simulation.Kernel;
                for (int index = 0; index < RetroFogSimulation.ParameterCount; index++)
                    context.cmd.SetComputeVectorParam(shader, simulation.ParameterIds[index], simulation.Parameters[index]);
                context.cmd.SetComputeTextureParam(shader, kernel, RetroPSXShaderIDs.FogPrevious, pass.Previous);
                context.cmd.SetComputeTextureParam(shader, kernel, RetroPSXShaderIDs.FogCurrent, pass.Current);
                context.cmd.SetComputeBufferParam(shader, kernel, RetroPSXShaderIDs.FogObstacles, simulation.Obstacles);
                Vector3Int groups = RetroFogSimulation.ThreadGroups;
                context.cmd.DispatchCompute(shader, kernel, groups.x, groups.y, groups.z);
            });
            return current;
        }

        private float ConfigureVolumetricMaterial(
            Camera camera,
            int steps,
            UniversalLightData lights,
            int shadowCascades,
            bool volumetrics,
            bool fogVolume,
            bool fogField,
            int collectedLights,
            int collectedFogVolumes)
        {
            RetroVolumetricProfile volume = profile.Volumetrics;
            RetroFogProfile fogProfile = profile.Fog;
            float density = volumetrics ? volume.Density : 0f;
            float directional = volumetrics ? volume.DirectionalContribution : 0f;
            bool directionalSun = lights.mainLightIndex >= 0 && lights.visibleLights[lights.mainLightIndex].lightType == LightType.Directional;
            bool stylizedSun = volumetrics && volume.StylizedDirectional && density > 0f && directional > 0f && directionalSun;
            float rayLength = Mathf.Max(volumetrics ? volume.MaxDistance : 0f, fogVolume ? fogProfile.FarDistance : 0f);

            Vector3 cameraPosition = camera.transform.position;
            float time = Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
            for (int index = 0; index < collectedFogVolumes; index++)
                localFogData[index] = visibleFogVolumes[index].Pack(time);
            if (collectedFogVolumes > 0)
                localFogBuffer.SetData(localFogData, 0, 0, collectedFogVolumes);
            volumetricMaterial.SetBuffer(RetroPSXShaderIDs.LocalFogVolumes, localFogBuffer);
            volumetricMaterial.SetInt(RetroPSXShaderIDs.LocalFogVolumeCount, collectedFogVolumes);

            for (int slot = 0; slot < PatternSlots; slot++)
                patternTextures[slot] = Texture2D.whiteTexture;
            int usedSlots = 0;
            int raymarchCount = 0;
            float reconstructionDepth = rayLength;
            if (volumetrics)
            {
                for (int index = 0; index < collectedLights; index++)
                {
                    RetroVolumetricLight volumeLight = visibleLights[index];
                    if (volumeLight == null)
                        continue;
                    RetroVolumetricLightData data = Pack(volumeLight, lights, ref usedSlots);
                    lightData[raymarchCount++] = data;
                    if (data.Parameters.x >= ShaftLight && volumeLight.UsesRaymarch)
                        reconstructionDepth = Mathf.Max(reconstructionDepth,
                            Vector3.Distance(cameraPosition, data.PositionRange) + data.PositionRange.w);
                }
            }
            if (raymarchCount > 0)
                lightBuffer.SetData(lightData, 0, 0, raymarchCount);
            volumetricMaterial.SetBuffer(RetroPSXShaderIDs.VolumetricLights, lightBuffer);
            volumetricMaterial.SetInt(RetroPSXShaderIDs.LocalLightCount, raymarchCount);
            for (int slot = 0; slot < PatternSlots; slot++)
                volumetricMaterial.SetTexture(PatternIds[slot], patternTextures[slot]);

            rayLength = Mathf.Max(rayLength, reconstructionDepth);
            volumetricMaterial.SetVector(RetroPSXShaderIDs.VolumeParams0, new Vector4(density, volume.MaxDistance, volume.BaseHeight, volume.HeightFalloff));
            volumetricMaterial.SetVector(RetroPSXShaderIDs.VolumeParams1, new Vector4(volume.Extinction, volume.Scattering, volume.Anisotropy, directional));
            volumetricMaterial.SetVector(RetroPSXShaderIDs.VolumeParams2, new Vector4(steps, volume.RayDither, 0f, volume.NearFade));
            volumetricMaterial.SetVector(RetroPSXShaderIDs.VolumeParams3, new Vector4(volume.GeometryDepthBias, volume.DepthEdgeSharpness, profile.Debug.VolumetricLightIndex, rayLength));
            volumetricMaterial.SetVector(RetroPSXShaderIDs.SunParams, new Vector4(
                stylizedSun ? 1f : 0f, volume.DirectionalContrast, shadowCascades, volumetrics && directionalSun ? volume.SunShafts : 0f));
            volumetricMaterial.SetColor(RetroPSXShaderIDs.DirectionalVolumeTint, volume.DirectionalTint);
            Color ambient = volume.Ambient.linear;
            ambient.a = volume.AmbientInShadow;
            volumetricMaterial.SetColor(RetroPSXShaderIDs.VolumeAmbient, ambient);

            volumetricMaterial.SetVector(RetroPSXShaderIDs.FogVolumeParams0, fogVolume
                ? new Vector4(fogProfile.Density * fogProfile.Strength, fogProfile.BaseHeight, fogProfile.HeightFalloff, volumetrics ? fogProfile.LightResponse : 0f)
                : Vector4.zero);
            volumetricMaterial.SetVector(RetroPSXShaderIDs.FogVolumeParams1, new Vector4(
                fogProfile.NearDistance, fogProfile.FarDistance, fogProfile.SkyCoverage, fogVolume ? 1f : 0f));
            volumetricMaterial.SetColor(RetroPSXShaderIDs.FogVolumeColor, fogProfile.Color.linear);
            volumetricMaterial.SetVector(RetroPSXShaderIDs.FogGridOrigin, fog.GridOrigin);
            volumetricMaterial.SetVector(RetroPSXShaderIDs.FogGridSize, fogField ? fog.GridSize : Vector4.zero);
            volumetricMaterial.SetTexture(RetroPSXShaderIDs.FogField, fogField ? fog.CurrentTexture : emptyField);

            return reconstructionDepth;
        }

        private RetroVolumetricLightData Pack(RetroVolumetricLight volume, UniversalLightData lights, ref int usedSlots)
        {
            Light light = volume.Light;
            Transform transform = light.transform;
            Color linear = light.color.linear * (light.intensity * volume.EffectiveRaymarchIntensity);
            float outerCos = light.type == LightType.Spot ? Mathf.Cos(light.spotAngle * Mathf.Deg2Rad * HalfAngle) : -1f;
            Vector3 position = transform.position;
            Vector3 forward = transform.forward;
            bool shaft = volume.IsStylizedShaft;
            bool usesShadows = volume.UsesLightShadows && (!shaft || light.shadows != LightShadows.None);
            int shadowIndex = usesShadows ? FindAdditionalLightIndex(light, lights) : (int)NoShadow;
            RetroVolumetricPattern pattern = volume.Pattern;
            RetroVolumetricPatternType type = pattern != null ? pattern.Type : RetroVolumetricPatternType.None;
            float slot = NoPatternSlot;
            if (pattern != null && type == RetroVolumetricPatternType.Texture && pattern.Texture != null)
                slot = AssignPatternSlot(pattern.Texture, ref usedSlots);

            var data = new RetroVolumetricLightData
            {
                PositionRange = new Vector4(position.x, position.y, position.z, light.range),
                DirectionAngle = new Vector4(forward.x, forward.y, forward.z, outerCos),
                ColorDensity = new Vector4(linear.r, linear.g, linear.b, volume.Density),
                Parameters = new Vector4(shaft ? ShaftLight : light.type == LightType.Spot ? SpotLight : PointLight, volume.EdgeSoftness, (float)type, volume.NoiseDistortion),
                PatternTransform = DefaultPatternTransform,
                PatternParams = DefaultPatternParams,
                PatternExtra = new Vector4(0f, 0f, volume.Blink ? volume.BlinkRate : 0f, volume.BlinkDuty),
                Stylization = new Vector4(volume.BeamSharpness, volume.PatternStrength, shadowIndex, usesShadows ? 1f : 0f),
                EndTint = new Vector4(1f, 1f, 1f, slot),
                ShaftShape = new Vector4(0f, 0f, 0f, volume.UsesRaymarch ? BeamEnabled : 0f)
            };
            if (shaft)
            {
                Vector3 right = transform.right;
                Color sourceTint = volume.SourceTint;
                Color endTint = volume.EndTint;
                Vector4 shape = volume.ShaftShape;
                data.ShaftShape = new Vector4(shape.x, shape.y, shape.z, volume.UsesRaymarch ? BeamEnabled : 0f);
                data.Right = new Vector4(right.x, right.y, right.z, volume.Faceting);
                data.SourceTint = new Vector4(sourceTint.r, sourceTint.g, sourceTint.b, volume.RangeRelativeDensity ? 1f : 0f);
                data.EndTint = new Vector4(endTint.r, endTint.g, endTint.b, slot);
            }
            if (pattern != null)
            {
                Vector2 offset = pattern.Offset + pattern.ScrollVelocity * Time.time;
                data.PatternTransform = new Vector4(pattern.Scale.x, pattern.Scale.y, offset.x, offset.y);
                data.PatternParams = new Vector4(pattern.Rotation * Mathf.Deg2Rad, pattern.Contrast, pattern.Threshold, pattern.Softness);
                data.PatternExtra = new Vector4(pattern.Inverted ? 1f : 0f, (float)pattern.Mapping, volume.Blink ? volume.BlinkRate : 0f, volume.BlinkDuty);
            }
            return data;
        }

        private float AssignPatternSlot(Texture texture, ref int usedSlots)
        {
            for (int slot = 0; slot < usedSlots; slot++)
                if (patternTextures[slot] == texture)
                    return slot;
            if (usedSlots >= PatternSlots)
                return NoPatternSlot;
            patternTextures[usedSlots] = texture;
            return usedSlots++;
        }

        private static int FindAdditionalLightIndex(Light light, UniversalLightData lights)
        {
            if (light == null || light.shadows == LightShadows.None)
                return (int)NoShadow;

            int additionalIndex = 0;
            for (int index = 0; index < lights.visibleLights.Length; index++)
            {
                if (index == lights.mainLightIndex)
                    continue;
                if (lights.visibleLights[index].light == light)
                    return additionalIndex;
                additionalIndex++;
            }
            return (int)NoShadow;
        }

        public void Dispose()
        {
            collector.Dispose();
            fog.Dispose();
            lightBuffer?.Release();
            lightBuffer = null;
            if (lightData.IsCreated)
                lightData.Dispose();
            localFogBuffer?.Release();
            localFogBuffer = null;
            if (localFogData.IsCreated)
                localFogData.Dispose();
            CoreUtils.Destroy(emptyField);
        }

        private sealed class MeshLightPassData
        {
            internal Material Material;
            internal int Count;
            internal Mesh[] Meshes;
            internal Matrix4x4[] Matrices;
            internal MaterialPropertyBlock[] Properties;
        }

        private sealed class FogPassData
        {
            internal RetroFogSimulation Simulation;
            internal TextureHandle Previous;
            internal TextureHandle Current;
        }
    }
}
