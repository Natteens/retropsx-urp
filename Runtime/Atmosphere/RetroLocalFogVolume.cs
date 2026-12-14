using System.Runtime.InteropServices;
using UnityEngine;

namespace RetroPSX
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct RetroLocalFogVolumeData
    {
        internal const int Stride = 8 * 4 * sizeof(float);

        public Vector4 PositionRadius;
        public Vector4 HalfExtentsDensity;
        public Vector4 Rotation;
        public Vector4 ColorEdge;
        public Vector4 NoiseParams;
        public Vector4 WindFade;
        public Vector4 Motion;
        public Vector4 State;
    }

    [ExecuteAlways, DisallowMultipleComponent]
    [Icon(RetroPSXIcons.LocalFogVolume)]
    public sealed class RetroLocalFogVolume : MonoBehaviour, IRetroCullable
    {
        internal const float NoSlot = -1f;
        private const float MinimumSize = 0.1f;
        private const float MaximumDensity = 4f;
        private const float MinimumEdgeFalloff = 0.01f;
        private const float MaximumHeightFalloff = 4f;
        private const float MinimumNoiseScale = 0.01f;
        private const float MaximumNoiseScale = 4f;
        private const float MaximumLightResponse = 2f;
        private const float MaximumReaction = 4f;
        private const float MinimumRecovery = 0.05f;
        private const float MaximumRecovery = 4f;
        private const float Half = 0.5f;
        private const float MinimumColorWeight = 0.01f;
        private const float DefaultSurfaceFade = 0.75f;

        [SerializeField] private Color color = new(0.62f, 0.65f, 0.68f, 1f);
        [SerializeField, Range(0f, MaximumDensity)] private float density = 0.35f;
        [SerializeField] private Vector3 center;
        [SerializeField] private Vector3 size = new(6f, 3f, 6f);
        [SerializeField, Range(MinimumEdgeFalloff, 1f), Tooltip("Share of the volume used to fade into the clear air. Corners are rounded, so the box never reads as a box.")]
        private float edgeFalloff = 0.3f;
        [SerializeField, Range(0f, MaximumHeightFalloff)] private float heightFalloff = 0.25f;
        [SerializeField, Min(0f), Tooltip("Distance over which the fog thins where it meets floors and walls, so it never shows a hard intersection line.")]
        private float surfaceFade = DefaultSurfaceFade;
        [Header("Billows")]
        [SerializeField, Range(MinimumNoiseScale, MaximumNoiseScale), Tooltip("Size of the billows. Lower values make larger, softer clouds.")]
        private float noiseScale = 0.35f;
        [SerializeField, Range(0f, 1f), Tooltip("Contrast of the billows. Also erodes the edges into an organic outline.")]
        private float noiseStrength = 0.65f;
        [Header("Motion")]
        [SerializeField, Tooltip("Wind inside the volume, in world meters per second. The billows drift with it.")]
        private Vector3 scrollVelocity = new(0.25f, 0.05f, 0.15f);
        [SerializeField, Range(0f, MaximumReaction), Tooltip("Swirling motion added to the wind.")]
        private float turbulence = 0.5f;
        [SerializeField, Range(0f, MaximumReaction), Tooltip("How strongly Fog Obstacles inside the volume push, swirl and clear the fog.")]
        private float obstacleReaction = 1f;
        [SerializeField, Range(MinimumRecovery, MaximumRecovery), Tooltip("How fast disturbed fog settles back.")]
        private float recovery = 0.6f;
        [Header("Lighting")]
        [SerializeField, Range(0f, MaximumLightResponse)] private float lightResponse = 0.5f;

        public Color Color => color;
        public float Density => density;
        public Vector3 Center => center;
        public Vector3 Size => size;
        public float EdgeFalloff => edgeFalloff;
        public float HeightFalloff => heightFalloff;
        public float SurfaceFade => surfaceFade;
        public float NoiseScale => noiseScale;
        public float NoiseStrength => noiseStrength;
        public Vector3 Wind => scrollVelocity;
        public float Turbulence => turbulence;
        public float ObstacleReaction => obstacleReaction;
        public float Recovery => recovery;
        public float LightResponse => lightResponse;

        internal Vector3 WorldHalfExtents
        {
            get
            {
                Vector3 scale = transform.lossyScale;
                return new Vector3(Mathf.Abs(size.x * scale.x), Mathf.Abs(size.y * scale.y), Mathf.Abs(size.z * scale.z)) * Half;
            }
        }

        internal RetroLocalFogVolumeData Pack(float slot, bool fresh)
        {
            Transform cached = transform;
            Vector3 worldCenter = cached.TransformPoint(center);
            Vector3 halfExtents = WorldHalfExtents;
            Quaternion rotation = cached.rotation;
            Color linear = color.linear;
            return new RetroLocalFogVolumeData
            {
                PositionRadius = new Vector4(worldCenter.x, worldCenter.y, worldCenter.z, halfExtents.magnitude),
                HalfExtentsDensity = new Vector4(halfExtents.x, halfExtents.y, halfExtents.z, density),
                Rotation = new Vector4(rotation.x, rotation.y, rotation.z, rotation.w),
                ColorEdge = new Vector4(linear.r, linear.g, linear.b, edgeFalloff),
                NoiseParams = new Vector4(noiseScale, noiseStrength, heightFalloff, lightResponse),
                WindFade = new Vector4(scrollVelocity.x, scrollVelocity.y, scrollVelocity.z, surfaceFade),
                Motion = new Vector4(turbulence, obstacleReaction, recovery, slot),
                State = new Vector4(fresh ? 1f : 0f, 0f, 0f, 0f)
            };
        }

        bool IRetroCullable.TryGetCullSphere(out Vector4 sphere, out float weight)
        {
            Vector3 worldCenter = transform.TransformPoint(center);
            Vector3 halfExtents = WorldHalfExtents;
            sphere = new Vector4(worldCenter.x, worldCenter.y, worldCenter.z, halfExtents.magnitude);
            weight = density * Mathf.Max(color.maxColorComponent, MinimumColorWeight);
            return weight > 0f && halfExtents.sqrMagnitude > 0f;
        }

        private void OnEnable() => RetroAtmosphereRegistry<RetroLocalFogVolume>.Register(this);
        private void OnDisable() => RetroAtmosphereRegistry<RetroLocalFogVolume>.Unregister(this);

        private void OnValidate()
        {
            size.x = Mathf.Max(MinimumSize, size.x);
            size.y = Mathf.Max(MinimumSize, size.y);
            size.z = Mathf.Max(MinimumSize, size.z);
            density = Mathf.Clamp(density, 0f, MaximumDensity);
            edgeFalloff = Mathf.Clamp(edgeFalloff, MinimumEdgeFalloff, 1f);
            heightFalloff = Mathf.Clamp(heightFalloff, 0f, MaximumHeightFalloff);
            surfaceFade = Mathf.Max(0f, surfaceFade);
            noiseScale = Mathf.Clamp(noiseScale, MinimumNoiseScale, MaximumNoiseScale);
            noiseStrength = Mathf.Clamp01(noiseStrength);
            turbulence = Mathf.Clamp(turbulence, 0f, MaximumReaction);
            obstacleReaction = Mathf.Clamp(obstacleReaction, 0f, MaximumReaction);
            recovery = Mathf.Clamp(recovery, MinimumRecovery, MaximumRecovery);
            lightResponse = Mathf.Clamp(lightResponse, 0f, MaximumLightResponse);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = color;
            Gizmos.matrix = Matrix4x4.TRS(transform.TransformPoint(center), transform.rotation, transform.lossyScale);
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}
