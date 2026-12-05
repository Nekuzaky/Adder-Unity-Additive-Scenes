using UnityEditor;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    [CustomEditor(typeof(SceneSet))]
    internal sealed class SceneSetEditor : UnityEditor.Editor
    {
        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var root = Ui.Box("ad-inspector");
            Glyphs.Style(root);
            root.Add(InspectorKit.Card("SceneSet", "Scene Set", "Scenes loaded and unloaded together, additively. Shared scenes are loaded once.", StackrLinks.SceneSets));
            root.Add(new SceneSetPanel(serializedObject, withActions: true).Root);

            var studio = Ui.TextButton(Glyphs.Logo, "Open In Stackr Studio", () => StudioWindow.Open((SceneSet)target));
            studio.style.marginTop = 8f;
            root.Add(studio);
            return root;
        }

        #endregion
    }
}
