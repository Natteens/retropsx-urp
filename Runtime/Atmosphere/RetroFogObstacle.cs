using System.Runtime.InteropServices;
using UnityEngine;

namespace RetroPSX
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct RetroFogObstacleData
    {
        internal const int Stride = 5 * 4 * sizeof(float);

        public Vector4 PositionShape;
        public Vector4 HalfExtentsBlockFog;
        public Vector4 Rotation;
        public Vector4 VelocityReaction;
        public Vector4 Options;
    }

    [ExecuteAlways, DisallowMultipleComponent]
    [Icon(RetroPSXIcons.FogObstacle)]
    public sealed class RetroFogObstacle : MonoBehaviour
    {
        private const float MaximumReaction = 4f;
        private const float MaximumSpeed = 20f;
        private const float Half = 0.5f;
        internal const float VelocitySmoothing = 0.12f;

        [SerializeField] private RetroFogObstacleShape shape = RetroFogObstacleShape.Sphere;
        [SerializeField, Tooltip("Local offset of the obstacle.")]
        private Vector3 center;
        [SerializeField, Tooltip("Box size, or the sphere diameter in X.")]
        private Vector3 size = Vector3.one;
        [SerializeField, Tooltip("Keeps fog out of the obstacle.")]
        private bool blockFog = true;
        [SerializeField, Tooltip("Removes volumetric light and god rays inside the obstacle, so they never leak onto characters or through closed spaces.")]
        private bool blockLight;
        [SerializeField, Range(0f, MaximumReaction), Tooltip("How strongly this obstacle's movement drags and clears the fog.")]
        private float motionReaction = 1f;
        [SerializeField, Range(0f, MaximumReaction), Tooltip("Swirl left in the fog around the moving obstacle.")]
        private float swirl = 1f;

        private Vector3 lastPosition;
        private Vector3 velocity;
        private bool tracked;

        public RetroFogObstacleShape Shape => shape;
        public bool BlocksFog => blockFog;
        public bool BlocksLight => blockLight;

        internal RetroFogObstacleData Capture(float deltaTime)
        {
            Transform cached = transform;
            Vector3 position = cached.TransformPoint(center);
            if (tracked && deltaTime > 0f)
            {
                Vector3 measured = Vector3.ClampMagnitude((position - lastPosition) / deltaTime, MaximumSpeed);
                velocity = Vector3.Lerp(velocity, measured, 1f - Mathf.Exp(-deltaTime / VelocitySmoothing));
            }
            lastPosition = position;
            tracked = true;

            Vector3 scale = cached.lossyScale;
            Vector3 extents = new Vector3(Mathf.Abs(size.x * scale.x), Mathf.Abs(size.y * scale.y), Mathf.Abs(size.z * scale.z)) * Half;
            if (shape == RetroFogObstacleShape.Sphere)
                extents = Vector3.one * (Mathf.Abs(size.x) * Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z))) * Half);
            Quaternion rotation = cached.rotation;
            return new RetroFogObstacleData
            {
                PositionShape = new Vector4(position.x, position.y, position.z, shape == RetroFogObstacleShape.Box ? 1f : 0f),
                HalfExtentsBlockFog = new Vector4(extents.x, extents.y, extents.z, blockFog ? 1f : 0f),
                Rotation = new Vector4(rotation.x, rotation.y, rotation.z, rotation.w),
                VelocityReaction = new Vector4(velocity.x, velocity.y, velocity.z, motionReaction),
                Options = new Vector4(blockLight ? 1f : 0f, swirl, 0f, 0f)
            };
        }

        private void OnEnable()
        {
            tracked = false;
            velocity = Vector3.zero;
            RetroAtmosphereRegistry<RetroFogObstacle>.Register(this);
        }

        private void OnDisable() => RetroAtmosphereRegistry<RetroFogObstacle>.Unregister(this);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = blockLight ? Color.yellow : Color.cyan;
            Gizmos.matrix = Matrix4x4.TRS(transform.TransformPoint(center), transform.rotation, transform.lossyScale);
            if (shape == RetroFogObstacleShape.Box)
                Gizmos.DrawWireCube(Vector3.zero, size);
            else
                Gizmos.DrawWireSphere(Vector3.zero, size.x * Half);
        }
    }
}
