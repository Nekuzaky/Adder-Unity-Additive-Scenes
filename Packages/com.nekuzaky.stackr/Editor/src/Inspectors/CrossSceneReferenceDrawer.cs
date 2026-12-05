using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Nekuzaky.Stackr.Editor
{
    [CustomPropertyDrawer(typeof(CrossSceneReference), useForChildren: true)]
    internal sealed class CrossSceneReferenceDrawer : PropertyDrawer
    {
        #region Private and Protected

        private static readonly Dictionary<string, SceneObjectId> _unregistered = new();

        #endregion


        #region Unity API

        [InitializeOnLoadMethod]
        private static void Watch() => EditorApplication.hierarchyChanged += _unregistered.Clear;

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var id = property.FindPropertyRelative("_id");
            var scene = property.FindPropertyRelative("_scenePath");
            var type = TargetType();

            var root = new VisualElement();
            Glyphs.Style(root);
            var row = Ui.Box("ad-field-row");
            var field = new ObjectField(property.displayName) { objectType = type, allowSceneObjects = true };
            field.AddToClassList(BaseField<Object>.alignedFieldUssClassName);
            row.Add(field);
            var open = Ui.TextButton(Glyphs.Open, "Open", null, "ad-button--small");
            open.tooltip = "Open the target's scene next to the open scenes.";
            open.clicked += () => EditorSceneManager.OpenScene(scene.stringValue, OpenSceneMode.Additive);
            row.Add(open);
            root.Add(row);
            var status = Ui.Help(string.Empty);
            root.Add(status);

            var updating = false;
            field.RegisterValueChangedCallback(change =>
            {
                if (updating) return;
                Assign(property, id, scene, change.newValue);
            });

            void Update()
            {
                try
                {
                    if (property.serializedObject.targetObject == null) return;
                    updating = true;
                    var target = Resolve(id.stringValue, scene.stringValue, type);
                    if (field.value != target) field.SetValueWithoutNotify(target);
                    var waiting = target == null && !string.IsNullOrEmpty(id.stringValue);
                    var sceneName = System.IO.Path.GetFileNameWithoutExtension(scene.stringValue);
                    var sceneOpen = SceneManager.GetSceneByPath(scene.stringValue).isLoaded;
                    if (waiting) status.text = sceneOpen ? $"Not found in {sceneName}: was the target or its Scene Object Id removed?" : $"In {sceneName}, which is not open.";
                    else if (target != null && !SceneObjects.TryGet(id.stringValue, out _)) status.text = "The target is inactive or disabled: the reference resolves once it is enabled.";
                    else status.text = target != null && IsOtherScene(property, target) ? $"In {sceneName} (another scene)." : string.Empty;
                    Ui.Show(status, status.text.Length > 0);
                    Ui.Show(open, waiting && !sceneOpen && !string.IsNullOrEmpty(scene.stringValue) && !Application.isPlaying);
                }
                catch (InvalidOperationException)
                {
                }
                catch (NullReferenceException)
                {
                }
                finally
                {
                    updating = false;
                }
            }

            Update();
            root.schedule.Execute(Update).Every(400);
            return root;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var id = property.FindPropertyRelative("_id");
            var scene = property.FindPropertyRelative("_scenePath");
            var type = TargetType();
            using var scope = new EditorGUI.PropertyScope(position, label, property);
            EditorGUI.BeginChangeCheck();
            var picked = EditorGUI.ObjectField(position, scope.content, Resolve(id.stringValue, scene.stringValue, type), type, allowSceneObjects: true);
            if (EditorGUI.EndChangeCheck()) Assign(property, id, scene, picked);
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        #endregion


        #region Main API

        internal static GameObject FindTarget(string id, string scenePath)
        {
            var registered = SceneObjects.Find(id);
            if (registered != null || string.IsNullOrEmpty(id)) return registered;

            if (_unregistered.TryGetValue(id, out var cached))
            {
                if (ReferenceEquals(cached, null)) return null;
                if (cached != null && cached.Id == id) return cached.gameObject;
            }

            var found = FindInScene(SceneManager.GetSceneByPath(scenePath ?? string.Empty), id);
            for (var i = 0; ReferenceEquals(found, null) && i < SceneManager.sceneCount; i++) found = FindInScene(SceneManager.GetSceneAt(i), id);
            _unregistered[id] = found;
            return ReferenceEquals(found, null) ? null : found.gameObject;
        }

        #endregion


        #region Tools and Utilities

        private static SceneObjectId FindInScene(Scene scene, string id)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var candidate in root.GetComponentsInChildren<SceneObjectId>(includeInactive: true))
                {
                    if (candidate.Id == id) return candidate;
                }
            }
            return null;
        }

        private Type TargetType()
        {
            var type = fieldInfo.FieldType;
            if (type.IsArray) type = type.GetElementType();
            else if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)) type = type.GetGenericArguments()[0];

            for (var current = type; current != null && current != typeof(object); current = current.BaseType)
            {
                if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(CrossSceneReference<>)) return current.GetGenericArguments()[0];
            }
            return typeof(GameObject);
        }

        private static Object Resolve(string id, string scenePath, Type type)
        {
            var target = FindTarget(id, scenePath);
            if (target == null) return null;
            return type == typeof(GameObject) ? target : target.GetComponent(type);
        }

        private static bool IsOtherScene(SerializedProperty property, Object target)
        {
            var owner = property.serializedObject.targetObject as Component;
            var gameObject = target is Component component ? component.gameObject : target as GameObject;
            return owner != null && gameObject != null && owner.gameObject.scene != gameObject.scene;
        }

        private static void Assign(SerializedProperty property, SerializedProperty id, SerializedProperty scene, Object value)
        {
            var gameObject = value is Component component ? component.gameObject : value as GameObject;
            if (gameObject == null)
            {
                id.stringValue = string.Empty;
                scene.stringValue = string.Empty;
                property.serializedObject.ApplyModifiedProperties();
                return;
            }
            if (EditorUtility.IsPersistent(gameObject))
            {
                Debug.LogWarning("[Stackr] A cross-scene reference points to an object in a scene, not to a prefab or an asset.");
                return;
            }
            if (string.IsNullOrEmpty(gameObject.scene.path))
            {
                Debug.LogWarning($"[Stackr] Save the scene of {gameObject.name} first: a cross-scene reference remembers which scene its target is in.");
                return;
            }

            var sceneObject = gameObject.GetComponent<SceneObjectId>();
            if (sceneObject == null)
            {
                sceneObject = Undo.AddComponent<SceneObjectId>(gameObject);
                EditorSceneManager.MarkSceneDirty(gameObject.scene);
            }
            id.stringValue = sceneObject.Id;
            scene.stringValue = gameObject.scene.path;
            property.serializedObject.ApplyModifiedProperties();
        }

        #endregion
    }
}
