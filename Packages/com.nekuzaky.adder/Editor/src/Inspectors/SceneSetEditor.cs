using UnityEditor;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// Scene Set inspector: the scenes, the active scene as a menu, checks in plain words with their fixes, the
    /// scenes shared with other sets, and buttons to open the set or load it in Play Mode.
    /// </summary>
    [CustomEditor(typeof(SceneSet))]
    internal sealed class SceneSetEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var root = Ui.Box("ad-inspector");
            Glyphs.Style(root);
            root.Add(InspectorKit.Card("SceneSet", "Scene Set", "Scenes loaded and unloaded together, additively. Shared scenes are loaded once.", AdderLinks.SceneSets));
            root.Add(new SceneSetPanel(serializedObject, withActions: true).Root);

            var studio = Ui.TextButton(Glyphs.Logo, "Open In Adder Studio", () => StudioWindow.Open((SceneSet)target));
            studio.style.marginTop = 8f;
            root.Add(studio);
            return root;
        }

        #endregion
    }
}
