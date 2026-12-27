using System.IO;
using IronCaravan.Runtime;
using IronCaravan.Runtime.Data;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IronCaravan.Tests
{
    public sealed class ProjectStructureTests
    {
        private const string Root = "Assets/_Project/";

        [TestCase("Passenger"), TestCase("Cargo"), TestCase("Armored")]
        public void WagonsAreVariantsOfTheBase(string kind)
        {
            var wagon = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Wagons/Wagon_" + kind + ".prefab");
            var wagonBase = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Wagons/Wagon_Base.prefab");
            Assert.That(wagon, Is.Not.Null);
            Assert.That(PrefabUtility.GetPrefabAssetType(wagon), Is.EqualTo(PrefabAssetType.Variant));
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(wagon), Is.EqualTo(wagonBase));
            Assert.That(wagon.GetComponent<WagonView>(), Is.Not.Null);
        }

        [Test]
        public void ScenesAreInTheBuild()
        {
            var scenes = EditorBuildSettings.scenes;
            Assert.That(scenes.Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(scenes[0].path, Does.EndWith("Boot.unity"));
            Assert.That(scenes[1].path, Does.EndWith("World.unity"));
            Assert.That(scenes[2].path, Does.EndWith("Station.unity"));
        }

        [TestCase("Collections"), TestCase("Simulation")]
        public void CoreAssembliesHaveNoEngineReferences(string name) =>
            Assert.That(File.ReadAllText(Root + "Scripts/" + name + "/Game." + name + ".asmdef"), Does.Contain("\"noEngineReferences\": true"));

        [TestCase("Art"), TestCase("Audio"), TestCase("Data"), TestCase("Prefabs/Wagons"), TestCase("Scenes"), TestCase("Scripts/Editor"), TestCase("Tests/PlayMode")]
        public void FoldersExist(string folder) => Assert.That(AssetDatabase.IsValidFolder(Root + folder));

        [Test]
        public void GameConfigIsCompleteAndMatchesTheAssets()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(Root + "Data/GameConfig.asset");
            var content = config.BuildContent();
            Assert.That(content.Stations.Length, Is.EqualTo(8));
            Assert.That(content.Chapters.Length, Is.EqualTo(5));
            Assert.That(content.Parts.Length, Is.EqualTo(3));
            foreach (var clip in new[] { config.Sounds.Engine, config.Sounds.Wind, config.Sounds.Whistle, config.Sounds.Shot, config.Sounds.Coal, config.Sounds.Bell })
                Assert.That(clip, Is.Not.Null);
        }

        [Test]
        public void EditorSettingsAreGitFriendly()
        {
            Assert.That(EditorSettings.serializationMode, Is.EqualTo(SerializationMode.ForceText));
            Assert.That(VersionControlSettings.mode, Is.EqualTo("Visible Meta Files"));
        }
    }
}
