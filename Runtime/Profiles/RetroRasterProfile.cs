using UnityEngine;

namespace RetroPSX
{
    [CreateAssetMenu(menuName = "RetroPSX/Profiles/Raster", fileName = "RetroRasterProfile")]
    [Icon(RetroPSXIcons.Raster)]
    public sealed class RetroRasterProfile : ScriptableObject
    {
        [SerializeField] private RetroRasterMode mode = RetroRasterMode.InternalHeight;
        [SerializeField] private RetroResolutionPreset preset = RetroResolutionPreset.R320x240;
        [SerializeField] private Vector2Int customResolution = new(320, 240);
        [SerializeField, Min(64)] private int internalHeight = 240;
        [SerializeField, Range(0.1f, 1f)] private float scaleFactor = 0.5f;
        [SerializeField] private RetroPresentationMode presentation = RetroPresentationMode.Stretch;
        [SerializeField] private Color letterboxColor = Color.black;

        public RetroRasterMode Mode
        {
            get => mode;
            set { mode = value; OnValidate(); }
        }
        public RetroResolutionPreset Preset
        {
            get => preset;
            set { preset = value; OnValidate(); }
        }
        public Vector2Int CustomResolution
        {
            get => customResolution;
            set { customResolution = value; OnValidate(); }
        }
        public int InternalHeight
        {
            get => internalHeight;
            set { internalHeight = value; OnValidate(); }
        }
        public float ScaleFactor
        {
            get => scaleFactor;
            set { scaleFactor = value; OnValidate(); }
        }
        public RetroPresentationMode Presentation
        {
            get => presentation;
            set { presentation = value; OnValidate(); }
        }
        public Color LetterboxColor
        {
            get => letterboxColor;
            set { letterboxColor = value; OnValidate(); }
        }

        public RetroRasterContext BuildContext(int sourceWidth, int sourceHeight)
        {
            Vector2Int source = new(Mathf.Max(1, sourceWidth), Mathf.Max(1, sourceHeight));
            Vector2Int internalSize = RetroPSXMath.InternalSize(source.x, source.y, mode, preset, customResolution, internalHeight, scaleFactor);
            RectInt viewport = RetroPSXMath.PresentationViewport(source, internalSize, presentation);
            return new RetroRasterContext(source, internalSize, viewport, presentation);
        }

        private void OnValidate()
        {
            customResolution.x = Mathf.Clamp(customResolution.x, 64, 4096);
            customResolution.y = Mathf.Clamp(customResolution.y, 64, 4096);
            internalHeight = Mathf.Clamp(internalHeight, 64, 2160);
            scaleFactor = Mathf.Clamp(scaleFactor, 0.1f, 1f);
        }
    }
}
