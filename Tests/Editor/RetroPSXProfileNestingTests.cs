using System.Collections.Generic;
using NUnit.Framework;
using RetroPSX.Editor;
using UnityEditor;
using UnityEngine;

namespace RetroPSX.Tests
{
    public sealed class RetroPSXProfileNestingTests
    {
        private const string Parent = "Assets";
        private const string FolderName = "__RetroPSXNestingTests";
        private const string Folder = Parent + "/" + FolderName;
        private const float LooseDensity = 0.123f;

        [SetUp]
        public void CreateFolder()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(Parent, FolderName);
        }

        [TearDown]
        public void DeleteFolder() => AssetDatabase.DeleteAsset(Folder);

        [Test]
        public void NewProfileSetIsCompleteAndNested()
        {
            RetroPSXPipelineProfile root = RetroPSXProfileFactory.CreateProfileSet(Folder, "Fresh");

            Assert.That(root.IsComplete, Is.True);
            Assert.That(RetroPSXProfileFactory.IsNested(root), Is.True);
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(root)), Has.Length.EqualTo(RetroPSXProfileFactory.Slots.Length + 1));
        }

        [Test]
        public void NestingCopiesLooseSubProfilesWithTheirValues()
        {
            var root = ScriptableObject.CreateInstance<RetroPSXPipelineProfile>();
            AssetDatabase.CreateAsset(root, Folder + "/Root.asset");
            var loose = ScriptableObject.CreateInstance<RetroFogProfile>();
            AssetDatabase.CreateAsset(loose, Folder + "/Fog.asset");
            var fog = new SerializedObject(loose);
            fog.FindProperty("density").floatValue = LooseDensity;
            fog.ApplyModifiedPropertiesWithoutUndo();
            var serialized = new SerializedObject(root);
            serialized.FindProperty("fog").objectReferenceValue = loose;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(RetroPSXProfileFactory.IsNested(root), Is.False);

            var originals = new List<Object>();
            RetroPSXProfileFactory.Nest(root, originals);

            Assert.That(RetroPSXProfileFactory.IsNested(root), Is.True);
            Assert.That(originals, Is.EqualTo(new Object[] { loose }));
            Assert.That(root.Fog, Is.Not.SameAs(loose));
            Assert.That(root.Fog.Density, Is.EqualTo(LooseDensity));
            Assert.That(AssetDatabase.GetAssetPath(root.Fog), Is.EqualTo(AssetDatabase.GetAssetPath(root)));

            RetroPSXProfileFactory.Nest(root, originals);
            Assert.That(originals, Has.Count.EqualTo(1));
        }
    }
}
