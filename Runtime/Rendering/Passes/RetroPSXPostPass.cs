using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace RetroPSX.Rendering
{
    internal sealed class RetroPSXPostPass : ScriptableRenderPass
    {
        private readonly Material resolveMaterial;
        private readonly Material presentationMaterial;
        private readonly Material crtMaterial;

        private RetroPSXPipelineProfile profile;
        private bool preserveAlpha;

        internal RetroPSXPostPass(Material resolve, Material presentation, Material crt)
        {
            resolveMaterial = resolve;
            presentationMaterial = presentation;
            crtMaterial = crt;
            requiresIntermediateTexture = true;
        }

        internal bool HasRequiredMaterials(RetroPSXPipelineProfile value) =>
            RetroPSXShaderReadiness.Ready(resolveMaterial)
            && RetroPSXShaderReadiness.Ready(presentationMaterial)
            && (value == null || !value.Display.Enabled || RetroPSXShaderReadiness.Ready(crtMaterial));

        internal void SetProfile(RetroPSXPipelineProfile value, bool preserveOutputAlpha)
        {
            profile = value;
            preserveAlpha = preserveOutputAlpha;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (profile == null || !profile.IsComplete || !HasRequiredMaterials(profile))
                return;

            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer || !resources.activeColorTexture.IsValid())
                return;

            TextureHandle source = resources.activeColorTexture;
            TextureDesc sourceDesc = renderGraph.GetTextureDesc(source);
            RetroRasterContext raster = RetroCameraUtility.BuildRasterContext(profile.Raster, sourceDesc.width, sourceDesc.height, true);
            TextureDesc lowDesc = Flatten(sourceDesc, "RetroPSX.CanonicalColor");
            lowDesc.width = raster.InternalSize.x;
            lowDesc.height = raster.InternalSize.y;
            TextureHandle depth = resources.cameraDepthTexture.IsValid() ? resources.cameraDepthTexture : resources.activeDepthTexture;

            TextureHandle canonical = renderGraph.CreateTexture(lowDesc);
            ConfigureResolveMaterial(raster);
            RetroPSXBlit.Add(renderGraph, "RetroPSX / Canonical Resolve", source, canonical, resolveMaterial,
                depth, TextureHandle.nullHandle, TextureHandle.nullHandle, TextureHandle.nullHandle, false);

            TextureDesc outputDesc = Flatten(sourceDesc, "RetroPSX.PresentedColor");
            TextureHandle presented = canonical;
            if (!raster.IsNative || raster.PresentationMode != RetroPresentationMode.Stretch)
            {
                presented = renderGraph.CreateTexture(outputDesc);
                ConfigurePresentationMaterial(raster);
                RetroPSXBlit.Add(renderGraph, "RetroPSX / Point Presentation", canonical, presented, presentationMaterial,
                    TextureHandle.nullHandle, TextureHandle.nullHandle, TextureHandle.nullHandle, TextureHandle.nullHandle, false);
            }

            TextureHandle final = presented;
            if (profile.Display.Enabled && RetroPSXRuntime.CRT)
            {
                outputDesc.name = "RetroPSX.DisplayColor";
                final = renderGraph.CreateTexture(outputDesc);
                ConfigureCRTMaterial(raster);
                RetroPSXBlit.Add(renderGraph, "RetroPSX / Display Simulation", presented, final, crtMaterial,
                    TextureHandle.nullHandle, TextureHandle.nullHandle, TextureHandle.nullHandle, TextureHandle.nullHandle, false);
            }

            resources.cameraColor = final;
        }

        internal static TextureDesc Flatten(TextureDesc desc, string name)
        {
            desc.name = name;
            desc.depthBufferBits = DepthBits.None;
            desc.msaaSamples = MSAASamples.None;
            desc.bindTextureMS = false;
            desc.useMipMap = false;
            desc.filterMode = FilterMode.Point;
            desc.clearBuffer = true;
            desc.clearColor = Color.black;
            return desc;
        }

        private void ConfigureResolveMaterial(RetroRasterContext raster)
        {
            RetroColorProfile color = profile.Color;
            Vector3Int bits = color.Bits;
            resolveMaterial.SetVector(RetroPSXShaderIDs.InternalSize, new Vector4(raster.InternalSize.x, raster.InternalSize.y, raster.TexelSize.x, raster.TexelSize.y));
            resolveMaterial.SetVector(RetroPSXShaderIDs.ColorBits, new Vector4(bits.x, bits.y, bits.z, color.Mode == RetroColorMode.Off ? 0f : 1f));
            resolveMaterial.SetVector(RetroPSXShaderIDs.FinalColorParams, new Vector4(
                color.QuantizeFinalImage && RetroPSXRuntime.Quantize ? 1f : 0f,
                (float)color.EffectiveDither(color.FinalImageDither),
                color.FinalImageDitherStrength,
                0f));
            ConfigureDitherTextures(resolveMaterial, color);
            ConfigureArtisticColor(resolveMaterial, color);
            resolveMaterial.SetFloat(RetroPSXShaderIDs.PreserveAlpha, preserveAlpha ? 1f : 0f);
        }

        private static void ConfigureDitherTextures(Material material, RetroColorProfile color)
        {
            Texture2D custom = color.CustomPattern != null ? color.CustomPattern : Texture2D.grayTexture;
            Texture2D effectiveBlueNoise = color.EffectiveBlueNoise;
            Texture2D blueNoise = effectiveBlueNoise != null ? effectiveBlueNoise : Texture2D.grayTexture;
            material.SetTexture(RetroPSXShaderIDs.CustomDither, custom);
            material.SetTexture(RetroPSXShaderIDs.BlueNoise, blueNoise);
            material.SetVector(RetroPSXShaderIDs.ArtisticDitherSize, new Vector4(custom.width, custom.height, blueNoise.width, blueNoise.height));
            material.SetVector(RetroPSXShaderIDs.ArtisticDither, new Vector4(
                (float)color.EffectiveDither(color.PosterizeDither), custom.isDataSRGB ? 1f : 0f, blueNoise.isDataSRGB ? 1f : 0f, 0f));
        }

        private static void ConfigureArtisticColor(Material material, RetroColorProfile color)
        {
            material.SetVector(RetroPSXShaderIDs.PosterizeParams, color.PosterizeActive
                ? new Vector4((float)color.PosterizeMode, color.PosterizeLevels, color.PosterizeStrength, color.PosterizeDitherStrength)
                : Vector4.zero);
            if (color.PaletteActive && color.Palette.TryGetShaderData(out int count, out Vector4[] linear, out Vector4[] oklab))
            {
                material.SetVectorArray(RetroPSXShaderIDs.PaletteLinear, linear);
                material.SetVectorArray(RetroPSXShaderIDs.PaletteOklab, oklab);
                material.SetVector(RetroPSXShaderIDs.PaletteParams, new Vector4(
                    count, color.PaletteStrength, (float)color.EffectiveDither(color.PaletteDither), color.PaletteDitherStrength));
            }
            else
                material.SetVector(RetroPSXShaderIDs.PaletteParams, Vector4.zero);
        }

        private void ConfigurePresentationMaterial(RetroRasterContext raster)
        {
            RectInt rect = raster.Viewport;
            presentationMaterial.SetVector(RetroPSXShaderIDs.PresentationRect, new Vector4(
                rect.x / (float)raster.SourceSize.x,
                rect.y / (float)raster.SourceSize.y,
                rect.width / (float)raster.SourceSize.x,
                rect.height / (float)raster.SourceSize.y));
            presentationMaterial.SetColor(RetroPSXShaderIDs.LetterboxColor, profile.Raster.LetterboxColor.linear);
            presentationMaterial.SetFloat(RetroPSXShaderIDs.PreserveAlpha, preserveAlpha ? 1f : 0f);
        }

        private void ConfigureCRTMaterial(RetroRasterContext raster)
        {
            RetroDisplayProfile display = profile.Display;
            float scanlines = RetroPSXRuntime.Scanlines ? display.Scanlines : 0f;
            float mask = RetroPSXRuntime.PhosphorMask ? display.MaskStrength : 0f;
            float curvature = RetroPSXRuntime.Curvature ? display.Curvature : 0f;
            float overscan = RetroPSXRuntime.Curvature ? display.Overscan : 0f;
            float vignette = RetroPSXRuntime.Vignette ? display.Vignette : 0f;
            crtMaterial.SetVector(RetroPSXShaderIDs.CRTGrid, RetroPSXMath.RasterLineTransform(raster));
            crtMaterial.SetVector(RetroPSXShaderIDs.CRTParams0, new Vector4(scanlines, mask, (float)display.MaskMode, curvature));
            crtMaterial.SetVector(RetroPSXShaderIDs.CRTParams1, new Vector4(overscan, vignette, display.HorizontalBleed, display.ChromaBleed));
            crtMaterial.SetVector(RetroPSXShaderIDs.CRTParams2, new Vector4(display.ChromaticMisalignment, display.SignalNoise, display.Brightness, display.Interlacing ? 1f : 0f));
            crtMaterial.SetFloat(RetroPSXShaderIDs.PixelBloom, display.PixelBloom);
            crtMaterial.SetFloat(RetroPSXShaderIDs.PreserveAlpha, preserveAlpha ? 1f : 0f);
        }
    }
}
