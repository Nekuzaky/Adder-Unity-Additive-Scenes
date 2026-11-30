using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// A cross-scene reference as an object field that accepts objects from any open scene. Assigning one adds a
    /// Scene Object Id to it if needed. While the target's scene is closed, the field says where it is and opens it.
    /// </summary>
    [CustomPropertyDrawer(typeof(CrossSceneReference), useForChildren: true)]
    internal sealed class CrossSceneReferenceDrawer : PropertyDrawer
    {
        #region Unity API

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
                    var target = Resolve(id.stringValue, type);
                    if (field.value != target) field.SetValueWithoutNotify(target);
                    var waiting = target == null && !string.IsNullOrEmpty(id.stringValue);
                    var sceneName = System.IO.Path.GetFileNameWithoutExtension(scene.stringValue);
                    status.text = waiting ? $"In {sceneName}, which is not open." : target != null && IsOtherScene(property, target) ? $"In {sceneName} (another scene)." : string.Empty;
                    Ui.Show(status, status.text.Length > 0);
                    Ui.Show(open, waiting && !string.IsNullOrEmpty(scene.stringValue) && !Application.isPlaying);
                }
                catch (InvalidOperationException)
                {
                    // The element was removed from its list.
                }
                catch (NullReferenceException)
                {
                    // The inspected object is gone.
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
            var picked = EditorGUI.ObjectField(position, scope.content, Resolve(id.stringValue, type), type, allowSceneObjects: true);
            if (EditorGUI.EndChangeCheck()) Assign(property, id, scene, picked);
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        #endregion


        #region Tools and Utilities

        /// <summary>The T of CrossSceneReference&lt;T&gt; (also inside arrays and lists), GameObject for the plain type.</summary>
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

        private static Object Resolve(string id, Type type)
        {
            var target = SceneObjects.Find(id);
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
                Debug.LogWarning("[Adder] A cross-scene reference points to an object in a scene, not to a prefab or an asset.");
                return;
            }
            if (string.IsNullOrEmpty(gameObject.scene.path))
            {
                Debug.LogWarning($"[Adder] Save the scene of {gameObject.name} first: a cross-scene reference remembers which scene its target is in.");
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
