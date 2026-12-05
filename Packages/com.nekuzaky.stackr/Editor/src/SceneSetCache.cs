using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.Editor
{
    [InitializeOnLoad]
    internal static class SceneSetCache
    {
        #region Public

        public static IReadOnlyList<SceneSet> Sets
        {
            get
            {
                if (_sets == null || _sets.Exists(set => set == null)) _sets = SceneSetTools.FindAll();
                return _sets;
            }
        }

        #endregion


        #region Private and Protected

        private static readonly Dictionary<SceneSet, SetOpenState> _states = new();
        private static readonly Dictionary<SceneSet, bool> _closable = new();
        private static List<SceneSet> _sets;
        private static List<SceneSet> _openSets;

        #endregion


        #region Unity API

        static SceneSetCache()
        {
            EditorApplication.projectChanged += InvalidateAssets;
            EditorApplication.playModeStateChanged += _ => InvalidateStates();
            EditorSceneManager.sceneOpened += (_, _) => InvalidateStates();
            EditorSceneManager.sceneClosed += _ => InvalidateStates();
            EditorSceneManager.newSceneCreated += (_, _, _) => InvalidateStates();
            EditorSceneManager.sceneSaved += _ => InvalidateStates();
            Undo.undoRedoPerformed += InvalidateStates;
            ObjectChangeEvents.changesPublished += OnChanges;
        }

        #endregion


        #region Main API

        public static SetOpenState State(SceneSet set)
        {
            if (set == null) return SetOpenState.Closed;
            if (!_states.TryGetValue(set, out var state)) _states[set] = state = SceneSetTools.OpenState(set);
            return state;
        }

        public static bool CanClose(SceneSet set)
        {
            if (State(set) == SetOpenState.Closed || SceneManager.sceneCount <= 1) return false;
            if (_closable.TryGetValue(set, out var closable)) return closable;

            if (_openSets == null)
            {
                _openSets = new List<SceneSet>();
                foreach (var other in Sets)
                {
                    if (State(other) == SetOpenState.Open) _openSets.Add(other);
                }
            }
            return _closable[set] = SceneSetTools.ScenesToClose(set, _openSets).Count > 0;
        }

        public static void InvalidateStates()
        {
            _states.Clear();
            _closable.Clear();
            _openSets = null;
        }

        public static void InvalidateAssets()
        {
            _sets = null;
            InvalidateStates();
        }

        #endregion


        #region Tools and Utilities

        private static void OnChanges(ref ObjectChangeEventStream stream)
        {
            for (var i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.ChangeAssetObjectProperties) continue;
                stream.GetChangeAssetObjectPropertiesEvent(i, out var change);
                if (AssetDatabase.GetMainAssetTypeAtPath(AssetDatabase.GUIDToAssetPath(change.guid)) == typeof(SceneSet)) InvalidateStates();
            }
        }

        #endregion
    }

    internal sealed class SceneSetCachePostprocessor : AssetPostprocessor
    {
        #region Unity API

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (Touches(imported) || Touches(deleted) || Touches(moved)) SceneSetCache.InvalidateAssets();
        }

        #endregion


        #region Tools and Utilities

        private static bool Touches(string[] paths)
        {
            foreach (var path in paths)
            {
                if (path.EndsWith(".asset") || path.EndsWith(".unity")) return true;
            }
            return false;
        }

        #endregion
    }
}
