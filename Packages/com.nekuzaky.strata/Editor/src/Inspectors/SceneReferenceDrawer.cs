using UnityEditor;
using UnityEngine;

namespace Nekuzaky.Strata.Editor
{
    /// <summary>
    /// Shows a <see cref="SceneReference"/> as a scene asset field, with a button that adds the scene to the
    /// build when it is missing.
    /// </summary>
    [CustomPropertyDrawer(typeof(SceneReference))]
    internal sealed class SceneReferenceDrawer : PropertyDrawer
    {
        #region Private and Protected

        private const float ButtonWidth = 46f;
        private static readonly GUIContent _addContent = new("Build", "This scene is not in the build's scene list: players cannot load it. Click to add it.");

        #endregion


        #region Unity API

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var guid = property.FindPropertyRelative("_guid");
            var path = property.FindPropertyRelative("_path");

            var assetPath = string.IsNullOrEmpty(guid.stringValue) ? path.stringValue : AssetDatabase.GUIDToAssetPath(guid.stringValue);
            var scene = string.IsNullOrEmpty(assetPath) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(assetPath);
            var missing = scene != null && !SceneSetTools.IsInBuild(assetPath);

            using var scope = new EditorGUI.PropertyScope(position, label, property);
            var field = missing ? new Rect(position.x, position.y, position.width - ButtonWidth - 2f, position.height) : position;

            EditorGUI.BeginChangeCheck();
            var picked = EditorGUI.ObjectField(field, scope.content, scene, typeof(SceneAsset), allowSceneObjects: false) as SceneAsset;
            if (EditorGUI.EndChangeCheck()) Assign(guid, path, picked);

            if (!missing) return;
            var button = new Rect(field.xMax + 2f, position.y, ButtonWidth, position.height);
            if (GUI.Button(button, _addContent, EditorStyles.miniButton)) SceneSetTools.AddToBuild(new[] { assetPath });
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        #endregion


        #region Tools and Utilities

        private static void Assign(SerializedProperty guid, SerializedProperty path, SceneAsset scene)
        {
            var assetPath = scene != null ? AssetDatabase.GetAssetPath(scene) : string.Empty;
            path.stringValue = assetPath;
            guid.stringValue = scene != null ? AssetDatabase.AssetPathToGUID(assetPath) : string.Empty;
        }

        #endregion
    }
}
