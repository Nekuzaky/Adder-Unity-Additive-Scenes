using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    [CustomPropertyDrawer(typeof(SceneReference))]
    internal sealed class SceneReferenceDrawer : PropertyDrawer
    {
        #region Private and Protected

        private const float ButtonWidth = 46f;
        private static readonly GUIContent _addContent = new("Build", "This scene is not in the build's scene list: players cannot load it. Click to add it.");

        #endregion


        #region Unity API

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var guid = property.FindPropertyRelative("_guid");
            var path = property.FindPropertyRelative("_path");

            var row = Ui.Box("ad-field-row");
            Glyphs.Style(row);
            var element = IsListElement(property);
            var field = new ObjectField(element ? null : property.displayName) { objectType = typeof(SceneAsset), allowSceneObjects = false };
            if (!element) field.AddToClassList(BaseField<Object>.alignedFieldUssClassName);
            field.SetValueWithoutNotify(Load(guid.stringValue, path.stringValue));
            field.RegisterValueChangedCallback(change =>
            {
                Assign(guid, path, change.newValue as SceneAsset);
                property.serializedObject.ApplyModifiedProperties();
            });
            row.Add(field);

            var build = Ui.TextButton(Glyphs.Build, "Build", null, "ad-button--small", "ad-button--warn");
            build.tooltip = _addContent.tooltip;
            build.clicked += () => SceneSetTools.AddToBuild(new[] { CurrentPath(guid, path) });
            row.Add(build);

            var state = Ui.Chip(string.Empty, null);
            row.Add(state);

            void Update()
            {
                string current;
                bool mixed;
                try
                {
                    if (guid.serializedObject.targetObject == null) return;
                    mixed = IsMixed(guid, path);
                    current = CurrentPath(guid, path);
                }
                catch (System.InvalidOperationException)
                {
                    return;
                }
                catch (System.NullReferenceException)
                {
                    return;
                }
                var asset = mixed || string.IsNullOrEmpty(current) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(current);
                if (field.value != asset) field.SetValueWithoutNotify(asset);
                field.showMixedValue = mixed;
                var exists = asset != null;
                Ui.Show(build, exists && !SceneSetTools.IsInBuild(current));
                Ui.Show(state, Application.isPlaying && exists);
                if (!Application.isPlaying || !exists) return;
                var sceneState = Stackr.GetState(current);
                state.text = sceneState.ToString();
                state.EnableInClassList("ad-chip--good", sceneState == SceneState.Loaded);
                state.EnableInClassList("ad-chip--warn", sceneState == SceneState.Loading || sceneState == SceneState.Unloading);
            }

            Update();
            row.TrackPropertyValue(guid, _ => Update());
            row.TrackPropertyValue(path, _ => Update());
            row.schedule.Execute(Update).Every(300);
            return row;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var guid = property.FindPropertyRelative("_guid");
            var path = property.FindPropertyRelative("_path");
            var assetPath = CurrentPath(guid, path);
            var scene = string.IsNullOrEmpty(assetPath) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(assetPath);
            var mixed = IsMixed(guid, path);
            var missing = !mixed && scene != null && !SceneSetTools.IsInBuild(assetPath);

            if (IsListElement(property)) label = new GUIContent($"Scene {Index(property)}", label.tooltip);
            using var scope = new EditorGUI.PropertyScope(position, label, property);
            var rect = missing ? new Rect(position.x, position.y, position.width - ButtonWidth - 2f, position.height) : position;

            var showMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            var picked = EditorGUI.ObjectField(rect, scope.content, scene, typeof(SceneAsset), allowSceneObjects: false) as SceneAsset;
            if (EditorGUI.EndChangeCheck()) Assign(guid, path, picked);
            EditorGUI.showMixedValue = showMixed;

            if (!missing) return;
            var button = new Rect(rect.xMax + 2f, position.y, ButtonWidth, position.height);
            if (GUI.Button(button, _addContent, EditorStyles.miniButton)) SceneSetTools.AddToBuild(new[] { assetPath });
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        #endregion


        #region Tools and Utilities

        private static bool IsListElement(SerializedProperty property) => property.propertyPath.EndsWith("]");

        private static string Index(SerializedProperty property)
        {
            var path = property.propertyPath;
            var start = path.LastIndexOf('[') + 1;
            return path.Substring(start, path.Length - start - 1);
        }

        private static bool IsMixed(SerializedProperty guid, SerializedProperty path) =>
            guid.hasMultipleDifferentValues || path.hasMultipleDifferentValues;

        private static string CurrentPath(SerializedProperty guid, SerializedProperty path) =>
            string.IsNullOrEmpty(guid.stringValue) ? path.stringValue : AssetDatabase.GUIDToAssetPath(guid.stringValue) is { Length: > 0 } resolved ? resolved : path.stringValue;

        private static SceneAsset Load(string guid, string path)
        {
            var assetPath = string.IsNullOrEmpty(guid) ? path : AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(assetPath) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(assetPath);
        }

        private static void Assign(SerializedProperty guid, SerializedProperty path, SceneAsset scene)
        {
            var assetPath = scene != null ? AssetDatabase.GetAssetPath(scene) : string.Empty;
            path.stringValue = assetPath;
            guid.stringValue = scene != null ? AssetDatabase.AssetPathToGUID(assetPath) : string.Empty;
        }

        #endregion
    }
}
