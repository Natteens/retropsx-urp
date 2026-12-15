using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using RetroPSX.Rendering;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace RetroPSX.Tests
{
    public sealed class RetroPSXShaderReadinessTests
    {
        private const int CompileFrameBudget = 1200;
        private const int TextureSize = 64;

        private Shader shader;
        private Material material;

        [SetUp]
        public void CreateUncompiledMaterial()
        {
            string source =
                "Shader \"Hidden/RetroPSX/Tests/Readiness" + Guid.NewGuid().ToString("N") + "\"\n" +
                "{ SubShader { Pass { HLSLPROGRAM\n" +
                "#pragma vertex Vert\n" +
                "#pragma fragment Frag\n" +
                "float4 Vert(float4 position : POSITION) : SV_POSITION { return position; }\n" +
                "half4 Frag() : SV_Target { return half4(0, 0, 0, 1); }\n" +
                "ENDHLSL } } }";
            shader = ShaderUtil.CreateShaderAsset(source, false);
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        [TearDown]
        public void DestroyMaterial()
        {
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(shader);
        }

        [Test]
        public void MissingMaterialIsNeverReady()
        {
            Assert.That(RetroPSXShaderReadiness.Ready(null), Is.False);
        }

        [UnityTest]
        public IEnumerator UncompiledMaterialIsHeldBackUntilEveryPassCompiles()
        {
            Assert.That(ShaderUtil.IsPassCompiled(material, 0), Is.False, "The test shader must start uncompiled.");
            Assert.That(RetroPSXShaderReadiness.Ready(material), Is.False);

            int frames = 0;
            while (!RetroPSXShaderReadiness.Ready(material) && frames < CompileFrameBudget)
            {
                frames++;
                yield return null;
            }

            Assert.That(RetroPSXShaderReadiness.Ready(material), Is.True, "Requested passes never finished compiling.");
        }

        [Test]
        public void PostPassStaysOffWhileItsResolveShaderCompiles()
        {
            var pass = new RetroPSXPostPass(material, material, material);

            Assert.That(pass.HasRequiredMaterials(null), Is.False);
        }

        [Test]
        public void PostPassTexturesStartClearedToBlack()
        {
            var source = new TextureDesc(TextureSize, TextureSize) { clearBuffer = false, clearColor = Color.yellow };

            TextureDesc flattened = RetroPSXPostPass.Flatten(source, nameof(PostPassTexturesStartClearedToBlack));

            Assert.That(flattened.clearBuffer, Is.True);
            Assert.That(flattened.clearColor, Is.EqualTo(Color.black));
        }

        [TestCase("RetroPSXPostPass.cs")]
        [TestCase("RetroPSXAtmospherePass.cs")]
        public void FullScreenPassesNeverPresentUnclearedTextures(string file)
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(RetroPSXShaderReadinessTests).Assembly);
            Assert.That(package, Is.Not.Null);
            string source = File.ReadAllText(Path.Combine(package.resolvedPath, "Runtime", "Rendering", "Passes", file));

            StringAssert.DoesNotContain("clearBuffer = false", source);
            StringAssert.Contains("RetroPSXShaderReadiness.Ready(", source);
        }
    }
}
