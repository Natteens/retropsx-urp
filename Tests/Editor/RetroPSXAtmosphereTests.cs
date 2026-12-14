using System;
using System.Collections.Generic;
using NUnit.Framework;
using RetroPSX.Rendering;
using Unity.Collections;
using Unity.Jobs;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace RetroPSX.Tests
{
    public sealed class RetroPSXAtmosphereTests
    {
        private const int CharacterLayer = 8;
        private const int WarmupCalls = 4;
        private const int MeasuredCalls = 64;
        private const float FogExtinction = 0.04f;
        private const int CapVertices = 2;
        private const float CoverageTolerance = 1e-3f;
        private const float HalfAngle = 0.5f;
        private const float GradientRow = 0.25f;
        private const float LocalSlot = 3f;
        private const float AnchorStep = 0.137f;
        private const float HeadBob = 0.08f;
        private const float ResponseScale = 0.5f;

        private readonly List<Object> created = new();

        private static ComputeShader LoadFogCompute() =>
            Resources.Load<RetroPSXShaderResources>(RetroPSXShaderResources.ResourcePath).Fog3D;

        [TearDown]
        public void TearDown()
        {
            for (int index = created.Count - 1; index >= 0; index--)
                if (created[index] != null)
                    Object.DestroyImmediate(created[index]);
            created.Clear();
        }

        [Test]
        public void CullJobRejectsLayersOutsideTheMask()
        {
            using var job = new JobFixture(2);
            job.Candidates[0] = Candidate(new Vector3(0f, 0f, 5f), 1f, 0, 0);
            job.Candidates[1] = Candidate(new Vector3(0f, 0f, 5f), 1f, CharacterLayer, 1);
            int count = job.Run(2, ~(1 << CharacterLayer), 8);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(job.Candidates[job.Selected[0]].Source, Is.EqualTo(0));
        }

        [Test]
        public void CullJobRejectsSpheresOutsideTheFrustum()
        {
            using var job = new JobFixture(2);
            job.Planes[0] = new Vector4(1f, 0f, 0f, 0f);
            job.Candidates[0] = Candidate(new Vector3(-10f, 0f, 0f), 1f, 0, 0);
            job.Candidates[1] = Candidate(new Vector3(5f, 0f, 0f), 1f, 0, 1);
            int count = job.Run(2, ~0, 8);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(job.Candidates[job.Selected[0]].Source, Is.EqualTo(1));
        }

        [Test]
        public void CullJobKeepsTheMostRelevantLightsInOrder()
        {
            const int total = 10;
            const int kept = 4;
            using var job = new JobFixture(total);
            for (int index = 0; index < total; index++)
                job.Candidates[index] = Candidate(new Vector3(0f, 0f, 2f + index), index + 1f, 0, index);
            int count = job.Run(total, ~0, kept);
            Assert.That(count, Is.EqualTo(kept));
            for (int index = 1; index < count; index++)
                Assert.That(job.Scores[index - 1], Is.GreaterThanOrEqualTo(job.Scores[index]));
            var sources = new HashSet<int>();
            for (int index = 0; index < count; index++)
                sources.Add(job.Candidates[job.Selected[index]].Source);
            Assert.That(sources.Count, Is.EqualTo(kept));
        }

        [Test]
        public void CollectorSupportsMoreThanFourLightsAndRejectsDisabledOnes()
        {
            const int total = 12;
            Camera camera = CreateCamera();
            var lights = new List<RetroVolumetricLight>();
            for (int index = 0; index < total; index++)
                lights.Add(CreateLight(new Vector3(index - total * 0.5f, 0f, 6f), 0));
            var output = new RetroVolumetricLight[RetroVolumetricProfile.LocalLightCapacity];
            using var collector = new RetroLightCollector();
            Assert.That(collector.Collect(camera, lights, ~0, RetroVolumetricProfile.LocalLightCapacity, output), Is.EqualTo(total));
            lights[0].Light.enabled = false;
            lights[1].enabled = false;
            Assert.That(collector.Collect(camera, lights, ~0, RetroVolumetricProfile.LocalLightCapacity, output), Is.EqualTo(total - 2));
            Assert.That(Array.IndexOf(output, lights[0]), Is.EqualTo(-1));
            Assert.That(Array.IndexOf(output, lights[1]), Is.EqualTo(-1));
        }

        [Test]
        public void CollectorNeverSelectsLightsOnExcludedLayers()
        {
            Camera camera = CreateCamera();
            var lights = new List<RetroVolumetricLight>
            {
                CreateLight(new Vector3(0f, 0f, 5f), 0),
                CreateLight(new Vector3(1f, 0f, 5f), CharacterLayer)
            };
            var output = new RetroVolumetricLight[RetroVolumetricProfile.LocalLightCapacity];
            using var collector = new RetroLightCollector();
            Assert.That(collector.Collect(camera, lights, ~(1 << CharacterLayer), RetroVolumetricProfile.LocalLightCapacity, output), Is.EqualTo(1));
            Assert.That(output[0], Is.SameAs(lights[0]));
        }

        [Test]
        public void CollectorAllocatesNoGarbagePerFrame()
        {
            Camera camera = CreateCamera();
            var lights = new List<RetroVolumetricLight>();
            for (int index = 0; index < RetroVolumetricProfile.LocalLightCapacity; index++)
                lights.Add(CreateLight(new Vector3(index * 0.25f, 0f, 8f), 0));
            var output = new RetroVolumetricLight[RetroVolumetricProfile.LocalLightCapacity];
            using var collector = new RetroLightCollector();
            for (int call = 0; call < WarmupCalls; call++)
                collector.Collect(camera, lights, ~0, RetroVolumetricProfile.LocalLightCapacity, output);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int call = 0; call < MeasuredCalls; call++)
                collector.Collect(camera, lights, ~0, RetroVolumetricProfile.LocalLightCapacity, output);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }

        [Test]
        public void FogSimulationAllocatesNoGarbagePerFrame()
        {
            RetroFogProfile fog = Track(ScriptableObject.CreateInstance<RetroFogProfile>());
            var obstacles = new List<RetroFogObstacle> { CreateObstacle(Vector3.zero, Vector3.one * 2f) };
            using var simulation = new RetroFogSimulation(null);
            for (int call = 0; call < WarmupCalls; call++)
                simulation.Prepare(Vector3.zero, fog, call, call, obstacles);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int call = 0; call < MeasuredCalls; call++)
                simulation.Prepare(new Vector3(call * 0.1f, 0f, 0f), fog, WarmupCalls + call, WarmupCalls + call, obstacles);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }

        [Test]
        public void FogSimulationOwnsPingPongVolumesAndObstacleBuffer()
        {
            if (!SystemInfo.supports3DRenderTextures)
                Assert.Ignore("Requires 3D render textures.");
            RetroFogProfile fog = Track(ScriptableObject.CreateInstance<RetroFogProfile>());
            var simulation = new RetroFogSimulation(null);
            simulation.Prepare(Vector3.zero, fog, 0f, 0, null);
            RenderTexture current = simulation.CurrentTexture;
            RenderTexture previous = simulation.PreviousTexture;
            Assert.That(current, Is.Not.SameAs(previous));
            foreach (RenderTexture texture in new[] { current, previous })
            {
                Assert.That(texture.dimension, Is.EqualTo(TextureDimension.Tex3D));
                Assert.That(texture.width, Is.EqualTo(RetroFogSimulation.Width));
                Assert.That(texture.height, Is.EqualTo(RetroFogSimulation.Height));
                Assert.That(texture.volumeDepth, Is.EqualTo(RetroFogSimulation.Depth));
                Assert.That(texture.graphicsFormat, Is.EqualTo(GraphicsFormat.R16G16_SFloat));
                Assert.That(texture.enableRandomWrite, Is.True);
            }
            Assert.That(simulation.Obstacles.stride, Is.EqualTo(RetroFogObstacleData.Stride));
            Assert.That(simulation.Obstacles.count, Is.EqualTo(RetroFogSimulation.MaximumObstacles));
            Assert.That(RetroFogObstacleData.Stride, Is.EqualTo(System.Runtime.InteropServices.Marshal.SizeOf<RetroFogObstacleData>()));
            simulation.Prepare(Vector3.zero, fog, 1f, 1, null);
            Assert.That(simulation.CurrentTexture, Is.SameAs(previous), "The simulation must ping-pong between its two volumes.");
            simulation.Dispose();
            Assert.That(simulation.CurrentTexture, Is.Null);
            Assert.That(simulation.Obstacles, Is.Null);
        }

        [Test]
        public void FogGridSnapsToWorldCellsWhileTheBlendAnchorFollowsTheCameraContinuously()
        {
            RetroFogProfile fog = Track(ScriptableObject.CreateInstance<RetroFogProfile>());
            using var simulation = new RetroFogSimulation(null);
            float cell = fog.CellSize;
            Vector3 extent = new Vector3(RetroFogSimulation.Width, RetroFogSimulation.Height, RetroFogSimulation.Depth) * cell;
            Vector3 blendHalf = extent * HalfAngle - Vector3.one * cell;
            for (int call = 0; call < MeasuredCalls; call++)
            {
                Vector3 anchor = new Vector3(call * AnchorStep, Mathf.Sin(call) * HeadBob, -call * AnchorStep);
                simulation.Prepare(anchor, fog, call, call, null);
                Vector4 origin = simulation.GridOrigin;
                Vector3 corner = new Vector3(origin.x, origin.y, origin.z);
                for (int axis = 0; axis < 3; axis++)
                {
                    Assert.That(Mathf.Abs(corner[axis] / cell - Mathf.Round(corner[axis] / cell)), Is.LessThan(1e-4f), "Cells must stay locked to the world grid.");
                    Assert.That(anchor[axis] - blendHalf[axis], Is.GreaterThanOrEqualTo(corner[axis] - 1e-4f), "The blended region must never leave the grid.");
                    Assert.That(anchor[axis] + blendHalf[axis], Is.LessThanOrEqualTo(corner[axis] + extent[axis] + 1e-4f), "The blended region must never leave the grid.");
                }
                Vector4 gridAnchor = simulation.GridAnchor;
                Assert.That(new Vector3(gridAnchor.x, gridAnchor.y, gridAnchor.z), Is.EqualTo(anchor), "The edge blend follows the camera, not the snapped cell.");
            }
        }

        [Test]
        public void MeshConeCarriesNormalsForGizmos()
        {
            var lightObject = Track(new GameObject("RetroPSX Cone Normals Test"));
            lightObject.AddComponent<Light>().type = LightType.Spot;
            RetroVolumetricLight volume = lightObject.AddComponent<RetroVolumetricLight>();
            Mesh cone = volume.ConeMesh;
            Assert.That(cone.HasVertexAttribute(VertexAttribute.Normal), Is.True, "Gizmos.DrawWireMesh requires normals.");
            Assert.That(cone.normals.Length, Is.EqualTo(cone.vertexCount));
        }

        [Test]
        public void MeshConeColorFollowsIntensityAndDensity()
        {
            var lightObject = Track(new GameObject("RetroPSX Cone Response Test"));
            lightObject.AddComponent<Light>().type = LightType.Spot;
            RetroVolumetricLight volume = lightObject.AddComponent<RetroVolumetricLight>();
            var serialized = new SerializedObject(volume);
            serialized.FindProperty("mode").enumValueIndex = (int)RetroVolumetricLightMode.MeshCone;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var properties = new MaterialPropertyBlock();
            volume.ApplyMeshCone(properties, FogExtinction, GradientRow);
            Vector4 baseColor = properties.GetVector(RetroPSXShaderIDs.MeshLightColor);

            serialized.FindProperty("intensity").floatValue = volume.Intensity * ResponseScale;
            serialized.FindProperty("density").floatValue = volume.Density * ResponseScale;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            volume.ApplyMeshCone(properties, FogExtinction, GradientRow);
            Vector4 scaled = properties.GetVector(RetroPSXShaderIDs.MeshLightColor);
            float expected = QualitySettings.activeColorSpace == ColorSpace.Linear
                ? Mathf.GammaToLinearSpace(Mathf.LinearToGammaSpace(baseColor.x) * ResponseScale)
                : baseColor.x * ResponseScale;
            Assert.That(scaled.x, Is.EqualTo(expected).Within(1e-3f), "Intensity drives the Mesh Cone too.");
            Assert.That(scaled.w, Is.EqualTo(baseColor.w * ResponseScale).Within(1e-4f), "Density scales the Mesh Cone linearly.");
        }

        [Test]
        public void VolumetricLightBufferMatchesTheShaderLayout()
        {
            Assert.That(RetroVolumetricLightData.Stride, Is.EqualTo(System.Runtime.InteropServices.Marshal.SizeOf<RetroVolumetricLightData>()));
            Assert.That(RetroLocalFogVolumeData.Stride, Is.EqualTo(System.Runtime.InteropServices.Marshal.SizeOf<RetroLocalFogVolumeData>()));
        }

        [Test]
        public void LocalFogVolumeCollectorRejectsExcludedLayersAndAllocatesNoGarbage()
        {
            Camera camera = CreateCamera();
            var volumes = new List<RetroLocalFogVolume>
            {
                CreateLocalFogVolume(new Vector3(0f, 0f, 8f), 0),
                CreateLocalFogVolume(new Vector3(2f, 0f, 8f), CharacterLayer)
            };
            var output = new RetroLocalFogVolume[RetroPSXAtmospherePass.LocalFogVolumeCapacity];
            using var collector = new RetroLightCollector();
            int count = collector.Collect(camera, volumes, ~(1 << CharacterLayer), output.Length, output);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(output[0], Is.SameAs(volumes[0]));

            for (int call = 0; call < WarmupCalls; call++)
                collector.Collect(camera, volumes, ~0, output.Length, output);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int call = 0; call < MeasuredCalls; call++)
                collector.Collect(camera, volumes, ~0, output.Length, output);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }

        [Test]
        public void UnifiedVolumetricLightSupportsRaymarchMeshConeAndHybrid()
        {
            var lightObject = Track(new GameObject("RetroPSX Unified Spot Test"));
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 6f;
            light.spotAngle = 45f;
            RetroVolumetricLight volume = lightObject.AddComponent<RetroVolumetricLight>();
            var serialized = new SerializedObject(volume);
            serialized.FindProperty("mode").enumValueIndex = (int)RetroVolumetricLightMode.Hybrid;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(volume.UsesRaymarch, Is.True);
            Assert.That(volume.UsesMeshCone, Is.True);
            Mesh cone = volume.ConeMesh;
            Assert.That(cone, Is.Not.Null);
            Assert.That(cone.vertexCount, Is.GreaterThan(0));

            float tangent = Mathf.Tan(light.spotAngle * HalfAngle * Mathf.Deg2Rad);
            float coreWidth = serialized.FindProperty("hybridCoreWidth").floatValue;
            var properties = new MaterialPropertyBlock();
            volume.ApplyMeshCone(properties, FogExtinction, GradientRow);
            Assert.That(properties.GetVector(RetroPSXShaderIDs.MeshLightFade).x, Is.GreaterThan(0f));
            Assert.That(properties.GetVector(RetroPSXShaderIDs.MeshLightPosition).w, Is.EqualTo(light.range).Within(1e-4f));
            Vector4 shape = properties.GetVector(RetroPSXShaderIDs.MeshLightCone);
            Assert.That(shape.x, Is.EqualTo(tangent * coreWidth).Within(1e-4f), "Hybrid draws a narrow mesh core inside the raymarched haze.");
            Assert.That(shape.w, Is.EqualTo(FogExtinction).Within(1e-6f));
            Assert.That(properties.GetVector(RetroPSXShaderIDs.MeshLightGradient).x, Is.EqualTo(GradientRow));
            Assert.That(properties.GetVector(RetroPSXShaderIDs.MeshLightStyle).w, Is.EqualTo(serialized.FindProperty("coneSides").intValue));

            serialized.FindProperty("mode").enumValueIndex = (int)RetroVolumetricLightMode.MeshCone;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(volume.UsesRaymarch, Is.False);
            Assert.That(volume.UsesMeshCone, Is.True);
            volume.ApplyMeshCone(properties, FogExtinction, GradientRow);
            Assert.That(properties.GetVector(RetroPSXShaderIDs.MeshLightCone).x, Is.EqualTo(tangent).Within(1e-4f));
        }

        [Test]
        public void BeamGradientBakesInLinearSpaceAndRebakesOnChange()
        {
            var lightObject = Track(new GameObject("RetroPSX Gradient Test"));
            lightObject.AddComponent<Light>().type = LightType.Spot;
            RetroVolumetricLight volume = lightObject.AddComponent<RetroVolumetricLight>();
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.red, 0f), new GradientColorKey(Color.blue, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            volume.ColorGradient = gradient;

            Color[] baked = volume.BakedGradient;
            int version = volume.GradientVersion;
            Assert.That(baked.Length, Is.EqualTo(RetroBeamGradientAtlas.Samples));
            Assert.That(baked[0].r, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(baked[0].a, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(baked[^1].b, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(baked[^1].a, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(volume.BakedGradient, Is.SameAs(baked));
            Assert.That(volume.GradientVersion, Is.EqualTo(version), "An unchanged gradient must not be baked again.");

            volume.ColorGradient = gradient;
            Assert.That(volume.BakedGradient, Is.SameAs(baked), "Rebaking reuses the sample array.");
            Assert.That(volume.GradientVersion, Is.GreaterThan(version));

            using var atlas = new RetroBeamGradientAtlas();
            Assert.That(atlas.Assign(2, volume), Is.EqualTo(RetroBeamGradientAtlas.RowCoordinate(2)));
        }

        [Test]
        public void AtmosphereRunsAfterTransparentDecalsAndBeforeTheCanonicalResolve()
        {
            Assert.That(RetroPSXRendererFeature.AtmosphereEvent, Is.GreaterThan(RenderPassEvent.AfterRenderingTransparents),
                "Transparent-queue decals must be drawn before the fog so they are attenuated by it.");
            Assert.That(RetroPSXRendererFeature.AtmosphereEvent, Is.LessThan(RenderPassEvent.AfterRenderingPostProcessing));
            Assert.That(RetroPSXRendererFeature.AtmosphereEvent, Is.LessThan(RetroPSXRendererFeature.PostEvent));
        }

        [Test]
        public void MeshConeIsAClosedVolumeThatCoversTheWholeBeam()
        {
            var lightObject = Track(new GameObject("RetroPSX Cone Coverage Test"));
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 8f;
            light.spotAngle = 55f;
            RetroVolumetricLight volume = lightObject.AddComponent<RetroVolumetricLight>();
            var serialized = new SerializedObject(volume);
            serialized.FindProperty("mode").enumValueIndex = (int)RetroVolumetricLightMode.MeshCone;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            int sides = serialized.FindProperty("coneSides").intValue;
            float sourceRadius = serialized.FindProperty("coneSourceRadius").floatValue;

            Mesh cone = volume.ConeMesh;
            Assert.That(cone.vertexCount, Is.EqualTo((sides + 1) * 2 + CapVertices), "Both caps must close the beam so a camera inside it still covers every pixel.");
            float tangent = Mathf.Tan(light.spotAngle * HalfAngle * Mathf.Deg2Rad);
            float apothemScale = Mathf.Cos(Mathf.PI / sides);
            Vector3[] vertices = cone.vertices;
            for (int index = 0; index < (sides + 1) * 2; index++)
            {
                Vector3 vertex = vertices[index];
                float radius = new Vector2(vertex.x, vertex.y).magnitude * apothemScale;
                Assert.That(radius, Is.GreaterThanOrEqualTo(sourceRadius + tangent * vertex.z - CoverageTolerance), "The polygon must circumscribe the analytic cone.");
            }
        }

        [Test]
        public void LocalFogVolumePacksItsSurfaceFade()
        {
            RetroLocalFogVolume volume = CreateLocalFogVolume(new Vector3(0f, 0f, 8f), 0);
            RetroLocalFogVolumeData data = volume.Pack(LocalSlot, true);
            Assert.That(data.WindFade.w, Is.EqualTo(volume.SurfaceFade));
            Assert.That(data.ColorEdge.w, Is.EqualTo(volume.EdgeFalloff));
            Assert.That(data.HalfExtentsDensity.w, Is.EqualTo(volume.Density));
            Assert.That(data.Motion.w, Is.EqualTo(LocalSlot));
            Assert.That(data.State.x, Is.EqualTo(1f));
            Assert.That(volume.Pack(RetroLocalFogVolume.NoSlot, false).State.x, Is.EqualTo(0f));
        }

        [Test]
        public void LocalFogVolumeKeepsItsSimulationSlotAcrossFrames()
        {
            using var simulation = new RetroFogSimulation(LoadFogCompute());
            if (!simulation.IsLocalSupported)
                Assert.Ignore("The local fog simulation needs compute shaders and 3D render textures.");
            RetroLocalFogVolume first = CreateLocalFogVolume(new Vector3(0f, 0f, 8f), 0);
            RetroLocalFogVolume second = CreateLocalFogVolume(new Vector3(4f, 0f, 8f), 0);

            simulation.Step(0f, 1, null);
            simulation.PrepareLocal();
            float firstSlot = simulation.ResolveSlot(first, true, out bool firstFresh);
            float secondSlot = simulation.ResolveSlot(second, true, out _);
            Assert.That(firstFresh, Is.True, "A newly claimed slot starts from the target density.");
            Assert.That(secondSlot, Is.Not.EqualTo(firstSlot));

            simulation.Step(0.016f, 2, null);
            simulation.PrepareLocal();
            Assert.That(simulation.ResolveSlot(first, true, out bool stillFresh), Is.EqualTo(firstSlot));
            Assert.That(stillFresh, Is.False, "A slot simulated last frame keeps advecting its history.");
            Assert.That(simulation.ResolveSlot(second, false, out _), Is.EqualTo(RetroLocalFogVolume.NoSlot),
                "A camera that does not simulate only reads slots written this frame.");
        }

        [Test]
        public void BlockingObstacleClearsFogInsideAndKeepsItAround()
        {
            if (!SystemInfo.supportsComputeShaders || !SystemInfo.supports3DRenderTextures || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Requires compute shaders and 3D render textures.");
            RetroPSXShaderResources resources = Resources.Load<RetroPSXShaderResources>(RetroPSXShaderResources.ResourcePath);
            RetroFogProfile fog = Track(ScriptableObject.CreateInstance<RetroFogProfile>());
            var obstacles = new List<RetroFogObstacle> { CreateObstacle(Vector3.zero, Vector3.one * 4f) };
            using var simulation = new RetroFogSimulation(resources.Fog3D);
            Assert.That(simulation.IsSupported, Is.True);
            simulation.Prepare(Vector3.zero, fog, 0f, 0, obstacles);
            simulation.DispatchImmediate();
            simulation.Prepare(Vector3.zero, fog, 1f / 60f, 1, obstacles);
            simulation.DispatchImmediate();

            var request = AsyncGPUReadback.Request(simulation.CurrentTexture, 0, 0, RetroFogSimulation.Width, 0, RetroFogSimulation.Height, 0, RetroFogSimulation.Depth, null);
            request.WaitForCompletion();
            Assert.That(request.hasError, Is.False);
            Vector4 origin = simulation.GridOrigin;
            float inside = Density(request, origin, Vector3.zero, 0);
            float outside = Density(request, origin, new Vector3(-20f, 0f, -20f), 0);
            float lightMask = Density(request, origin, new Vector3(-20f, 0f, -20f), 1);
            Assert.That(inside, Is.LessThan(1e-3f), "Fog must not enter a blocking obstacle.");
            Assert.That(outside, Is.GreaterThan(0.05f), "Fog must remain around the obstacle.");
            Assert.That(lightMask, Is.EqualTo(1f).Within(1e-3f));
        }

        private static float Density(AsyncGPUReadbackRequest request, Vector4 origin, Vector3 position, int channel)
        {
            int x = Mathf.FloorToInt((position.x - origin.x) / origin.w);
            int y = Mathf.FloorToInt((position.y - origin.y) / origin.w);
            int z = Mathf.FloorToInt((position.z - origin.z) / origin.w);
            NativeArray<ushort> halves = request.GetData<ushort>(z);
            int texel = y * RetroFogSimulation.Width + x;
            return Mathf.HalfToFloat(halves[texel * 2 + channel]);
        }

        private static RetroCullCandidate Candidate(Vector3 center, float weight, int layer, int source) =>
            new() { Sphere = new Vector4(center.x, center.y, center.z, 1f), Weight = weight, Layer = layer, Source = source };

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }

        private Camera CreateCamera()
        {
            var cameraObject = Track(new GameObject("RetroPSX Atmosphere Test Camera"));
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.farClipPlane = 100f;
            return camera;
        }

        private RetroVolumetricLight CreateLight(Vector3 position, int layer)
        {
            var lightObject = Track(new GameObject("RetroPSX Atmosphere Test Light") { layer = layer });
            lightObject.transform.position = position;
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 3f;
            return lightObject.AddComponent<RetroVolumetricLight>();
        }

        private RetroLocalFogVolume CreateLocalFogVolume(Vector3 position, int layer)
        {
            var volumeObject = Track(new GameObject("RetroPSX Local Fog Test") { layer = layer });
            volumeObject.transform.position = position;
            return volumeObject.AddComponent<RetroLocalFogVolume>();
        }

        private RetroFogObstacle CreateObstacle(Vector3 position, Vector3 size)
        {
            var obstacleObject = Track(new GameObject("RetroPSX Atmosphere Test Obstacle"));
            obstacleObject.transform.position = position;
            RetroFogObstacle obstacle = obstacleObject.AddComponent<RetroFogObstacle>();
            var serialized = new SerializedObject(obstacle);
            serialized.FindProperty("shape").enumValueIndex = (int)RetroFogObstacleShape.Box;
            serialized.FindProperty("size").vector3Value = size;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return obstacle;
        }

        private sealed class JobFixture : IDisposable
        {
            internal NativeArray<Vector4> Planes;
            internal NativeArray<RetroCullCandidate> Candidates;
            internal NativeArray<int> Selected;
            internal NativeArray<float> Scores;
            private NativeArray<int> count;

            internal JobFixture(int candidates)
            {
                Planes = new NativeArray<Vector4>(RetroLightCollector.PlaneCount, Allocator.TempJob);
                for (int index = 0; index < Planes.Length; index++)
                    Planes[index] = new Vector4(0f, 0f, 0f, 1f);
                Candidates = new NativeArray<RetroCullCandidate>(candidates, Allocator.TempJob);
                Selected = new NativeArray<int>(RetroVolumetricProfile.LocalLightCapacity, Allocator.TempJob);
                Scores = new NativeArray<float>(RetroVolumetricProfile.LocalLightCapacity, Allocator.TempJob);
                count = new NativeArray<int>(1, Allocator.TempJob);
            }

            internal int Run(int candidates, int layerMask, int maximum)
            {
                new RetroLightCullJob
                {
                    Planes = Planes,
                    Candidates = Candidates,
                    Selected = Selected,
                    Scores = Scores,
                    SelectedCount = count,
                    CandidateCount = candidates,
                    LayerMask = layerMask,
                    Maximum = maximum,
                    Viewer = Vector3.zero
                }.Run();
                return count[0];
            }

            public void Dispose()
            {
                Planes.Dispose();
                Candidates.Dispose();
                Selected.Dispose();
                Scores.Dispose();
                count.Dispose();
            }
        }
    }
}
