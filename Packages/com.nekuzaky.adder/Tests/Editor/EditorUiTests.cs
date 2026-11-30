using System.Reflection;
using Nekuzaky.Adder.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Tests
{
    public sealed class EditorUiTests : Fixture
    {
        #region Main API

        [Test]
        public void EveryGlyph_ImportsAsAVectorImage()
        {
            foreach (var field in typeof(Glyphs).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.IsLiteral) continue;
                var name = (string)field.GetValue(null);
                Assert.IsNotNull(Glyphs.Get(name), $"Glyph {field.Name} ({name}.svg) is missing or not imported as a vector image.");
            }
            Assert.IsNotNull(Glyphs.StyleSheet, "Adder.uss");
        }

        [TestCase("Adder")]
        [TestCase("SceneSet")]
        [TestCase("SceneSetLoader")]
        [TestCase("StreamingZone")]
        [TestCase("StreamingSource")]
        [TestCase("LoadingProgress")]
        [TestCase("LoadingScreen")]
        public void ComponentIcon_Exists(string name)
        {
            var icon = Glyphs.AssetIcon(name);

            Assert.IsNotNull(icon);
            Assert.AreEqual(64, icon.width);
        }

        [TestCase(typeof(SceneSetLoader))]
        [TestCase(typeof(StreamingZone))]
        [TestCase(typeof(StreamingSource))]
        [TestCase(typeof(LoadingProgress))]
        [TestCase(typeof(LoadingScreen))]
        public void ComponentScript_HasItsIcon(System.Type type)
        {
            var host = Track(new GameObject("Host"));
            var script = MonoScript.FromMonoBehaviour((MonoBehaviour)host.AddComponent(type));

            Assert.IsNotNull(EditorGUIUtility.GetIconForObject(script), $"{type.Name} has no icon.");
        }

        [TestCase(typeof(SceneSetLoader))]
        [TestCase(typeof(StreamingZone))]
        [TestCase(typeof(StreamingSource))]
        [TestCase(typeof(LoadingProgress))]
        public void ComponentInspector_BuildsWithItsCard(System.Type type)
        {
            var host = Track(new GameObject("Host"));
            var component = host.AddComponent(type);
            var editor = UnityEditor.Editor.CreateEditor(component);
            try
            {
                var root = editor.CreateInspectorGUI();

                Assert.IsNotNull(root, $"{type.Name} has no UI Toolkit inspector.");
                Assert.IsNotNull(root.Q(className: "ad-card"));
            }
            finally
            {
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void SceneSetInspector_ShowsChecks()
        {
            var set = Set("Level", "Assets/Missing/Level.unity");
            var editor = UnityEditor.Editor.CreateEditor(set);
            try
            {
                var root = editor.CreateInspectorGUI();

                Assert.IsNotNull(root.Q(className: "ad-problem"), "A scene that does not exist is reported.");
            }
            finally
            {
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void Studio_OpensEveryTab()
        {
            var window = StudioWindow.Open();
            try
            {
                for (var tab = StudioWindow.SetsTab; tab <= StudioWindow.AuditTab; tab++) window.ShowTab(tab);

                Assert.IsNotNull(window.rootVisualElement.Q(className: "ad-header"));
                Assert.AreEqual(4, window.rootVisualElement.Query(className: "ad-tab").ToList().Count);
            }
            finally
            {
                window.Close();
            }
        }

        #endregion
    }
}
