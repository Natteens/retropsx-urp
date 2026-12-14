using UnityEngine;

namespace RetroPSX
{
    [CreateAssetMenu(menuName = "RetroPSX/Profiles/Geometry", fileName = "RetroGeometryProfile")]
    [Icon(RetroPSXIcons.Geometry)]
    public sealed class RetroGeometryProfile : ScriptableObject
    {
        [SerializeField] private RetroGeometryPrecisionMode precisionMode = RetroGeometryPrecisionMode.AuthenticInteger;
        [SerializeField, Range(0f, 1f)] private float snapStrength = 1f;
        [SerializeField, Range(0.25f, 4f)] private float precisionScale = 1f;
        [SerializeField, Range(0f, 1f)] private float distanceInfluence;
        [SerializeField, Min(0f)] private float nearCameraFade = 0.2f;
        [SerializeField] private RetroAffineMode affineMode = RetroAffineMode.Authentic;
        [SerializeField, Range(0f, 1f)] private float affineStrength = 1f;

        public RetroGeometryPrecisionMode PrecisionMode
        {
            get => precisionMode;
            set { precisionMode = value; OnValidate(); }
        }
        public float SnapStrength
        {
            get => snapStrength;
            set { snapStrength = value; OnValidate(); }
        }
        public float PrecisionScale
        {
            get => precisionScale;
            set { precisionScale = value; OnValidate(); }
        }
        public float DistanceInfluence
        {
            get => distanceInfluence;
            set { distanceInfluence = value; OnValidate(); }
        }
        public float NearCameraFade
        {
            get => nearCameraFade;
            set { nearCameraFade = value; OnValidate(); }
        }
        public RetroAffineMode AffineMode
        {
            get => affineMode;
            set { affineMode = value; OnValidate(); }
        }
        public float AffineStrength
        {
            get => affineStrength;
            set { affineStrength = value; OnValidate(); }
        }

        private void OnValidate()
        {
            snapStrength = Mathf.Clamp01(snapStrength);
            precisionScale = Mathf.Clamp(precisionScale, 0.25f, 4f);
            distanceInfluence = Mathf.Clamp01(distanceInfluence);
            nearCameraFade = Mathf.Max(0f, nearCameraFade);
            affineStrength = Mathf.Clamp01(affineStrength);
        }
    }
}
