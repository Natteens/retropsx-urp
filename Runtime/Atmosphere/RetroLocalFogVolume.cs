using System.Runtime.InteropServices;
using UnityEngine;

namespace RetroPSX
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct RetroLocalFogVolumeData
    {
        internal const int Stride = 6 * 4 * sizeof(float);

        public Vector4 PositionRadius;
        public Vector4 HalfExtentsDensity;
        public Vector4 Rotation;
        public Vector4 ColorEdge;
        public Vector4 NoiseParams;
        public Vector4 ScrollTime;
    }

    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class RetroLocalFogVolume : MonoBehaviour, IRetroCullable
    {
        private const float MinimumSize = 0.1f;
        private const float MaximumDensity = 4f;
        private const float MinimumEdgeFalloff = 0.01f;
        private const float MaximumHeightFalloff = 4f;
        private const float MinimumNoiseScale = 0.01f;
        private const float MaximumNoiseScale = 4f;
        private const float MaximumLightResponse = 2f;
        private const float Half = 0.5f;
        private const float MinimumColorWeight = 0.01f;
        private const float DefaultSurfaceFade = 0.75f;

        [SerializeField] private Color color = new(0.62f, 0.65f, 0.68f, 1f);
        [SerializeField, Range(0f, MaximumDensity)] private float density = 0.35f;
        [SerializeField] private Vector3 center;
        [SerializeField] private Vector3 size = new(6f, 3f, 6f);
        [SerializeField, Range(MinimumEdgeFalloff, 1f)] private float edgeFalloff = 0.3f;
        [SerializeField, Range(0f, MaximumHeightFalloff)] private float heightFalloff = 0.25f;
        [SerializeField, Min(0f), Tooltip("Distance over which the fog thins where it meets floors and walls, so it never shows a hard intersection line.")]
        private float surfaceFade = DefaultSurfaceFade;
        [Header("Noise")]
        [SerializeField, Range(MinimumNoiseScale, MaximumNoiseScale), Tooltip("Size of the billows. Lower values make larger, softer clouds.")]
        private float noiseScale = 0.35f;
        [SerializeField, Range(0f, 1f), Tooltip("Contrast of the billows. Also erodes the box edges into an organic outline.")]
        private float noiseStrength = 0.65f;
        [SerializeField, Tooltip("World drift of the billows in meters per second.")]
        private Vector3 scrollVelocity = new(0.25f, 0.05f, 0.15f);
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
        public Vector3 ScrollVelocity => scrollVelocity;
        public float LightResponse => lightResponse;

        internal RetroLocalFogVolumeData Pack(float time)
        {
            Transform cached = transform;
            Vector3 worldCenter = cached.TransformPoint(center);
            Vector3 scale = cached.lossyScale;
            Vector3 halfExtents = new Vector3(
                Mathf.Abs(size.x * scale.x),
                Mathf.Abs(size.y * scale.y),
                Mathf.Abs(size.z * scale.z)) * Half;
            float radius = halfExtents.magnitude;
            Quaternion rotation = cached.rotation;
            Color linear = color.linear;
            Vector3 scroll = scrollVelocity * time;
            return new RetroLocalFogVolumeData
            {
                PositionRadius = new Vector4(worldCenter.x, worldCenter.y, worldCenter.z, radius),
                HalfExtentsDensity = new Vector4(halfExtents.x, halfExtents.y, halfExtents.z, density),
                Rotation = new Vector4(rotation.x, rotation.y, rotation.z, rotation.w),
                ColorEdge = new Vector4(linear.r, linear.g, linear.b, edgeFalloff),
                NoiseParams = new Vector4(noiseScale, noiseStrength, heightFalloff, lightResponse),
                ScrollTime = new Vector4(scroll.x, scroll.y, scroll.z, surfaceFade)
            };
        }

        bool IRetroCullable.TryGetCullSphere(out Vector4 sphere, out float weight)
        {
            Transform cached = transform;
            Vector3 worldCenter = cached.TransformPoint(center);
            Vector3 scale = cached.lossyScale;
            Vector3 halfExtents = new Vector3(
                Mathf.Abs(size.x * scale.x),
                Mathf.Abs(size.y * scale.y),
                Mathf.Abs(size.z * scale.z)) * Half;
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
