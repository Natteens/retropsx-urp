using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Serialization;

namespace RetroPSX
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct RetroSmokeVolumeData
    {
        internal const int Stride = 7 * 4 * sizeof(float);

        public Vector4 PositionSlot;
        public Vector4 HalfExtentsDensity;
        public Vector4 Rotation;
        public Vector4 ColorEdge;
        public Vector4 Shape;
        public Vector4 Style;
        public Vector4 Wind;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct RetroSmokeSlotData
    {
        internal const int Stride = 7 * 4 * sizeof(float);

        public Vector4 PositionResolution;
        public Vector4 HalfExtentsMode;
        public Vector4 Rotation;
        public Vector4 WindVorticity;
        public Vector4 Forces;
        public Vector4 Ambient;
        public Vector4 Step;
    }

    [ExecuteAlways, DisallowMultipleComponent]
    [Icon(RetroPSXIcons.SmokeVolume)]
    public sealed class RetroSmokeVolume : MonoBehaviour, IRetroCullable
    {
        internal const float NoSlot = -1f;
        internal const int MistLowResolution = 64;
        internal const int MistHighResolution = 128;
        internal const int PlumeLowResolution = 32;
        internal const int PlumeHighResolution = 48;
        private const float MinimumSize = 0.1f;
        private const float MaximumDensity = 8f;
        private const float MinimumEdgeFalloff = 0.01f;
        private const float MaximumHeightFalloff = 4f;
        private const float MinimumNoiseScale = 0.01f;
        private const float MaximumNoiseScale = 4f;
        private const float MaximumLightResponse = 2f;
        private const float MaximumMotion = 4f;
        private const float MaximumBuoyancy = 8f;
        private const float MaximumRate = 4f;
        private const float SinkShare = 0.1f;
        private const int MaximumBands = 8;
        private const float Half = 0.5f;
        private const float MinimumColorWeight = 0.01f;
        private const float DefaultSurfaceFade = 0.75f;

        [SerializeField, Tooltip("Ground Mist is a low layer the player wades through. Plume is a rising 3D column of smoke fed by emitters.")]
        private RetroSmokeMode mode = RetroSmokeMode.GroundMist;
        [SerializeField, Tooltip("Simulation grid. Low is 64x64 for mist and 32x32x32 for plumes; High is 128x128 and 48x48x48.")]
        private RetroSmokeResolution resolution = RetroSmokeResolution.Low;
        [SerializeField] private Color color = new(0.62f, 0.65f, 0.68f, 1f);
        [SerializeField, Range(0f, MaximumDensity)] private float density = 1f;
        [SerializeField] private Vector3 center;
        [SerializeField] private Vector3 size = new(12f, 1.2f, 12f);
        [SerializeField, Range(MinimumEdgeFalloff, 1f), Tooltip("Share of the volume used to fade into the clear air.")]
        private float edgeFalloff = 0.3f;
        [SerializeField, Range(0f, MaximumHeightFalloff), Tooltip("How quickly the smoke thins toward the top of the volume.")]
        private float heightFalloff = 0.15f;
        [SerializeField, Min(0f), Tooltip("Distance over which the smoke thins where it meets floors and walls.")]
        private float surfaceFade = DefaultSurfaceFade;
        [Header("Ambient")]
        [SerializeField, Range(0f, 1f), Tooltip("Smoke the volume keeps on its own. For Ground Mist it is the mist height, as a share of the volume.")]
        private float fill = 0.55f;
        [FormerlySerializedAs("recovery")]
        [SerializeField, Range(0f, MaximumRate), Tooltip("How fast disturbed smoke is refilled toward the ambient level, per second.")]
        private float refillRate = 0.35f;
        [SerializeField, Range(MinimumNoiseScale, MaximumNoiseScale), Tooltip("Size of the ambient patches. Lower values make larger, softer patches.")]
        private float noiseScale = 0.35f;
        [SerializeField, Range(0f, 1f), Tooltip("Contrast of the ambient patches.")]
        private float noiseStrength = 0.65f;
        [Header("Motion")]
        [FormerlySerializedAs("scrollVelocity")]
        [SerializeField, Tooltip("Wind inside the volume, in world meters per second.")]
        private Vector3 wind = new(0.25f, 0f, 0.15f);
        [FormerlySerializedAs("turbulence")]
        [SerializeField, Range(0f, MaximumMotion), Tooltip("Vorticity confinement. Keeps curls and eddies alive.")]
        private float vorticity = 1f;
        [FormerlySerializedAs("obstacleReaction")]
        [SerializeField, Range(0f, MaximumMotion), Tooltip("How strongly Smoke Disturbers push and swirl this smoke.")]
        private float disturberReaction = 1f;
        [SerializeField, Range(0f, MaximumRate), Tooltip("How fast smoke above the ambient level fades away, per second.")]
        private float dissipation = 0.35f;
        [Header("Plume")]
        [SerializeField, Range(0f, MaximumBuoyancy), Tooltip("Upward lift of hot smoke.")]
        private float buoyancy = 3f;
        [SerializeField, Range(0f, MaximumRate), Tooltip("How fast the smoke loses its heat and stops rising, per second.")]
        private float cooling = 0.6f;
        [Header("Look")]
        [SerializeField, Range(0f, MaximumLightResponse)] private float lightResponse = 0.6f;
        [SerializeField, Range(0, MaximumBands), Tooltip("Quantizes the density into dithered bands. Zero keeps it smooth.")]
        private int densityBands;

        public RetroSmokeMode Mode
        {
            get => mode;
            set { mode = value; OnValidate(); }
        }
        public RetroSmokeResolution Resolution
        {
            get => resolution;
            set { resolution = value; OnValidate(); }
        }
        public Color Color
        {
            get => color;
            set { color = value; OnValidate(); }
        }
        public float Density
        {
            get => density;
            set { density = value; OnValidate(); }
        }
        public Vector3 Center
        {
            get => center;
            set => center = value;
        }
        public Vector3 Size
        {
            get => size;
            set { size = value; OnValidate(); }
        }
        public float Fill
        {
            get => fill;
            set { fill = value; OnValidate(); }
        }
        public float RefillRate
        {
            get => refillRate;
            set { refillRate = value; OnValidate(); }
        }
        public Vector3 Wind
        {
            get => wind;
            set => wind = value;
        }
        public float Vorticity
        {
            get => vorticity;
            set { vorticity = value; OnValidate(); }
        }
        public float DisturberReaction
        {
            get => disturberReaction;
            set { disturberReaction = value; OnValidate(); }
        }
        public float Dissipation
        {
            get => dissipation;
            set { dissipation = value; OnValidate(); }
        }
        public float Buoyancy
        {
            get => buoyancy;
            set { buoyancy = value; OnValidate(); }
        }
        public float Cooling
        {
            get => cooling;
            set { cooling = value; OnValidate(); }
        }
        public int DensityBands
        {
            get => densityBands;
            set { densityBands = value; OnValidate(); }
        }
        public float EdgeFalloff => edgeFalloff;
        public float HeightFalloff => heightFalloff;
        public float SurfaceFade => surfaceFade;
        public float NoiseScale => noiseScale;
        public float NoiseStrength => noiseStrength;
        public float LightResponse => lightResponse;

        internal int GridResolution => mode == RetroSmokeMode.Plume
            ? resolution == RetroSmokeResolution.High ? PlumeHighResolution : PlumeLowResolution
            : resolution == RetroSmokeResolution.High ? MistHighResolution : MistLowResolution;

        internal int VisibleFrame { get; set; } = int.MinValue;

        internal Vector3 WorldCenter => transform.TransformPoint(center);

        internal Vector3 WorldHalfExtents
        {
            get
            {
                Vector3 scale = transform.lossyScale;
                return new Vector3(Mathf.Abs(size.x * scale.x), Mathf.Abs(size.y * scale.y), Mathf.Abs(size.z * scale.z)) * Half;
            }
        }

        internal float BoundingRadius => WorldHalfExtents.magnitude;

        internal RetroSmokeVolumeData Pack(float slot)
        {
            Transform cached = transform;
            Vector3 worldCenter = cached.TransformPoint(center);
            Vector3 halfExtents = WorldHalfExtents;
            Quaternion rotation = cached.rotation;
            Color linear = color.linear;
            bool plume = mode == RetroSmokeMode.Plume;
            return new RetroSmokeVolumeData
            {
                PositionSlot = new Vector4(worldCenter.x, worldCenter.y, worldCenter.z, slot),
                HalfExtentsDensity = new Vector4(halfExtents.x, halfExtents.y, halfExtents.z, density),
                Rotation = new Vector4(rotation.x, rotation.y, rotation.z, rotation.w),
                ColorEdge = new Vector4(linear.r, linear.g, linear.b, edgeFalloff),
                Shape = new Vector4(plume ? 1f : 0f, GridResolution, heightFalloff, surfaceFade),
                Style = new Vector4(lightResponse, densityBands, fill, noiseStrength),
                Wind = new Vector4(wind.x, plume ? wind.y : 0f, wind.z, noiseScale)
            };
        }

        internal RetroSmokeSlotData PackSlot(float deltaTime, bool reset, float time)
        {
            Transform cached = transform;
            Vector3 worldCenter = cached.TransformPoint(center);
            Vector3 halfExtents = WorldHalfExtents;
            Quaternion rotation = cached.rotation;
            Vector3 localWind = Quaternion.Inverse(rotation) * wind;
            bool plume = mode == RetroSmokeMode.Plume;
            if (!plume)
                localWind.y = 0f;
            return new RetroSmokeSlotData
            {
                PositionResolution = new Vector4(worldCenter.x, worldCenter.y, worldCenter.z, GridResolution),
                HalfExtentsMode = new Vector4(halfExtents.x, halfExtents.y, halfExtents.z, plume ? 1f : 0f),
                Rotation = new Vector4(rotation.x, rotation.y, rotation.z, rotation.w),
                WindVorticity = new Vector4(localWind.x, localWind.y, localWind.z, vorticity),
                Forces = new Vector4(plume ? buoyancy : 0f, plume ? buoyancy * SinkShare : 0f, dissipation, cooling),
                Ambient = new Vector4(fill, refillRate, noiseScale, noiseStrength),
                Step = new Vector4(reset ? 0f : deltaTime, reset ? 1f : 0f, time, disturberReaction)
            };
        }

        bool IRetroCullable.TryGetCullSphere(out Vector4 sphere, out float weight)
        {
            Vector3 worldCenter = WorldCenter;
            Vector3 halfExtents = WorldHalfExtents;
            sphere = new Vector4(worldCenter.x, worldCenter.y, worldCenter.z, halfExtents.magnitude);
            weight = density * Mathf.Max(color.maxColorComponent, MinimumColorWeight);
            return weight > 0f && halfExtents.sqrMagnitude > 0f;
        }

        private void OnEnable() => RetroAtmosphereRegistry<RetroSmokeVolume>.Register(this);
        private void OnDisable() => RetroAtmosphereRegistry<RetroSmokeVolume>.Unregister(this);

        private void OnValidate()
        {
            size.x = Mathf.Max(MinimumSize, size.x);
            size.y = Mathf.Max(MinimumSize, size.y);
            size.z = Mathf.Max(MinimumSize, size.z);
            density = Mathf.Clamp(density, 0f, MaximumDensity);
            edgeFalloff = Mathf.Clamp(edgeFalloff, MinimumEdgeFalloff, 1f);
            heightFalloff = Mathf.Clamp(heightFalloff, 0f, MaximumHeightFalloff);
            surfaceFade = Mathf.Max(0f, surfaceFade);
            fill = Mathf.Clamp01(fill);
            refillRate = Mathf.Clamp(refillRate, 0f, MaximumRate);
            noiseScale = Mathf.Clamp(noiseScale, MinimumNoiseScale, MaximumNoiseScale);
            noiseStrength = Mathf.Clamp01(noiseStrength);
            vorticity = Mathf.Clamp(vorticity, 0f, MaximumMotion);
            disturberReaction = Mathf.Clamp(disturberReaction, 0f, MaximumMotion);
            dissipation = Mathf.Clamp(dissipation, 0f, MaximumRate);
            buoyancy = Mathf.Clamp(buoyancy, 0f, MaximumBuoyancy);
            cooling = Mathf.Clamp(cooling, 0f, MaximumRate);
            lightResponse = Mathf.Clamp(lightResponse, 0f, MaximumLightResponse);
            densityBands = Mathf.Clamp(densityBands, 0, MaximumBands);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = color;
            Gizmos.matrix = Matrix4x4.TRS(transform.TransformPoint(center), transform.rotation, transform.lossyScale);
            Gizmos.DrawWireCube(Vector3.zero, size);
            if (mode != RetroSmokeMode.GroundMist)
                return;
            Gizmos.DrawWireCube(new Vector3(0f, (fill - Half) * size.y, 0f), new Vector3(size.x, 0f, size.z));
        }
    }
}
