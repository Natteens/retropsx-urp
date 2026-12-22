using UnityEngine;

namespace RetroPSX.Rendering
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    internal static class RetroPSXShaderIDs
    {
        internal static readonly int InternalSize = Shader.PropertyToID("_RetroPSXInternalSize");
        internal static readonly int SourceSize = Shader.PropertyToID("_RetroPSXSourceSize");
        internal static readonly int GeometryParams = Shader.PropertyToID("_RetroPSXGeometryParams");
        internal static readonly int GeometryNearFade = Shader.PropertyToID("_RetroPSXGeometryNearFade");
        internal static readonly int AffineParams = Shader.PropertyToID("_RetroPSXAffineParams");
        internal static readonly int ColorBits = Shader.PropertyToID("_RetroPSXColorBits");
        internal static readonly int MaterialDither = Shader.PropertyToID("_RetroPSXMaterialDither");
        internal static readonly int LightingParams = Shader.PropertyToID("_RetroPSXLightingParams");
        internal static readonly int AmbientColor = Shader.PropertyToID("_RetroPSXAmbientColor");
        internal static readonly int FogParams = Shader.PropertyToID("_RetroPSXFogParams");
        internal static readonly int FogStrength = Shader.PropertyToID("_RetroPSXFogStrength");
        internal static readonly int FogColor = Shader.PropertyToID("_RetroPSXFogColor");
        internal static readonly int DebugMode = Shader.PropertyToID("_RetroPSXDebugMode");
        internal static readonly int MainLightDirection = Shader.PropertyToID("_RetroPSXMainLightDirection");
        internal static readonly int MainLightColor = Shader.PropertyToID("_RetroPSXMainLightColor");

        internal static readonly int FinalColorParams = Shader.PropertyToID("_RetroFinalColorParams");
        internal static readonly int CustomDither = Shader.PropertyToID("_RetroCustomDither");
        internal static readonly int BlueNoise = Shader.PropertyToID("_RetroBlueNoise");
        internal static readonly int PosterizeParams = Shader.PropertyToID("_RetroPosterizeParams");
        internal static readonly int PaletteParams = Shader.PropertyToID("_RetroPaletteParams");
        internal static readonly int ArtisticDither = Shader.PropertyToID("_RetroArtisticDither");
        internal static readonly int ArtisticDitherSize = Shader.PropertyToID("_RetroArtisticDitherSize");
        internal static readonly int PaletteLinear = Shader.PropertyToID("_RetroPaletteLinear");
        internal static readonly int PaletteOklab = Shader.PropertyToID("_RetroPaletteOklab");
        internal static readonly int PresentationRect = Shader.PropertyToID("_RetroPresentationRect");
        internal static readonly int LetterboxColor = Shader.PropertyToID("_RetroLetterboxColor");
        internal static readonly int PreserveAlpha = Shader.PropertyToID("_RetroPreserveAlpha");

        internal static readonly int VolumeTexture = Shader.PropertyToID("_RetroVolumeTexture");
        internal static readonly int VolumeTexelSize = Shader.PropertyToID("_RetroVolumeTexelSize");
        internal static readonly int VolumeParams0 = Shader.PropertyToID("_RetroVolumeParams0");
        internal static readonly int VolumeParams1 = Shader.PropertyToID("_RetroVolumeParams1");
        internal static readonly int VolumeParams2 = Shader.PropertyToID("_RetroVolumeParams2");
        internal static readonly int VolumeParams3 = Shader.PropertyToID("_RetroVolumeParams3");
        internal static readonly int SunParams = Shader.PropertyToID("_RetroSunParams");
        internal static readonly int DirectionalVolumeTint = Shader.PropertyToID("_RetroDirectionalVolumeTint");
        internal static readonly int VolumeAmbient = Shader.PropertyToID("_RetroVolumeAmbient");
        internal static readonly int LocalLightCount = Shader.PropertyToID("_RetroLocalLightCount");
        internal static readonly int VolumetricLights = Shader.PropertyToID("_RetroVolumetricLights");
        internal static readonly int Pattern0 = Shader.PropertyToID("_RetroPattern0");
        internal static readonly int Pattern1 = Shader.PropertyToID("_RetroPattern1");
        internal static readonly int Pattern2 = Shader.PropertyToID("_RetroPattern2");
        internal static readonly int Pattern3 = Shader.PropertyToID("_RetroPattern3");

        internal static readonly int FogVolumeParams0 = Shader.PropertyToID("_RetroFogVolumeParams0");
        internal static readonly int FogVolumeParams1 = Shader.PropertyToID("_RetroFogVolumeParams1");
        internal static readonly int FogVolumeColor = Shader.PropertyToID("_RetroFogVolumeColor");
        internal static readonly int FogGridOrigin = Shader.PropertyToID("_RetroFogGridOrigin");
        internal static readonly int FogGridSize = Shader.PropertyToID("_RetroFogGridSize");
        internal static readonly int FogGridAnchor = Shader.PropertyToID("_RetroFogGridAnchor");
        internal static readonly int FogField = Shader.PropertyToID("_RetroFogField");
        internal static readonly int FogCurrent = Shader.PropertyToID("_RetroFogCurrent");
        internal static readonly int FogWind = Shader.PropertyToID("_RetroFogWind");
        internal static readonly int FogNoise = Shader.PropertyToID("_RetroFogNoise");
        internal static readonly int FogShape = Shader.PropertyToID("_RetroFogShape");
        internal static readonly int FogStyle = Shader.PropertyToID("_RetroFogStyle");

        internal static readonly int SmokeVolumes = Shader.PropertyToID("_RetroSmokeVolumes");
        internal static readonly int SmokeVolumeCount = Shader.PropertyToID("_RetroSmokeVolumeCount");
        internal static readonly int SmokeAtlasParams = Shader.PropertyToID("_RetroSmokeAtlasParams");
        internal static readonly int SmokeAtlas3D = Shader.PropertyToID("_RetroSmokeAtlas3D");
        internal static readonly int SmokeMistAtlas = Shader.PropertyToID("_RetroSmokeMistAtlas");
        internal static readonly int SmokeSlots = Shader.PropertyToID("_RetroSmokeSlots");
        internal static readonly int SmokeEmitters = Shader.PropertyToID("_RetroSmokeEmitters");
        internal static readonly int SmokeDisturbers = Shader.PropertyToID("_RetroSmokeDisturbers");
        internal static readonly int SmokeSimParams = Shader.PropertyToID("_RetroSmokeSimParams");
        internal static readonly int SmokeCounts = Shader.PropertyToID("_RetroSmokeCounts");
        internal static readonly int SmokeVelocityIn = Shader.PropertyToID("_RetroSmokeVelocityIn");
        internal static readonly int SmokeDensityIn = Shader.PropertyToID("_RetroSmokeDensityIn");
        internal static readonly int SmokePressureIn = Shader.PropertyToID("_RetroSmokePressureIn");
        internal static readonly int SmokeDivergenceIn = Shader.PropertyToID("_RetroSmokeDivergenceIn");
        internal static readonly int SmokeCurlIn = Shader.PropertyToID("_RetroSmokeCurlIn");
        internal static readonly int SmokeSolidIn = Shader.PropertyToID("_RetroSmokeSolidIn");
        internal static readonly int SmokeVelocityOut = Shader.PropertyToID("_RetroSmokeVelocityOut");
        internal static readonly int SmokeDensityOut = Shader.PropertyToID("_RetroSmokeDensityOut");
        internal static readonly int SmokePressureOut = Shader.PropertyToID("_RetroSmokePressureOut");
        internal static readonly int SmokeDivergenceOut = Shader.PropertyToID("_RetroSmokeDivergenceOut");
        internal static readonly int SmokeCurlOut = Shader.PropertyToID("_RetroSmokeCurlOut");
        internal static readonly int SmokeSolidOut = Shader.PropertyToID("_RetroSmokeSolidOut");
        internal static readonly int BeamGradients = Shader.PropertyToID("_RetroBeamGradients");

        internal static readonly int MeshLightColor = Shader.PropertyToID("_RetroMeshLightColor");
        internal static readonly int MeshLightFade = Shader.PropertyToID("_RetroMeshLightFade");
        internal static readonly int MeshLightDust = Shader.PropertyToID("_RetroMeshLightDust");
        internal static readonly int MeshLightFlicker = Shader.PropertyToID("_RetroMeshLightFlicker");
        internal static readonly int MeshLightAxis = Shader.PropertyToID("_RetroMeshLightAxis");
        internal static readonly int MeshLightPosition = Shader.PropertyToID("_RetroMeshLightPosition");
        internal static readonly int MeshLightCone = Shader.PropertyToID("_RetroMeshLightCone");
        internal static readonly int MeshLightStyle = Shader.PropertyToID("_RetroMeshLightStyle");
        internal static readonly int MeshLightGradient = Shader.PropertyToID("_RetroMeshLightGradient");

        internal static readonly int CRTParams0 = Shader.PropertyToID("_RetroCRTParams0");
        internal static readonly int CRTParams1 = Shader.PropertyToID("_RetroCRTParams1");
        internal static readonly int CRTParams2 = Shader.PropertyToID("_RetroCRTParams2");
        internal static readonly int CRTGrid = Shader.PropertyToID("_RetroCRTGrid");
        internal static readonly int PixelBloom = Shader.PropertyToID("_RetroPixelBloom");
    }
}
