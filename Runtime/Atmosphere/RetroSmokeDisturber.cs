using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Serialization;

namespace RetroPSX
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct RetroSmokeDisturberData
    {
        internal const int Stride = 5 * 4 * sizeof(float);

        public Vector4 PositionShape;
        public Vector4 HalfExtentsSolid;
        public Vector4 Rotation;
        public Vector4 VelocityPush;
        public Vector4 Options;
    }

    [ExecuteAlways, DisallowMultipleComponent]
    [Icon(RetroPSXIcons.SmokeDisturber)]
    public sealed class RetroSmokeDisturber : MonoBehaviour
    {
        private const float MaximumReaction = 4f;
        private const float MaximumSpeed = 20f;
        private const float Half = 0.5f;
        private const float MaximumBurstRadius = 10f;
        private const float SpentBurst = 0.05f;
        internal const float VelocitySmoothing = 0.12f;
        internal const float BurstFade = 0.15f;

        [SerializeField] private RetroSmokeShape shape = RetroSmokeShape.Capsule;
        [SerializeField, Tooltip("Local offset of the disturber.")]
        private Vector3 center = new(0f, 0.9f, 0f);
        [SerializeField, Tooltip("Box size. Sphere uses X as the diameter. Capsule uses X as the diameter and Y as the height.")]
        private Vector3 size = new(0.7f, 1.8f, 0.7f);
        [FormerlySerializedAs("blockFog")]
        [SerializeField, Tooltip("The smoke flows around the body instead of through it. The smoke inside is never erased, so it never leaves a hole.")]
        private bool solid = true;
        [FormerlySerializedAs("motionReaction")]
        [SerializeField, Range(0f, MaximumReaction), Tooltip("How strongly this body's movement drags the smoke along.")]
        private float push = 1f;
        [SerializeField, Range(0f, MaximumReaction), Tooltip("Swirl left around the moving body.")]
        private float swirl = 1f;
        [SerializeField, Range(0f, 1f), Tooltip("How much smoke a fast moving body thins out as it passes. The ambient refill closes the trail again.")]
        private float cut = 0.35f;

        private Vector3 lastPosition;
        private Vector3 velocity;
        private bool tracked;
        private float burstSpeed;
        private float burstRadius;

        public RetroSmokeShape Shape
        {
            get => shape;
            set => shape = value;
        }
        public Vector3 Center
        {
            get => center;
            set => center = value;
        }
        public Vector3 Size
        {
            get => size;
            set => size = value;
        }
        public bool Solid
        {
            get => solid;
            set => solid = value;
        }
        public float Push
        {
            get => push;
            set => push = Mathf.Clamp(value, 0f, MaximumReaction);
        }
        public float Swirl
        {
            get => swirl;
            set => swirl = Mathf.Clamp(value, 0f, MaximumReaction);
        }
        public float Cut
        {
            get => cut;
            set => cut = Mathf.Clamp01(value);
        }

        public void Burst(float speed, float radius)
        {
            speed = Mathf.Clamp(speed, 0f, MaximumSpeed);
            if (!isActiveAndEnabled || radius <= 0f || speed <= burstSpeed)
                return;
            burstSpeed = speed;
            burstRadius = Mathf.Min(radius, MaximumBurstRadius);
        }

        internal float BurstSpeed => burstSpeed;
        internal Vector3 Velocity => velocity;
        internal Vector3 WorldPosition => transform.TransformPoint(center);
        internal Vector3 WorldHalfExtents => HalfExtents(transform.lossyScale);
        internal float Reach
        {
            get
            {
                Vector3 extents = WorldHalfExtents;
                float body = Mathf.Max(extents.x, Mathf.Max(extents.y, extents.z));
                return burstSpeed > 0f ? Mathf.Max(body, extents.y + burstRadius) : body;
            }
        }

        internal void Track(float deltaTime)
        {
            Vector3 position = WorldPosition;
            if (tracked && deltaTime > 0f)
            {
                Vector3 measured = Vector3.ClampMagnitude((position - lastPosition) / deltaTime, MaximumSpeed);
                velocity = Vector3.Lerp(velocity, measured, 1f - Mathf.Exp(-deltaTime / VelocitySmoothing));
            }
            lastPosition = position;
            tracked = true;
            if (burstSpeed <= 0f || deltaTime <= 0f)
                return;
            burstSpeed *= Mathf.Exp(-deltaTime / BurstFade);
            if (burstSpeed < SpentBurst)
                burstSpeed = 0f;
        }

        internal RetroSmokeDisturberData Pack()
        {
            Transform cached = transform;
            Vector3 position = cached.TransformPoint(center);
            Vector3 extents = HalfExtents(cached.lossyScale);
            Quaternion rotation = cached.rotation;
            return new RetroSmokeDisturberData
            {
                PositionShape = new Vector4(position.x, position.y, position.z, (float)shape),
                HalfExtentsSolid = new Vector4(extents.x, extents.y, extents.z, solid ? 1f : 0f),
                Rotation = new Vector4(rotation.x, rotation.y, rotation.z, rotation.w),
                VelocityPush = new Vector4(velocity.x, velocity.y, velocity.z, push),
                Options = new Vector4(swirl, cut, burstSpeed, burstRadius)
            };
        }

        private Vector3 HalfExtents(Vector3 scale)
        {
            switch (shape)
            {
                case RetroSmokeShape.Box:
                    return new Vector3(Mathf.Abs(size.x * scale.x), Mathf.Abs(size.y * scale.y), Mathf.Abs(size.z * scale.z)) * Half;
                case RetroSmokeShape.Capsule:
                    float horizontal = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                    float radius = Mathf.Abs(size.x) * horizontal * Half;
                    float height = Mathf.Max(Mathf.Abs(size.y * scale.y) * Half, radius);
                    return new Vector3(radius, height, radius);
                default:
                    float uniform = Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                    return Vector3.one * (Mathf.Abs(size.x) * uniform * Half);
            }
        }

        private void OnEnable()
        {
            tracked = false;
            velocity = Vector3.zero;
            burstSpeed = 0f;
            RetroAtmosphereRegistry<RetroSmokeDisturber>.Register(this);
        }

        private void OnDisable() => RetroAtmosphereRegistry<RetroSmokeDisturber>.Unregister(this);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = solid ? Color.cyan : Color.gray;
            Gizmos.matrix = Matrix4x4.TRS(transform.TransformPoint(center), transform.rotation, Vector3.one);
            Vector3 extents = HalfExtents(transform.lossyScale);
            switch (shape)
            {
                case RetroSmokeShape.Box:
                    Gizmos.DrawWireCube(Vector3.zero, extents * 2f);
                    break;
                case RetroSmokeShape.Capsule:
                    float segment = Mathf.Max(extents.y - extents.x, 0f);
                    Gizmos.DrawWireSphere(Vector3.up * segment, extents.x);
                    Gizmos.DrawWireSphere(Vector3.down * segment, extents.x);
                    Gizmos.DrawWireCube(Vector3.zero, new Vector3(extents.x * 2f, segment * 2f, extents.x * 2f));
                    break;
                default:
                    Gizmos.DrawWireSphere(Vector3.zero, extents.x);
                    break;
            }
        }
    }
}
