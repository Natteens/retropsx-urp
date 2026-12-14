using UnityEngine;

namespace RetroPSX
{
    [CreateAssetMenu(menuName = "RetroPSX/Profiles/Lighting", fileName = "RetroLightingProfile")]
    [Icon(RetroPSXIcons.Lighting)]
    public sealed class RetroLightingProfile : ScriptableObject
    {
        [SerializeField] private RetroLightingMode defaultMode = RetroLightingMode.VertexLit;
        [SerializeField] private Color ambientColor = new(0.22f, 0.22f, 0.24f, 1f);
        [SerializeField, Range(0f, 4f)] private float intensity = 1f;
        [SerializeField, Range(0, 8)] private int additionalLightLimit = 3;
        [SerializeField, Range(0f, 2f)] private float vertexLightExaggeration = 1f;

        public RetroLightingMode DefaultMode
        {
            get => defaultMode;
            set { defaultMode = value; OnValidate(); }
        }
        public Color AmbientColor
        {
            get => ambientColor;
            set { ambientColor = value; OnValidate(); }
        }
        public float Intensity
        {
            get => intensity;
            set { intensity = value; OnValidate(); }
        }
        public int AdditionalLightLimit
        {
            get => additionalLightLimit;
            set { additionalLightLimit = value; OnValidate(); }
        }
        public float VertexLightExaggeration
        {
            get => vertexLightExaggeration;
            set { vertexLightExaggeration = value; OnValidate(); }
        }

        private void OnValidate()
        {
            intensity = Mathf.Clamp(intensity, 0f, 4f);
            additionalLightLimit = Mathf.Clamp(additionalLightLimit, 0, 8);
            vertexLightExaggeration = Mathf.Clamp(vertexLightExaggeration, 0f, 2f);
        }
    }
}
