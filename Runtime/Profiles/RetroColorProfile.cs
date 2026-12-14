using RetroPSX.Rendering;
using UnityEngine;

namespace RetroPSX
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    [CreateAssetMenu(menuName = "RetroPSX/Profiles/Color", fileName = "RetroColorProfile")]
    [Icon(RetroPSXIcons.Color)]
    public sealed class RetroColorProfile : ScriptableObject
    {
        public const int MinPosterizeLevels = 2;
        public const int MaxPosterizeLevels = 64;

        [SerializeField] private RetroColorMode mode = RetroColorMode.RGB555;
        [SerializeField] private Vector3Int customBits = new(5, 5, 5);
        [SerializeField] private RetroDitherMode materialDither = RetroDitherMode.PSX;
        [SerializeField, Range(0f, 2f)] private float materialDitherStrength = 1f;
        [SerializeField] private bool quantizeFinalImage;
        [SerializeField] private RetroDitherMode finalImageDither = RetroDitherMode.Off;
        [SerializeField, Range(0f, 2f)] private float finalImageDitherStrength = 0.5f;
        [SerializeField] private Texture2D customPattern;
        [SerializeField] private Texture2D blueNoise;
        [SerializeField] private RetroPosterizeMode posterizeMode = RetroPosterizeMode.Off;
        [SerializeField, Range(MinPosterizeLevels, MaxPosterizeLevels)] private int posterizeLevels = 6;
        [SerializeField, Range(0f, 1f)] private float posterizeStrength = 1f;
        [SerializeField] private RetroDitherMode posterizeDither = RetroDitherMode.Off;
        [SerializeField, Range(0f, 1f)] private float posterizeDitherStrength = 1f;
        [SerializeField] private bool paletteEnabled;
        [SerializeField] private RetroPaletteProfile palette;
        [SerializeField, Range(0f, 1f)] private float paletteStrength = 1f;
        [SerializeField] private RetroDitherMode paletteDither = RetroDitherMode.Off;
        [SerializeField, Range(0f, 1f)] private float paletteDitherStrength = 1f;

        public RetroColorMode Mode
        {
            get => mode;
            set { mode = value; OnValidate(); }
        }
        public Vector3Int Bits => RetroPSXMath.ColorBits(mode, customBits);
        public Vector3Int CustomBits
        {
            get => customBits;
            set { customBits = value; OnValidate(); }
        }
        public RetroDitherMode MaterialDither
        {
            get => materialDither;
            set { materialDither = value; OnValidate(); }
        }
        public float MaterialDitherStrength
        {
            get => materialDitherStrength;
            set { materialDitherStrength = value; OnValidate(); }
        }
        public bool QuantizeFinalImage
        {
            get => quantizeFinalImage;
            set { quantizeFinalImage = value; OnValidate(); }
        }
        public RetroDitherMode FinalImageDither
        {
            get => finalImageDither;
            set { finalImageDither = value; OnValidate(); }
        }
        public float FinalImageDitherStrength
        {
            get => finalImageDitherStrength;
            set { finalImageDitherStrength = value; OnValidate(); }
        }
        public Texture2D CustomPattern
        {
            get => customPattern;
            set { customPattern = value; OnValidate(); }
        }
        public Texture2D BlueNoise
        {
            get => blueNoise;
            set { blueNoise = value; OnValidate(); }
        }
        public static Texture2D DefaultBlueNoise => RetroPSXShaderResources.Instance != null ? RetroPSXShaderResources.Instance.DefaultBlueNoise : null;
        public Texture2D EffectiveBlueNoise => blueNoise != null ? blueNoise : DefaultBlueNoise;
        public RetroPosterizeMode PosterizeMode
        {
            get => posterizeMode;
            set { posterizeMode = value; OnValidate(); }
        }
        public int PosterizeLevels
        {
            get => Mathf.Clamp(posterizeLevels, MinPosterizeLevels, MaxPosterizeLevels);
            set { posterizeLevels = value; OnValidate(); }
        }
        public float PosterizeStrength
        {
            get => Mathf.Clamp01(posterizeStrength);
            set { posterizeStrength = value; OnValidate(); }
        }
        public RetroDitherMode PosterizeDither
        {
            get => posterizeDither;
            set { posterizeDither = value; OnValidate(); }
        }
        public float PosterizeDitherStrength
        {
            get => Mathf.Clamp01(posterizeDitherStrength);
            set { posterizeDitherStrength = value; OnValidate(); }
        }
        public bool PaletteEnabled
        {
            get => paletteEnabled;
            set { paletteEnabled = value; OnValidate(); }
        }
        public RetroPaletteProfile Palette
        {
            get => palette;
            set { palette = value; OnValidate(); }
        }
        public float PaletteStrength
        {
            get => Mathf.Clamp01(paletteStrength);
            set { paletteStrength = value; OnValidate(); }
        }
        public RetroDitherMode PaletteDither
        {
            get => paletteDither;
            set { paletteDither = value; OnValidate(); }
        }
        public float PaletteDitherStrength
        {
            get => Mathf.Clamp01(paletteDitherStrength);
            set { paletteDitherStrength = value; OnValidate(); }
        }

        public bool FinalImagePrecisionActive => quantizeFinalImage && mode != RetroColorMode.Off;
        public bool PosterizeActive => posterizeMode != RetroPosterizeMode.Off && PosterizeStrength > 0f;
        public bool PaletteActive => paletteEnabled && PaletteStrength > 0f && palette != null && palette.IsValid;
        public bool PosterizeDitherActive => PosterizeActive && EffectiveDither(posterizeDither) != RetroDitherMode.Off && PosterizeDitherStrength > 0f && !PaletteActive;

        public RetroDitherMode EffectiveDither(RetroDitherMode requested)
        {
            if (!RetroPSXRuntime.Dither)
                return RetroDitherMode.Off;
            if (requested == RetroDitherMode.Custom && customPattern == null)
                return RetroDitherMode.Off;
            if (requested == RetroDitherMode.BlueNoise && EffectiveBlueNoise == null)
                return RetroDitherMode.Off;
            return requested;
        }

        private void OnValidate()
        {
            customBits.x = Mathf.Clamp(customBits.x, 1, 8);
            customBits.y = Mathf.Clamp(customBits.y, 1, 8);
            customBits.z = Mathf.Clamp(customBits.z, 1, 8);
            materialDitherStrength = Mathf.Clamp(materialDitherStrength, 0f, 2f);
            finalImageDitherStrength = Mathf.Clamp(finalImageDitherStrength, 0f, 2f);
            posterizeLevels = Mathf.Clamp(posterizeLevels, MinPosterizeLevels, MaxPosterizeLevels);
            posterizeStrength = Mathf.Clamp01(posterizeStrength);
            posterizeDitherStrength = Mathf.Clamp01(posterizeDitherStrength);
            paletteStrength = Mathf.Clamp01(paletteStrength);
            paletteDitherStrength = Mathf.Clamp01(paletteDitherStrength);
        }
    }
}
