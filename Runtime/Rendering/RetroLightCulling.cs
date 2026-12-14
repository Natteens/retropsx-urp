using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace RetroPSX.Rendering
{
    internal struct RetroCullCandidate
    {
        public Vector4 Sphere;
        public float Weight;
        public int Layer;
        public int Source;
    }

    [BurstCompile]
    internal struct RetroLightCullJob : IJob
    {
        private const float MinimumDistanceSquared = 1e-4f;

        [ReadOnly] public NativeArray<Vector4> Planes;
        [ReadOnly] public NativeArray<RetroCullCandidate> Candidates;
        public NativeArray<int> Selected;
        public NativeArray<float> Scores;
        public NativeArray<int> SelectedCount;
        public int CandidateCount;
        public int LayerMask;
        public int Maximum;
        public Vector3 Viewer;

        public void Execute()
        {
            int limit = Math.Min(Maximum, Selected.Length);
            int count = 0;
            for (int index = 0; index < CandidateCount; index++)
            {
                RetroCullCandidate candidate = Candidates[index];
                if (candidate.Weight <= 0f || (LayerMask & (1 << candidate.Layer)) == 0 || !Visible(candidate.Sphere))
                    continue;

                float score = Score(candidate);
                int position;
                if (count < limit)
                    position = count++;
                else if (limit > 0 && score > Scores[limit - 1])
                    position = limit - 1;
                else
                    continue;

                while (position > 0 && Scores[position - 1] < score)
                {
                    Scores[position] = Scores[position - 1];
                    Selected[position] = Selected[position - 1];
                    position--;
                }
                Scores[position] = score;
                Selected[position] = index;
            }
            SelectedCount[0] = count;
        }

        private bool Visible(Vector4 sphere)
        {
            for (int index = 0; index < Planes.Length; index++)
            {
                Vector4 plane = Planes[index];
                if (plane.x * sphere.x + plane.y * sphere.y + plane.z * sphere.z + plane.w < -sphere.w)
                    return false;
            }
            return true;
        }

        private float Score(RetroCullCandidate candidate)
        {
            float x = candidate.Sphere.x - Viewer.x;
            float y = candidate.Sphere.y - Viewer.y;
            float z = candidate.Sphere.z - Viewer.z;
            float radiusSquared = Math.Max(candidate.Sphere.w * candidate.Sphere.w, MinimumDistanceSquared);
            float distanceSquared = Math.Max(x * x + y * y + z * z, radiusSquared);
            return candidate.Weight * radiusSquared / distanceSquared;
        }
    }

    internal sealed class RetroLightCollector : IDisposable
    {
        internal const int PlaneCount = 6;
        private const int InitialCapacity = 16;

        private readonly Plane[] frustum = new Plane[PlaneCount];
        private NativeArray<Vector4> planes;
        private NativeArray<RetroCullCandidate> candidates;
        private NativeArray<int> selected;
        private NativeArray<float> scores;
        private NativeArray<int> selectedCount;

        internal RetroLightCollector()
        {
            planes = new NativeArray<Vector4>(PlaneCount, Allocator.Persistent);
            candidates = new NativeArray<RetroCullCandidate>(InitialCapacity, Allocator.Persistent);
            selected = new NativeArray<int>(RetroVolumetricProfile.LocalLightCapacity, Allocator.Persistent);
            scores = new NativeArray<float>(RetroVolumetricProfile.LocalLightCapacity, Allocator.Persistent);
            selectedCount = new NativeArray<int>(1, Allocator.Persistent);
        }

        internal int Collect<T>(Camera camera, List<T> items, int layerMask, int maximum, T[] output) where T : MonoBehaviour, IRetroCullable
        {
            if (camera == null || items == null || output == null || !planes.IsCreated)
                return 0;

            GeometryUtility.CalculateFrustumPlanes(camera, frustum);
            for (int index = 0; index < PlaneCount; index++)
            {
                Plane plane = frustum[index];
                planes[index] = new Vector4(plane.normal.x, plane.normal.y, plane.normal.z, plane.distance);
            }

            if (candidates.Length < items.Count)
            {
                candidates.Dispose();
                candidates = new NativeArray<RetroCullCandidate>(Mathf.NextPowerOfTwo(items.Count), Allocator.Persistent);
            }

            int candidateCount = 0;
            for (int index = 0; index < items.Count; index++)
            {
                T item = items[index];
                if (item == null || !item.isActiveAndEnabled || !item.TryGetCullSphere(out Vector4 sphere, out float weight))
                    continue;
                candidates[candidateCount++] = new RetroCullCandidate
                {
                    Sphere = sphere,
                    Weight = weight,
                    Layer = item.gameObject.layer,
                    Source = index
                };
            }

            new RetroLightCullJob
            {
                Planes = planes,
                Candidates = candidates,
                Selected = selected,
                Scores = scores,
                SelectedCount = selectedCount,
                CandidateCount = candidateCount,
                LayerMask = layerMask,
                Maximum = Mathf.Min(maximum, output.Length),
                Viewer = camera.transform.position
            }.Run();

            int count = selectedCount[0];
            for (int index = 0; index < count; index++)
                output[index] = items[candidates[selected[index]].Source];
            for (int index = count; index < output.Length; index++)
                output[index] = null;
            return count;
        }

        public void Dispose()
        {
            if (planes.IsCreated) planes.Dispose();
            if (candidates.IsCreated) candidates.Dispose();
            if (selected.IsCreated) selected.Dispose();
            if (scores.IsCreated) scores.Dispose();
            if (selectedCount.IsCreated) selectedCount.Dispose();
        }
    }
}
