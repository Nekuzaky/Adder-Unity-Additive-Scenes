using UnityEditor;
using UnityEngine;

namespace Nekuzaky.Strata.Editor
{
    /// <summary>
    /// Scene Set inspector: the scenes, what is wrong with them in plain words, and buttons to open the set in
    /// the editor or load it in Play Mode.
    /// </summary>
    [CustomEditor(typeof(SceneSet))]
    internal sealed class SceneSetEditor : UnityEditor.Editor
    {
        #region Unity API

        public override void OnInspectorGUI()
        {
            var set = (SceneSet)target;
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script");
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(6f);
            DrawProblems(set);
            EditorGUILayout.Space(4f);
            if (Application.isPlaying) DrawPlayModeButtons(set);
            else DrawEditModeButtons(set);
        }

        #endregion


        #region Tools and Utilities

        private static void DrawProblems(SceneSet set)
        {
            foreach (var problem in SceneSetTools.Validate(set)) EditorGUILayout.HelpBox(problem, MessageType.Warning);

            var missing = SceneSetTools.MissingFromBuild(set);
            if (missing.Count == 0) return;

            EditorGUILayout.HelpBox($"{missing.Count} scene(s) are not in the build's scene list. They load in the editor, but not in a player.", MessageType.Info);
            if (GUILayout.Button("Add Them To The Build")) SceneSetTools.AddToBuild(missing);
        }

        private static void DrawEditModeButtons(SceneSet set)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Open", "Close the open scenes and open this set."))) SceneSetTools.Open(set, additive: false);
                if (GUILayout.Button(new GUIContent("Open Additive", "Open this set next to the scenes already open."))) SceneSetTools.Open(set, additive: true);
                using (new EditorGUI.DisabledScope(!SceneSetTools.IsOpen(set)))
                {
                    if (GUILayout.Button("Close")) SceneSetTools.Close(set);
                }
            }
        }

        private static void DrawPlayModeButtons(SceneSet set)
        {
            var loaded = Strata.IsLoaded(set);
            EditorGUILayout.LabelField("Strata", loaded ? "Loaded" : "Not loaded", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Load")) Strata.Load(set);
                if (GUILayout.Button("Switch To")) Strata.SwitchTo(set);
                using (new EditorGUI.DisabledScope(!loaded))
                {
                    if (GUILayout.Button("Unload")) Strata.Unload(set);
                }
            }
        }

        #endregion
    }
}
