using UnityEngine;

namespace RetroPSX
{
    [CreateAssetMenu(menuName = "RetroPSX/Profiles/Volumetrics", fileName = "RetroVolumetricProfile")]
    public sealed class RetroVolumetricProfile : ScriptableObject
    {
        public const int LocalLightCapacity = 32;
        private const int MinimumDivisor = 1;
        private const int MaximumDivisor = 8;
        private const int MinimumRaySteps = 4;
        private const int MaximumRaySteps = 128;
        private const float MinimumDistance = 0.01f;
        private const float MaximumDensity = 2f;
        private const float MaximumMedium = 4f;
        private const float MaximumAnisotropy = 0.8f;
        private const float MinimumContrast = 0.5f;
        private const float MaximumContrast = 4f;
        private const float MinimumEdgeSharpness = 0.25f;
        private const float MaximumEdgeSharpness = 16f;
        private const int DefaultLocalLights = 8;

        [SerializeField] private bool enabled;
        [Header("Sampling")]
        [SerializeField] private RetroVolumetricQuality quality = RetroVolumetricQuality.Medium;
        [SerializeField, Range(MinimumDivisor, MaximumDivisor)] private int resolutionDivisor = 2;
        [SerializeField, Range(MinimumRaySteps, MaximumRaySteps)] private int raySteps = 28;
        [SerializeField, Tooltip("Keeps the volumetric texels crisp. Resolution is set by Quality or the Custom divisor.")]
        private bool pixelated;
        [SerializeField, Range(0f, 1f), Tooltip("Ordered PSX Bayer offset of every ray. Turns step aliasing into a fine retro grain instead of hard bands.")]
        private float rayDither = 1f;
        [SerializeField, Tooltip("Cycles the Bayer offset every frame so the grain averages out over time.")]
        private bool temporalDither = true;
        [Header("Atmosphere")]
        [SerializeField, Min(MinimumDistance)] private float maxDistance = 40f;
        [SerializeField, Range(0f, MaximumDensity)] private float density = 0.045f;
        [SerializeField] private float baseHeight;
        [SerializeField, Range(0f, MaximumMedium)] private float heightFalloff = 0.35f;
        [SerializeField, Range(0f, MaximumMedium)] private float extinction = 1f;
        [SerializeField, Range(0f, MaximumMedium)] private float scattering = 1f;
        [SerializeField, Range(-MaximumAnisotropy, MaximumAnisotropy)] private float anisotropy = 0.15f;
        [SerializeField] private Color ambient = new(0.08f, 0.09f, 0.12f, 1f);
        [SerializeField, Range(0f, 1f), Tooltip("Share of the ambient scattering kept where the main light is blocked. Lower keeps closed rooms dark.")]
        private float ambientInShadow = 1f;
        [SerializeField, Min(0f), Tooltip("Distance over which the atmosphere fades in from the camera. Sun shafts are not faded.")]
        private float nearFade;
        [Header("Directional Light")]
        [SerializeField, Range(0f, 1f)] private float directionalContribution = 0.75f;
        [SerializeField, Tooltip("Shapes the main directional light's scattering through shadowed atmosphere with Directional Contrast.")]
        private bool stylizedDirectional;
        [SerializeField, Tooltip("Multiplies the main directional light color.")]
        private Color directionalTint = Color.white;
        [SerializeField, Range(MinimumContrast, MaximumContrast), Tooltip("Curve on the integrated sun visibility. One is physical; higher narrows partially shadowed rays, lower lifts them.")]
        private float directionalContrast = 1f;
        [Header("Directional Sun Shafts")]
        [SerializeField, Range(0f, 1f), Tooltip("Scattering density of sunlit air, independent of the atmosphere. Shafts follow the main light and its shadows; open, fully lit air adds no veil. Zero disables them.")]
        private float sunShafts;
        [Header("Local Lights")]
        [SerializeField, Tooltip("Layers whose Retro Volumetric Lights and Retro Mesh Lights render. Leave character layers out so their lights never leak onto them.")]
        private LayerMask lightLayers = ~0;
        [SerializeField, Range(1, LocalLightCapacity), Tooltip("Most relevant visible local lights kept each frame, ranked by intensity, range and distance.")]
        private int maximumLocalLights = DefaultLocalLights;
        [Header("Depth")]
        [SerializeField, Min(0f)] private float geometryDepthBias = 0.05f;
        [SerializeField, Range(MinimumEdgeSharpness, MaximumEdgeSharpness), Tooltip("How strictly a volumetric sample must lie on the pixel's surface during reconstruction, including Pixelated.")]
        private float depthEdgeSharpness = 4f;

        public bool Enabled => enabled;
        public RetroVolumetricQuality Quality => quality;
        public float MaxDistance => maxDistance;
        public float Density => density;
        public float BaseHeight => baseHeight;
        public float HeightFalloff => heightFalloff;
        public float Extinction => extinction;
        public float Scattering => scattering;
        public float Anisotropy => anisotropy;
        public Color Ambient => ambient;
        public float AmbientInShadow => ambientInShadow;
        public float DirectionalContribution => directionalContribution;
        public float RayDither => rayDither;
        public bool TemporalDither => temporalDither;
        public LayerMask LightLayers => lightLayers;
        public int MaximumLocalLights => maximumLocalLights;
        internal bool Pixelated => pixelated;
        internal bool StylizedDirectional => stylizedDirectional;
        internal float DirectionalContrast => directionalContrast;
        internal float SunShafts => sunShafts;
        internal float NearFade => nearFade;
        internal Color DirectionalTint => directionalTint.linear;
        public float GeometryDepthBias => geometryDepthBias;
        public float DepthEdgeSharpness => depthEdgeSharpness;

        public void GetQuality(out int divisor, out int steps)
        {
            divisor = resolutionDivisor;
            steps = raySteps;
            RetroPSXMath.VolumetricQuality(quality, ref divisor, ref steps);
        }

        private void OnValidate()
        {
            resolutionDivisor = Mathf.Clamp(resolutionDivisor, MinimumDivisor, MaximumDivisor);
            raySteps = Mathf.Clamp(raySteps, MinimumRaySteps, MaximumRaySteps);
            rayDither = Mathf.Clamp01(rayDither);
            maxDistance = Mathf.Max(MinimumDistance, maxDistance);
            density = Mathf.Clamp(density, 0f, MaximumDensity);
            heightFalloff = Mathf.Clamp(heightFalloff, 0f, MaximumMedium);
            extinction = Mathf.Clamp(extinction, 0f, MaximumMedium);
            scattering = Mathf.Clamp(scattering, 0f, MaximumMedium);
            anisotropy = Mathf.Clamp(anisotropy, -MaximumAnisotropy, MaximumAnisotropy);
            directionalContribution = Mathf.Clamp01(directionalContribution);
            directionalContrast = Mathf.Clamp(directionalContrast, MinimumContrast, MaximumContrast);
            geometryDepthBias = Mathf.Max(0f, geometryDepthBias);
            depthEdgeSharpness = Mathf.Clamp(depthEdgeSharpness, MinimumEdgeSharpness, MaximumEdgeSharpness);
            maximumLocalLights = Mathf.Clamp(maximumLocalLights, 1, LocalLightCapacity);
            sunShafts = Mathf.Clamp01(sunShafts);
            nearFade = Mathf.Max(0f, nearFade);
            ambientInShadow = Mathf.Clamp01(ambientInShadow);
        }
    }
}
