using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;
using RetroPSX.Rendering;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RetroPSX.Tests
{
    public sealed class RetroSmokeTests
    {
        private const int WarmupCalls = 4;
        private const int MeasuredCalls = 64;
        private const float FrameDelta = RetroSmokeClock.TickInterval * 1.01f;
        private const float FarAway = 500f;
        private const int CrossingTicks = 45;
        private const int RecoveryTicks = 150;
        private const int RiseTicks = 120;
        private const float PlumeRiseShare = 0.2f;
        private const float CrossingSpeed = 4f;
        private const float GroundOffset = -0.6f;
        private const float MistFill = 0.55f;
        private const float ControlOffset = 40f;
        private const float BurstSpeed = 4f;
        private const float BurstRadius = 2f;
        private const float BurstHeight = 8f;
        private const int BurstTicks = 30;

        private readonly List<Object> created = new();

        [TearDown]
        public void TearDown()
        {
            for (int index = created.Count - 1; index >= 0; index--)
                if (created[index] != null)
                    Object.DestroyImmediate(created[index]);
            created.Clear();
        }

        [Test]
        public void SmokeBuffersMatchTheShaderLayout()
        {
            Assert.That(RetroSmokeVolumeData.Stride, Is.EqualTo(Marshal.SizeOf<RetroSmokeVolumeData>()));
            Assert.That(RetroSmokeSlotData.Stride, Is.EqualTo(Marshal.SizeOf<RetroSmokeSlotData>()));
            Assert.That(RetroSmokeEmitterData.Stride, Is.EqualTo(Marshal.SizeOf<RetroSmokeEmitterData>()));
            Assert.That(RetroSmokeDisturberData.Stride, Is.EqualTo(Marshal.SizeOf<RetroSmokeDisturberData>()));
        }

        [Test]
        public void ClockTicksAtThirtyHertzAndNeverTwicePerFrame()
        {
            var clock = new RetroSmokeClock();
            int ticks = 0;
            for (int frame = 0; frame < 60; frame++)
                if (clock.Advance(1f / 60f))
                    ticks++;
            Assert.That(ticks, Is.InRange(29, 30));

            int before = clock.Ticks;
            Assert.That(clock.Advance(1f), Is.True);
            Assert.That(clock.Ticks - before, Is.EqualTo(1), "A long frame still runs a single step.");
            Assert.That(clock.Advance(0f), Is.False, "Time scale zero freezes the smoke.");
            Assert.That(clock.Advance(-1f), Is.False);
        }

        [Test]
        public void TiersFollowDistanceAndVisibility()
        {
            Assert.That(RetroSmokeSimulation.Classify(true, 5f), Is.EqualTo(RetroSmokeTier.Full));
            Assert.That(RetroSmokeSimulation.Classify(true, 50f), Is.EqualTo(RetroSmokeTier.Reduced));
            Assert.That(RetroSmokeSimulation.Classify(false, 5f), Is.EqualTo(RetroSmokeTier.Reduced));
            Assert.That(RetroSmokeSimulation.Classify(false, 50f), Is.EqualTo(RetroSmokeTier.Frozen));
            Assert.That(RetroSmokeSimulation.Classify(false, 100f), Is.EqualTo(RetroSmokeTier.Released));
            Assert.That(RetroSmokeSimulation.Classify(true, 100f), Is.EqualTo(RetroSmokeTier.Released), "A visible speck on the horizon is not worth a slot.");

            Assert.That(RetroSmokeSimulation.StepFor(RetroSmokeTier.Full, 7, 1), Is.EqualTo(RetroSmokeClock.TickInterval));
            Assert.That(RetroSmokeSimulation.StepFor(RetroSmokeTier.Frozen, 0, 0), Is.Zero);
            int steps = 0;
            float simulated = 0f;
            for (int tick = 0; tick < RetroSmokeSimulation.ReducedInterval * 10; tick++)
            {
                float step = RetroSmokeSimulation.StepFor(RetroSmokeTier.Reduced, tick, 2);
                steps += step > 0f ? 1 : 0;
                simulated += step;
            }
            Assert.That(steps, Is.EqualTo(10));
            Assert.That(simulated, Is.EqualTo(RetroSmokeClock.TickInterval * RetroSmokeSimulation.ReducedInterval * 10).Within(1e-4f),
                "A reduced volume runs fewer, longer steps but keeps real time.");
        }

        [Test]
        public void SlotsPersistAcrossFramesAndFreeWhenVeryFar()
        {
            using var simulation = new RetroSmokeSimulation(null);
            RetroSmokeVolume first = CreateVolume(new Vector3(0f, 0f, 6f), RetroSmokeMode.GroundMist);
            RetroSmokeVolume second = CreateVolume(new Vector3(14f, 0f, 6f), RetroSmokeMode.GroundMist);
            RetroSmokeVolume plume = CreateVolume(new Vector3(0f, 0f, -6f), RetroSmokeMode.Plume);
            var volumes = new List<RetroSmokeVolume> { first, second, plume };

            Step(simulation, Vector3.zero, 1, volumes, null, null);
            int firstSlot = simulation.Mist.FindSlot(first);
            int secondSlot = simulation.Mist.FindSlot(second);
            Assert.That(firstSlot, Is.GreaterThanOrEqualTo(0));
            Assert.That(secondSlot, Is.GreaterThanOrEqualTo(0));
            Assert.That(secondSlot, Is.Not.EqualTo(firstSlot));
            Assert.That(simulation.Plume.FindSlot(plume), Is.GreaterThanOrEqualTo(0), "Plumes and mists live in separate atlases.");

            Step(simulation, Vector3.zero, 2, volumes, null, null);
            Assert.That(simulation.Mist.FindSlot(first), Is.EqualTo(firstSlot), "A volume keeps its slot and its history.");

            Step(simulation, Vector3.one * FarAway, 3, volumes, null, null);
            Assert.That(simulation.Mist.FindSlot(first), Is.EqualTo(-1), "A volume far from every camera gives its slot back.");
            Assert.That(simulation.Plume.FindSlot(plume), Is.EqualTo(-1));
        }

        [Test]
        public void UpdateAllocatesNoGarbagePerFrame()
        {
            using var simulation = new RetroSmokeSimulation(null);
            var volumes = new List<RetroSmokeVolume>
            {
                CreateVolume(new Vector3(0f, 0f, 6f), RetroSmokeMode.GroundMist),
                CreateVolume(new Vector3(0f, 0f, -6f), RetroSmokeMode.Plume)
            };
            var emitters = new List<RetroSmokeEmitter> { CreateEmitter(new Vector3(0f, -2f, -6f)) };
            var disturbers = new List<RetroSmokeDisturber> { CreateDisturber(new Vector3(0f, GroundOffset, 6f)) };
            var visible = new RetroSmokeVolume[RetroSmokeSimulation.VisibleCapacity];
            visible[0] = volumes[0];
            visible[1] = volumes[1];
            using var packed = new NativeArray<RetroSmokeVolumeData>(RetroSmokeSimulation.VisibleCapacity, Allocator.Persistent);

            for (int frame = 0; frame < WarmupCalls; frame++)
            {
                Step(simulation, Vector3.zero, frame, volumes, emitters, disturbers);
                simulation.PackVisible(visible, 2, packed);
            }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int frame = 0; frame < MeasuredCalls; frame++)
            {
                Step(simulation, Vector3.zero, WarmupCalls + frame, volumes, emitters, disturbers);
                simulation.PackVisible(visible, 2, packed);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }

        [Test]
        public void GroundMistFlowsBackAfterABodyCutsThroughIt()
        {
            RetroSmokeSimulation simulation = CreateGpuSimulation();
            using (simulation)
            {
                RetroSmokeVolume mist = CreateVolume(Vector3.zero, RetroSmokeMode.GroundMist);
                RetroSmokeVolume control = CreateVolume(new Vector3(ControlOffset, 0f, 0f), RetroSmokeMode.GroundMist);
                mist.Fill = MistFill;
                control.Fill = MistFill;
                RetroSmokeDisturber body = CreateDisturber(new Vector3(-5f, GroundOffset, 0f));
                var volumes = new List<RetroSmokeVolume> { mist, control };
                var disturbers = new List<RetroSmokeDisturber> { body };
                Vector3 viewer = new Vector3(ControlOffset * 0.5f, 2f, 0f);

                int frame = 1;
                for (int tick = 0; tick < CrossingTicks; tick++, frame++)
                {
                    body.transform.position += Vector3.right * (CrossingSpeed * RetroSmokeClock.TickInterval);
                    Step(simulation, viewer, frame, volumes, null, disturbers);
                    simulation.DispatchImmediate();
                }
                float[] crossing = ReadMist(simulation, mist);
                float[] reference = ReadMist(simulation, control);
                Assert.That(Minimum(crossing), Is.GreaterThan(0f), "The body cuts the mist softly, never down to an empty hole.");
                Assert.That(MaximumDifference(crossing, reference), Is.GreaterThan(0.02f), "The body must disturb the mist.");

                body.transform.position = Vector3.right * FarAway;
                for (int tick = 0; tick < RecoveryTicks; tick++, frame++)
                {
                    Step(simulation, viewer, frame, volumes, null, disturbers);
                    simulation.DispatchImmediate();
                }
                float[] recovered = ReadMist(simulation, mist);
                reference = ReadMist(simulation, control);
                Assert.That(Mean(recovered), Is.EqualTo(Mean(reference)).Within(MistFill * 0.15f), "The mist flows back to its ambient level.");
                Assert.That(MaximumDifference(recovered, reference), Is.LessThan(MistFill * 0.5f), "No hard hole stays behind.");
            }
        }

        [Test]
        public void ALandingBurstOpensAHollowAndPilesTheMistAroundIt()
        {
            RetroSmokeSimulation simulation = CreateGpuSimulation();
            using (simulation)
            {
                RetroSmokeVolume mist = CreateVolume(Vector3.zero, RetroSmokeMode.GroundMist);
                RetroSmokeVolume control = CreateVolume(new Vector3(ControlOffset, 0f, 0f), RetroSmokeMode.GroundMist);
                mist.Fill = MistFill;
                control.Fill = MistFill;
                mist.RefillRate = control.RefillRate = 0f;
                mist.Dissipation = control.Dissipation = 0f;
                RetroSmokeDisturber body = CreateDisturber(new Vector3(0f, GroundOffset, 0f));
                RetroSmokeDisturber high = CreateDisturber(new Vector3(ControlOffset, BurstHeight, 0f));
                var volumes = new List<RetroSmokeVolume> { mist, control };
                var disturbers = new List<RetroSmokeDisturber> { body, high };
                Vector3 viewer = new Vector3(ControlOffset * 0.5f, 2f, 0f);

                for (int tick = 1; tick <= BurstTicks; tick++)
                {
                    if (tick == 3)
                    {
                        body.Burst(BurstSpeed, BurstRadius);
                        high.Burst(BurstSpeed, BurstRadius);
                    }
                    Step(simulation, viewer, tick, volumes, null, disturbers);
                    simulation.DispatchImmediate();
                }

                float[] blown = ReadMist(simulation, mist);
                float[] reference = ReadMist(simulation, control);
                int middle = blown.Length / 2 + Mathf.RoundToInt(Mathf.Sqrt(blown.Length)) / 2;
                Assert.That(blown[middle], Is.LessThan(reference[middle] * 0.4f), "The landing opens a hollow.");
                Assert.That(MaximumRise(blown, reference), Is.GreaterThan(0.05f), "The mist piles up around the hollow.");
                Assert.That(Mean(blown), Is.EqualTo(Mean(reference)).Within(MistFill * 0.1f), "The mist is moved, not erased.");
                Assert.That(body.BurstSpeed, Is.Zero, "The burst is spent.");
                Assert.That(reference[middle], Is.GreaterThan(0.1f), "A burst far above the mist leaves it alone.");
            }
        }

        [Test]
        public void ABurstOnADisabledBodyIsIgnoredAndTheStrongestOneWins()
        {
            RetroSmokeDisturber body = CreateDisturber(Vector3.zero);
            body.Burst(BurstSpeed, BurstRadius);
            body.Burst(1f, BurstRadius);
            Assert.That(body.BurstSpeed, Is.EqualTo(BurstSpeed));
            body.enabled = false;
            body.enabled = true;
            Assert.That(body.BurstSpeed, Is.Zero);
            body.enabled = false;
            body.Burst(BurstSpeed, BurstRadius);
            Assert.That(body.BurstSpeed, Is.Zero);
        }

        [Test]
        public void PlumeRisesFromItsEmitter()
        {
            RetroSmokeSimulation simulation = CreateGpuSimulation();
            using (simulation)
            {
                RetroSmokeVolume plume = CreateVolume(Vector3.zero, RetroSmokeMode.Plume);
                plume.Center = new Vector3(0f, 3f, 0f);
                plume.Size = new Vector3(3f, 6f, 3f);
                plume.Fill = 0f;
                plume.Wind = Vector3.zero;
                RetroSmokeEmitter emitter = CreateEmitter(new Vector3(0f, 0.4f, 0f));
                var volumes = new List<RetroSmokeVolume> { plume };
                var emitters = new List<RetroSmokeEmitter> { emitter };
                Vector3 viewer = new Vector3(0f, 2f, -8f);

                float earlyHeight = 0f;
                for (int tick = 1; tick <= RiseTicks; tick++)
                {
                    Step(simulation, viewer, tick, volumes, emitters, null);
                    simulation.DispatchImmediate();
                    if (tick == RiseTicks / 3)
                        earlyHeight = PlumeCentroid(simulation, plume, out _);
                }
                float lateHeight = PlumeCentroid(simulation, plume, out float total);
                Assert.That(total, Is.GreaterThan(0f), "The emitter must feed smoke into the volume.");
                Assert.That(lateHeight, Is.GreaterThan(earlyHeight), "Hot smoke rises.");
                Assert.That(lateHeight, Is.GreaterThan(PlumeRiseShare), "The column climbs well above its source.");
            }
        }

        private static void Step(RetroSmokeSimulation simulation, Vector3 viewer, int frame, List<RetroSmokeVolume> volumes,
            List<RetroSmokeEmitter> emitters, List<RetroSmokeDisturber> disturbers)
        {
            for (int index = 0; index < volumes.Count; index++)
                volumes[index].VisibleFrame = frame;
            simulation.Update(viewer, frame, FrameDelta, frame * RetroSmokeClock.TickInterval, volumes, emitters, disturbers);
        }

        private static RetroSmokeSimulation CreateGpuSimulation()
        {
            if (!SystemInfo.supportsComputeShaders || !SystemInfo.supports3DRenderTextures || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Requires compute shaders and 3D render textures.");
            var simulation = new RetroSmokeSimulation(Resources.Load<RetroPSXShaderResources>(RetroPSXShaderResources.ResourcePath).Smoke);
            Assert.That(simulation.IsSupported, Is.True);
            return simulation;
        }

        private static float[] ReadMist(RetroSmokeSimulation simulation, RetroSmokeVolume volume)
        {
            RetroSmokeAtlas atlas = simulation.Mist;
            int slot = atlas.FindSlot(volume);
            Assert.That(slot, Is.GreaterThanOrEqualTo(0));
            int resolution = volume.GridResolution;
            var request = AsyncGPUReadback.Request(atlas.CurrentDensity, 0, 0, resolution, 0, resolution, slot, 1, null);
            request.WaitForCompletion();
            Assert.That(request.hasError, Is.False);
            NativeArray<ushort> halves = request.GetData<ushort>(0);
            const int border = 3;
            var values = new List<float>();
            for (int z = border; z < resolution - border; z++)
                for (int x = border; x < resolution - border; x++)
                    values.Add(Mathf.HalfToFloat(halves[(z * resolution + x) * 2]));
            return values.ToArray();
        }

        private static float PlumeCentroid(RetroSmokeSimulation simulation, RetroSmokeVolume volume, out float total)
        {
            RetroSmokeAtlas atlas = simulation.Plume;
            int slot = atlas.FindSlot(volume);
            Assert.That(slot, Is.GreaterThanOrEqualTo(0));
            int resolution = volume.GridResolution;
            var request = AsyncGPUReadback.Request(atlas.CurrentDensity, 0, 0, resolution, 0, resolution, slot * resolution, resolution, null);
            request.WaitForCompletion();
            Assert.That(request.hasError, Is.False);
            total = 0f;
            float weighted = 0f;
            for (int z = 0; z < resolution; z++)
            {
                NativeArray<ushort> halves = request.GetData<ushort>(z);
                for (int y = 0; y < resolution; y++)
                    for (int x = 0; x < resolution; x++)
                    {
                        float density = Mathf.Max(0f, Mathf.HalfToFloat(halves[(y * resolution + x) * 2]));
                        total += density;
                        weighted += density * (y + 0.5f) / resolution;
                    }
            }
            return total > 0f ? weighted / total : 0f;
        }

        private static float Minimum(float[] values)
        {
            float minimum = float.MaxValue;
            foreach (float value in values)
                minimum = Mathf.Min(minimum, value);
            return minimum;
        }

        private static float MaximumRise(float[] values, float[] reference)
        {
            float rise = float.MinValue;
            for (int index = 0; index < values.Length; index++)
                rise = Mathf.Max(rise, values[index] - reference[index]);
            return rise;
        }

        private static float Mean(float[] values)
        {
            float sum = 0f;
            foreach (float value in values)
                sum += value;
            return sum / values.Length;
        }

        private static float MaximumDifference(float[] first, float[] second)
        {
            float difference = 0f;
            for (int index = 0; index < first.Length; index++)
                difference = Mathf.Max(difference, Mathf.Abs(first[index] - second[index]));
            return difference;
        }

        private RetroSmokeVolume CreateVolume(Vector3 position, RetroSmokeMode mode)
        {
            var volumeObject = Track(new GameObject("RetroPSX Smoke Volume Test"));
            volumeObject.transform.position = position;
            RetroSmokeVolume volume = volumeObject.AddComponent<RetroSmokeVolume>();
            volume.Mode = mode;
            return volume;
        }

        private RetroSmokeEmitter CreateEmitter(Vector3 position)
        {
            var emitterObject = Track(new GameObject("RetroPSX Smoke Emitter Test"));
            emitterObject.transform.position = position;
            return emitterObject.AddComponent<RetroSmokeEmitter>();
        }

        private RetroSmokeDisturber CreateDisturber(Vector3 position)
        {
            var disturberObject = Track(new GameObject("RetroPSX Smoke Disturber Test"));
            disturberObject.transform.position = position;
            return disturberObject.AddComponent<RetroSmokeDisturber>();
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }
    }
}
