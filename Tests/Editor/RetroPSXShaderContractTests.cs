using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.TestTools;
using RetroPSX.Rendering;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RetroPSX.Tests
{
    public sealed class RetroPSXShaderContractTests
    {
        private const string NewUrpCheck = "#if UNITY_VERSION >= 60070000";
        private static readonly string[] UtilsInUrp176 = { "/Universal2D.hlsl", "/SurfaceType.hlsl" };

        [Test]
        public void ShadowCasterUsesUrpDirectionalOnlyNearPlaneClamping()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(RetroPSXShaderContractTests).Assembly);
            Assert.That(package, Is.Not.Null, "Could not resolve the RetroPSX package path.");
            string path = Path.Combine(package.resolvedPath, "Runtime", "Shaders", "Includes", "RetroPSXDepthPass.hlsl");
            string source = File.ReadAllText(path);

            StringAssert.Contains("ApplyShadowClamping(clipPosition)", source);
            StringAssert.DoesNotContain("clipPosition.z = min", source,
                "Punctual shadow casters must not be clamped to the near plane on reversed-Z platforms.");
            StringAssert.DoesNotContain("clipPosition.z = max", source,
                "Punctual shadow casters must not be clamped to the near plane on forward-Z platforms.");
        }

        [Test]
        public void RuntimeShaderResourcesContainEveryPostShader()
        {
            RetroPSXShaderResources shaders = Resources.Load<RetroPSXShaderResources>(RetroPSXShaderResources.ResourcePath);

            Assert.That(shaders, Is.Not.Null);
            Assert.That(shaders.Resolve?.name, Is.EqualTo("Hidden/RetroPSX/Resolve"));
            Assert.That(shaders.Presentation?.name, Is.EqualTo("Hidden/RetroPSX/Presentation"));
            Assert.That(shaders.Volumetric?.name, Is.EqualTo("Hidden/RetroPSX/VolumetricRaymarch"));
            Assert.That(shaders.VolumetricComposite?.name, Is.EqualTo("Hidden/RetroPSX/VolumetricComposite"));
            Assert.That(shaders.CRT?.name, Is.EqualTo("Hidden/RetroPSX/CRT"));
            Assert.That(shaders.MeshLight?.name, Is.EqualTo("Hidden/RetroPSX/MeshLight"));
            Assert.That(shaders.Fog3D, Is.Not.Null);
            Assert.That(shaders.Fog3D.HasKernel("Simulate"), Is.True);
            Assert.That(shaders.Fog3D.HasKernel("SimulateLocal"), Is.False, "Local fog lives in the smoke solver now.");
            Assert.That(shaders.Smoke, Is.Not.Null);
            foreach (string kernel in RetroSmokeSimulation.KernelNames)
                Assert.That(shaders.Smoke.HasKernel(kernel), Is.True, kernel);
        }

        [Test]
        public void SmokeSolverThreadGroupMatchesTheSimulation()
        {
            string source = Read("Atmosphere", "RetroPSXSmoke.compute");
            StringAssert.Contains($"#define RETRO_SMOKE_THREADS {RetroSmokeSimulation.ThreadGroupSize}\n", source);
            Assert.That(RetroSmokeVolume.MistLowResolution % RetroSmokeSimulation.ThreadGroupSize, Is.Zero);
            Assert.That(RetroSmokeVolume.MistHighResolution % RetroSmokeSimulation.ThreadGroupSize, Is.Zero);
            Assert.That(RetroSmokeVolume.PlumeLowResolution % RetroSmokeSimulation.ThreadGroupSize, Is.Zero);
            Assert.That(RetroSmokeVolume.PlumeHighResolution % RetroSmokeSimulation.ThreadGroupSize, Is.Zero);
            Assert.That(RetroSmokeAtlas.Slots % RetroSmokeSimulation.ThreadGroupSize, Is.Zero);
        }

        [Test]
        public void OrderedDitherStaysInTheResolveAndNeverReachesTheAtmosphereBuffer()
        {
            string noise = Read("Includes", "RetroPSXNoise.hlsl");
            string finalColor = Read("Includes", "RetroPSXFinalColor.hlsl");
            string raymarch = Read("Atmosphere", "RetroPSXVolumetricRaymarch.shader");
            StringAssert.Contains("float RetroPSX_Bayer4(int2 pixel)", noise);
            StringAssert.Contains("RetroPSX_Bayer4(cell)", finalColor);
            StringAssert.DoesNotContain("RetroPSX_Bayer4", raymarch,
                "The atmosphere buffer is upscaled, so an ordered matrix there becomes a checkerboard on screen.");
            StringAssert.Contains("RetroPSX_InterleavedGradient(floor(input.positionCS.xy))", raymarch);
        }

        [Test]
        public void SmokeShaderGraphNodesAreReflected()
        {
            string source = Read("ShaderGraph", "RetroPSXSmokeNodes.hlsl");
            StringAssert.Contains("#include \"ShaderApiReflectionSupport.hlsl\"", source);
            string[] keys = { "Density", "Sample", "March", "Transmittance", "Bayer4", "Apply" };
            foreach (string key in keys)
                StringAssert.Contains($"<sg:ProviderKey>RetroPSX.Smoke.{key}</sg:ProviderKey>", source);
            int exports = source.Split("UNITY_EXPORT_REFLECTION\n").Length - 1;
            Assert.That(exports, Is.EqualTo(keys.Length));
        }

        [Test]
        public void LitReadsTheInputOfTheInstalledUrp()
        {
            string input = Read("Includes", "RetroPSXLitInput.hlsl");
            StringAssert.Contains("#include \"Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl\"", input);
            StringAssert.DoesNotContain("Shaders/Utils/", input,
                "A copied LitInput only matches the Lit passes of the URP version it was copied from.");
        }

        [Test]
        public void IncludesAddedInUrp177AreBehindAVersionCheck()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(RetroPSXShaderContractTests).Assembly);
            Assert.That(package, Is.Not.Null);
            string root = Path.Combine(package.resolvedPath, "Runtime", "Shaders");
            foreach (string path in Directory.GetFiles(root, "*.*", SearchOption.AllDirectories))
            {
                string extension = Path.GetExtension(path);
                if (extension != ".hlsl" && extension != ".shader" && extension != ".compute") continue;
                Stack<bool> branches = new();
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("#if")) branches.Push(line == NewUrpCheck);
                    else if (line.StartsWith("#el")) { branches.Pop(); branches.Push(false); }
                    else if (line.StartsWith("#endif")) branches.Pop();
                    else if (line.StartsWith("#include") && line.Contains("render-pipelines.universal/Shaders/Utils/") &&
                             !Array.Exists(UtilsInUrp176, line.Contains))
                        Assert.That(branches, Has.Member(true), $"{Path.GetFileName(path)}: {line}");
                }
            }
        }

        [Test, UnityPlatform(RuntimePlatform.WindowsEditor)]
        public void UnlitCompilesWithEveryMainLightShadowMode(
            [Values("", "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_CASCADE", "_MAIN_LIGHT_SHADOWS_SCREEN")] string shadows)
        {
            string[] keywords = shadows.Length > 0 ? new[] { shadows } : Array.Empty<string>();
            ShaderData.Pass pass = ShaderUtil.GetShaderData(Shader.Find("RetroPSX/Unlit")).GetSubshader(0).GetPass(0);
            Assert.That(pass.Name, Is.EqualTo("RetroPSXForward"));
            foreach (ShaderType stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
            {
                ShaderData.VariantCompileInfo variant = pass.CompileVariant(stage, keywords,
                    ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64);
                Assert.That(variant.Success, Is.True, $"{stage}: {string.Join(", ", Array.ConvertAll(variant.Messages, m => m.message))}");
            }
        }

        [Test]
        public void MaterialGlobalsAndNormalsCoverTheDepthPrepass()
        {
            Assert.That(RetroPSXRendererFeature.SetupEvent, Is.LessThanOrEqualTo(UnityEngine.Rendering.Universal.RenderPassEvent.BeforeRenderingPrePasses));
            Material material = new(Shader.Find("RetroPSX/Unlit"));
            try
            {
                Assert.That(material.FindPass("DepthNormalsOnly"), Is.GreaterThanOrEqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(material);
            }
        }

        [Test, UnityPlatform(RuntimePlatform.WindowsEditor)]
        public void LitMaterialBufferIsTheSameInEveryPass()
        {
            ShaderData.Subshader subshader = ShaderUtil.GetShaderData(Shader.Find("RetroPSX/Lit")).GetSubshader(0);
            HashSet<int> sizes = new();
            HashSet<string> fields = new();
            for (int index = 0; index < subshader.PassCount; index++)
            {
                ShaderData.Pass pass = subshader.GetPass(index);
                foreach (ShaderType stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                {
                    ShaderData.VariantCompileInfo variant = pass.CompileVariant(stage, Array.Empty<string>(),
                        ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64);
                    Assert.That(variant.Success, Is.True, $"{pass.Name} {stage}");
                    foreach (ShaderData.ConstantBufferInfo buffer in variant.ConstantBuffers)
                    {
                        if (buffer.Name != "UnityPerMaterial") continue;
                        sizes.Add(buffer.Size);
                        foreach (ShaderData.ConstantInfo field in buffer.Fields) fields.Add(field.Name);
                    }
                }
            }

            Assert.That(sizes, Has.Count.EqualTo(1), "The SRP Batcher needs one UnityPerMaterial layout.");
            Assert.That(fields, Is.SupersetOf(new[]
                { "_PSXTint", "_PSXResolution", "_PSXJitter", "_PSXExposure", "_PSXSaturation", "_PSXColorSteps", "_BaseColor" }));
        }

        private static string Read(string folder, string file)
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(RetroPSXShaderContractTests).Assembly);
            Assert.That(package, Is.Not.Null);
            return File.ReadAllText(Path.Combine(package.resolvedPath, "Runtime", "Shaders", folder, file)).Replace("\r\n", "\n");
        }

        [Test]
        public void BeamShadersSampleTheGradientAtlasLikeItIsBaked()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(RetroPSXShaderContractTests).Assembly);
            Assert.That(package, Is.Not.Null);
            string shaders = Path.Combine(package.resolvedPath, "Runtime", "Shaders", "Atmosphere");
            string expected = $"#define RETRO_BEAM_GRADIENT_SAMPLES {RetroBeamGradientAtlas.Samples}.0";
            StringAssert.Contains(expected, File.ReadAllText(Path.Combine(shaders, "RetroPSXVolumetricRaymarch.shader")));
            StringAssert.Contains(expected, File.ReadAllText(Path.Combine(shaders, "RetroPSXMeshLight.shader")));
        }

        [Test]
        public void AtmosphereShadersNeverQuantizeOrBandTheRay()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(RetroPSXShaderContractTests).Assembly);
            Assert.That(package, Is.Not.Null);
            string shaders = Path.Combine(package.resolvedPath, "Runtime", "Shaders", "Atmosphere");
            string composite = File.ReadAllText(Path.Combine(shaders, "RetroPSXVolumetricComposite.shader"));
            string raymarch = File.ReadAllText(Path.Combine(shaders, "RetroPSXVolumetricRaymarch.shader"));

            StringAssert.DoesNotContain("RetroPSX_ApplyFinalImagePrecision", composite);
            StringAssert.DoesNotContain("RetroPSX_ApplyArtisticColor", composite);
            StringAssert.DoesNotContain("bandCount", raymarch);
            StringAssert.Contains("RetroPSX_SmokeBand(FogFieldSample(positionWS), fogBands, RETRO_FOG_BAND_ROUNDING)", raymarch,
                "Density bands only quantize the fog density, never the ray steps or the composite.");
        }

        [Test]
        public void AtmosphereNeverCyclesItsNoiseOverTime()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(RetroPSXShaderContractTests).Assembly);
            Assert.That(package, Is.Not.Null);
            string shaders = Path.Combine(package.resolvedPath, "Runtime", "Shaders", "Atmosphere");
            string raymarch = File.ReadAllText(Path.Combine(shaders, "RetroPSXVolumetricRaymarch.shader"));
            string meshLight = File.ReadAllText(Path.Combine(shaders, "RetroPSXMeshLight.shader"));

            StringAssert.DoesNotContain("TEMPORAL", raymarch);
            StringAssert.DoesNotContain("RetroPSX_PSXRayOffset", raymarch);
            StringAssert.DoesNotContain("RetroPSX_PSXRayOffset", meshLight);
            StringAssert.Contains("MarchSmokeVolumes", raymarch);
            StringAssert.DoesNotContain("_Time", Read("Atmosphere", "RetroPSXFog3D.compute"));
            StringAssert.Contains("Cull Back", meshLight);
        }

        [TestCase("Raster/RetroPSXResolve.shader", "_RetroPreserveAlpha > 0.5 ? original.a : 1.0")]
        [TestCase("Raster/RetroPSXPresentation.shader", "_RetroPreserveAlpha > 0.5 ? color.a : 1.0")]
        [TestCase("Atmosphere/RetroPSXVolumetricComposite.shader", "_RetroPreserveAlpha > 0.5 ? baseColor.a : 1.0")]
        [TestCase("Display/RetroPSXCRT.shader", "_RetroPreserveAlpha > 0.5 ? centerSample.a : 1.0")]
        public void FinalImageShadersUseExplicitAlphaPolicy(string relativePath, string expectedExpression)
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(RetroPSXShaderContractTests).Assembly);
            Assert.That(package, Is.Not.Null);
            string path = Path.Combine(package.resolvedPath, "Runtime", "Shaders", relativePath);
            string source = File.ReadAllText(path);

            StringAssert.Contains(expectedExpression, source);
        }

        [Test]
        public void CrtFilteringIgnoresRgbFromTransparentTexels()
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(RetroPSXShaderContractTests).Assembly);
            Assert.That(package, Is.Not.Null);
            string path = Path.Combine(package.resolvedPath, "Runtime", "Shaders", "Display", "RetroPSXCRT.shader");
            string source = File.ReadAllText(path);

            StringAssert.Contains("half4 SampleDisplay(float2 uv)", source);
            StringAssert.Contains("sample00.rgb * sample00.a", source);
            StringAssert.Contains("premultiplied / alpha", source);
            StringAssert.Contains("half3 SampleCoveredColor(float2 uv, half4 centerSample)", source);
            StringAssert.Contains("sample.a / max(centerSample.a", source);
            StringAssert.Contains("centerSample.a <= 0.0001", source);
        }
    }
}
