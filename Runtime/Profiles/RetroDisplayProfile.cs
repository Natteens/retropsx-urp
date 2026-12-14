using UnityEngine;

namespace RetroPSX
{
    [CreateAssetMenu(menuName = "RetroPSX/Profiles/Display", fileName = "RetroDisplayProfile")]
    [Icon(RetroPSXIcons.Display)]
    public sealed class RetroDisplayProfile : ScriptableObject
    {
        public const float DefaultScanlines = 0.5f;
        public const float DefaultMaskStrength = 0.3f;
        public const float DefaultCurvature = 0.03f;
        public const float DefaultVignette = 0.12f;

        [SerializeField] private bool enabled;
        [SerializeField, Range(0f, 1f), Tooltip("Darkens the gap between the console's scanlines. Follows the internal raster rows, so 240p shows 240 lines.")] private float scanlines = DefaultScanlines;
        [SerializeField, Range(0f, 1f), Tooltip("Strength of the RGB phosphor mask, drawn at display pixel scale. Zero turns it off.")] private float maskStrength = DefaultMaskStrength;
        [SerializeField] private RetroCRTMaskMode maskMode = RetroCRTMaskMode.ApertureGrille;
        [SerializeField, Range(0f, 0.2f), Tooltip("Bends the picture like a tube screen. Zero keeps the image flat, with no black border.")] private float curvature = DefaultCurvature;
        [SerializeField, Range(0f, 0.2f)] private float overscan;
        [SerializeField, Range(0f, 1f), Tooltip("Darkens the corners of the screen. Zero turns it off.")] private float vignette = DefaultVignette;
        [SerializeField, Range(0f, 2f)] private float horizontalBleed = 0.15f;
        [SerializeField, Range(0f, 2f)] private float chromaBleed = 0.06f;
        [SerializeField, Range(0f, 2f)] private float chromaticMisalignment = 0.1f;
        [SerializeField, Range(0f, 1f)] private float signalNoise = 0.015f;
        [SerializeField, Range(0.5f, 2f)] private float brightness = 1f;
        [SerializeField] private bool interlacing;
        [SerializeField, Range(0f, 1f)] private float pixelBloom = 0.05f;

        public bool Enabled
        {
            get => enabled;
            set => enabled = value;
        }
        public float Scanlines
        {
            get => scanlines;
            set => scanlines = value;
        }
        public float MaskStrength
        {
            get => maskStrength;
            set => maskStrength = value;
        }
        public RetroCRTMaskMode MaskMode
        {
            get => maskMode;
            set => maskMode = value;
        }
        public float Curvature
        {
            get => curvature;
            set => curvature = value;
        }
        public float Overscan
        {
            get => overscan;
            set => overscan = value;
        }
        public float Vignette
        {
            get => vignette;
            set => vignette = value;
        }
        public float HorizontalBleed
        {
            get => horizontalBleed;
            set => horizontalBleed = value;
        }
        public float ChromaBleed
        {
            get => chromaBleed;
            set => chromaBleed = value;
        }
        public float ChromaticMisalignment
        {
            get => chromaticMisalignment;
            set => chromaticMisalignment = value;
        }
        public float SignalNoise
        {
            get => signalNoise;
            set => signalNoise = value;
        }
        public float Brightness
        {
            get => brightness;
            set => brightness = value;
        }
        public bool Interlacing
        {
            get => interlacing;
            set => interlacing = value;
        }
        public float PixelBloom
        {
            get => pixelBloom;
            set => pixelBloom = value;
        }
    }
}
