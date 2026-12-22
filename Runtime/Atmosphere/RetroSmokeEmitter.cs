using System.Runtime.InteropServices;
using UnityEngine;

namespace RetroPSX
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct RetroSmokeEmitterData
    {
        internal const int Stride = 3 * 4 * sizeof(float);

        public Vector4 PositionRadius;
        public Vector4 VelocityRate;
        public Vector4 Heat;
    }

    [ExecuteAlways, DisallowMultipleComponent]
    [Icon(RetroPSXIcons.SmokeEmitter)]
    public sealed class RetroSmokeEmitter : MonoBehaviour
    {
        private const float MinimumRadius = 0.05f;
        private const float MaximumRate = 16f;
        private const float MaximumHeat = 8f;
        private const float MaximumSpeed = 12f;
        private const float MaximumBurst = 8f;

        [SerializeField, Tooltip("Keeps feeding smoke while enabled. Bursts still work when this is off.")]
        private bool emitting = true;
        [SerializeField, Min(MinimumRadius), Tooltip("Radius of the source, in meters.")]
        private float radius = 0.5f;
        [SerializeField, Range(0f, MaximumRate), Tooltip("Smoke added per second.")]
        private float rate = 6f;
        [SerializeField, Range(0f, MaximumHeat), Tooltip("Heat added per second. Hot smoke rises in a Plume.")]
        private float heat = 3f;
        [SerializeField, Tooltip("Launch velocity in local space, in meters per second.")]
        private Vector3 velocity = new(0f, 2f, 0f);

        private float pendingBurst;

        public bool Emitting
        {
            get => emitting;
            set => emitting = value;
        }
        public float Radius
        {
            get => radius;
            set => radius = Mathf.Max(MinimumRadius, value);
        }
        public float Rate
        {
            get => rate;
            set => rate = Mathf.Clamp(value, 0f, MaximumRate);
        }
        public float Heat
        {
            get => heat;
            set => heat = Mathf.Clamp(value, 0f, MaximumHeat);
        }
        public Vector3 Velocity
        {
            get => velocity;
            set => velocity = Vector3.ClampMagnitude(value, MaximumSpeed);
        }

        internal float PendingBurst => pendingBurst;
        internal bool Active => isActiveAndEnabled && ((emitting && rate > 0f) || pendingBurst > 0f);
        internal Vector3 WorldPosition => transform.position;
        internal float WorldRadius
        {
            get
            {
                Vector3 scale = transform.lossyScale;
                return radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            }
        }

        public void Burst(float amount) => pendingBurst = Mathf.Min(pendingBurst + Mathf.Max(0f, amount), MaximumBurst);

        internal RetroSmokeEmitterData Consume()
        {
            Vector3 position = transform.position;
            Vector3 launch = transform.TransformDirection(velocity);
            float burst = pendingBurst;
            pendingBurst = 0f;
            return new RetroSmokeEmitterData
            {
                PositionRadius = new Vector4(position.x, position.y, position.z, WorldRadius),
                VelocityRate = new Vector4(launch.x, launch.y, launch.z, emitting ? rate : 0f),
                Heat = new Vector4(heat, burst, 0f, 0f)
            };
        }

        private void OnEnable() => RetroAtmosphereRegistry<RetroSmokeEmitter>.Register(this);

        private void OnDisable()
        {
            pendingBurst = 0f;
            RetroAtmosphereRegistry<RetroSmokeEmitter>.Unregister(this);
        }

        private void OnValidate()
        {
            radius = Mathf.Max(MinimumRadius, radius);
            rate = Mathf.Clamp(rate, 0f, MaximumRate);
            heat = Mathf.Clamp(heat, 0f, MaximumHeat);
            velocity = Vector3.ClampMagnitude(velocity, MaximumSpeed);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.55f, 0.2f, 1f);
            Vector3 position = transform.position;
            Gizmos.DrawWireSphere(position, WorldRadius);
            Gizmos.DrawLine(position, position + transform.TransformDirection(velocity) * 0.5f);
        }
    }
}
