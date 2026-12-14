using UnityEngine;

namespace RetroPSX
{
    [CreateAssetMenu(menuName = "RetroPSX/Profiles/Fog", fileName = "RetroFogProfile")]
    [Icon(RetroPSXIcons.Fog)]
    public sealed class RetroFogProfile : ScriptableObject
    {
        public const float MinimumCellSize = 0.25f;
        public const float MaximumCellSize = 4f;
        private const float MinimumFarGap = 0.01f;
        private const int MaximumSteps = 64;
        private const float MaximumStrength = 2f;
        private const float MaximumDensity = 0.5f;
        private const float MaximumHeightFalloff = 2f;
        private const float MaximumLightResponse = 2f;
        private const float MaximumWindSpeed = 10f;
        private const float MaximumReaction = 4f;
        private const float MinimumNoiseScale = 0.01f;
        private const float MinimumRecovery = 0.05f;
        private const float MaximumRecovery = 4f;

        [SerializeField] private RetroFogMode mode = RetroFogMode.DistanceColor;
        [SerializeField] private Color color = new(0.42f, 0.43f, 0.46f, 1f);
        [SerializeField, Range(0f, MaximumStrength)] private float strength = 1f;
        [SerializeField, Tooltip("Renders the fog as a simulated 3D volume over the whole frame, in HDR before the canonical resolve. Off keeps per-material distance fog.")]
        private bool applyToWholeFrame;
        [Header("Distance")]
        [SerializeField, Min(0f), Tooltip("Clear radius around the camera. Fog thickens to full density by this distance.")]
        private float nearDistance = 12f;
        [SerializeField, Min(MinimumFarGap), Tooltip("Raymarched depth of the fog volume. Anything farther is fogged by the same medium, analytically.")]
        private float farDistance = 42f;
        [SerializeField, Range(0, MaximumSteps), Tooltip("Distance bands of Stepped Distance Color material fog.")]
        private int steps;
        [Header("Volume")]
        [SerializeField, Range(0f, MaximumDensity), Tooltip("Fog per meter at the base height.")]
        private float density = 0.05f;
        [SerializeField, Tooltip("World height where the fog is densest.")]
        private float baseHeight;
        [SerializeField, Range(0f, MaximumHeightFalloff), Tooltip("How quickly the fog thins above the base height.")]
        private float heightFalloff = 0.15f;
        [SerializeField, Range(0f, 1f), Tooltip("How much fog covers the sky and other background.")]
        private float skyCoverage = 1f;
        [SerializeField, Range(0f, MaximumLightResponse), Tooltip("How strongly the sun and volumetric lights brighten the fog. Requires Volumetrics.")]
        private float lightResponse = 0.5f;
        [Header("Wind and Turbulence")]
        [SerializeField, Tooltip("World direction the fog drifts toward.")]
        private Vector3 windDirection = new(1f, 0f, 0.35f);
        [SerializeField, Range(0f, MaximumWindSpeed), Tooltip("Drift speed in meters per second.")]
        private float windSpeed = 0.8f;
        [SerializeField, Range(0f, MaximumReaction), Tooltip("Swirling motion added to the wind.")]
        private float turbulence = 0.6f;
        [SerializeField, Range(MinimumNoiseScale, 1f), Tooltip("Size of the fog clumps. Lower values make larger clumps.")]
        private float noiseScale = 0.08f;
        [SerializeField, Range(0f, 1f), Tooltip("Contrast between thick and thin patches.")]
        private float noiseStrength = 0.55f;
        [Header("Interaction")]
        [SerializeField, Range(0f, MaximumReaction), Tooltip("How strongly moving Fog Obstacles drag, swirl and clear the fog.")]
        private float motionReaction = 1f;
        [SerializeField, Range(0f, MaximumReaction), Tooltip("How strongly Fog Obstacles deflect the drifting fog around them.")]
        private float obstacleReaction = 1f;
        [SerializeField, Range(MinimumRecovery, MaximumRecovery), Tooltip("How fast disturbed fog settles back.")]
        private float recovery = 0.5f;
        [SerializeField, Range(MinimumCellSize, MaximumCellSize), Tooltip("Size of one simulation cell in meters. The simulated volume follows the camera.")]
        private float cellSize = 1f;

        public RetroFogMode Mode
        {
            get => mode;
            set { mode = value; OnValidate(); }
        }
        public Color Color
        {
            get => color;
            set { color = value; OnValidate(); }
        }
        public float NearDistance
        {
            get => nearDistance;
            set { nearDistance = value; OnValidate(); }
        }
        public float FarDistance
        {
            get => farDistance;
            set { farDistance = value; OnValidate(); }
        }
        public int Steps
        {
            get => steps;
            set { steps = value; OnValidate(); }
        }
        public float Strength
        {
            get => strength;
            set { strength = value; OnValidate(); }
        }
        public bool ApplyToWholeFrame
        {
            get => applyToWholeFrame;
            set { applyToWholeFrame = value; OnValidate(); }
        }
        public bool Enabled => mode != RetroFogMode.Off;
        public bool IsVolume => Enabled && applyToWholeFrame;
        public float Density
        {
            get => density;
            set { density = value; OnValidate(); }
        }
        public float BaseHeight
        {
            get => baseHeight;
            set { baseHeight = value; OnValidate(); }
        }
        public float HeightFalloff
        {
            get => heightFalloff;
            set { heightFalloff = value; OnValidate(); }
        }
        public float SkyCoverage
        {
            get => skyCoverage;
            set { skyCoverage = value; OnValidate(); }
        }
        public float LightResponse
        {
            get => lightResponse;
            set { lightResponse = value; OnValidate(); }
        }
        public Vector3 WindVelocity => windDirection.sqrMagnitude > 0f ? windDirection.normalized * windSpeed : Vector3.zero;
        public Vector3 WindDirection
        {
            get => windDirection;
            set => windDirection = value;
        }
        public float WindSpeed
        {
            get => windSpeed;
            set { windSpeed = value; OnValidate(); }
        }
        public float Turbulence
        {
            get => turbulence;
            set { turbulence = value; OnValidate(); }
        }
        public float NoiseScale
        {
            get => noiseScale;
            set { noiseScale = value; OnValidate(); }
        }
        public float NoiseStrength
        {
            get => noiseStrength;
            set { noiseStrength = value; OnValidate(); }
        }
        public float MotionReaction
        {
            get => motionReaction;
            set { motionReaction = value; OnValidate(); }
        }
        public float ObstacleReaction
        {
            get => obstacleReaction;
            set { obstacleReaction = value; OnValidate(); }
        }
        public float Recovery
        {
            get => recovery;
            set { recovery = value; OnValidate(); }
        }
        public float CellSize
        {
            get => cellSize;
            set { cellSize = value; OnValidate(); }
        }

        private void OnValidate()
        {
            nearDistance = Mathf.Max(0f, nearDistance);
            farDistance = Mathf.Max(nearDistance + MinimumFarGap, farDistance);
            steps = Mathf.Clamp(steps, 0, MaximumSteps);
            strength = Mathf.Clamp(strength, 0f, MaximumStrength);
            density = Mathf.Clamp(density, 0f, MaximumDensity);
            heightFalloff = Mathf.Clamp(heightFalloff, 0f, MaximumHeightFalloff);
            skyCoverage = Mathf.Clamp01(skyCoverage);
            lightResponse = Mathf.Clamp(lightResponse, 0f, MaximumLightResponse);
            windSpeed = Mathf.Clamp(windSpeed, 0f, MaximumWindSpeed);
            turbulence = Mathf.Clamp(turbulence, 0f, MaximumReaction);
            noiseScale = Mathf.Clamp(noiseScale, MinimumNoiseScale, 1f);
            noiseStrength = Mathf.Clamp01(noiseStrength);
            motionReaction = Mathf.Clamp(motionReaction, 0f, MaximumReaction);
            obstacleReaction = Mathf.Clamp(obstacleReaction, 0f, MaximumReaction);
            recovery = Mathf.Clamp(recovery, MinimumRecovery, MaximumRecovery);
            cellSize = Mathf.Clamp(cellSize, MinimumCellSize, MaximumCellSize);
        }
    }
}
