using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr
{
    public static partial class Stackr
    {
        #region Private and Protected

        private static readonly List<string> _contentPaths = new();
        private static readonly List<GameObject> _contentRoots = new();

        #endregion


        #region Main API

        /// <summary>The loaded scenes of the set (includes first). Scenes still loading are left out.</summary>
        public static void GetScenes(SceneSet set, List<Scene> result)
        {
            result.Clear();
            if (set == null) return;
            set.CollectScenes(_contentPaths);
            foreach (var path in _contentPaths)
            {
                var scene = SceneManager.GetSceneByPath(path);
                if (scene.IsValid() && scene.isLoaded) result.Add(scene);
            }
        }

        /// <summary>The root objects of every loaded scene of the set.</summary>
        public static void GetRootObjects(SceneSet set, List<GameObject> result)
        {
            result.Clear();
            var scenes = new List<Scene>();
            GetScenes(set, scenes);
            foreach (var scene in scenes)
            {
                scene.GetRootGameObjects(_contentRoots);
                result.AddRange(_contentRoots);
            }
        }

        /// <summary>The first component of type <typeparamref name="T"/> in the loaded scenes of the set, inactive objects included. Null if none.</summary>
        public static T FindInSet<T>(SceneSet set) where T : Component
        {
            var roots = new List<GameObject>();
            GetRootObjects(set, roots);
            foreach (var root in roots)
            {
                var found = root.GetComponentInChildren<T>(includeInactive: true);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Every component of type <typeparamref name="T"/> in the loaded scenes of the set, inactive objects included.</summary>
        public static void FindAllInSet<T>(SceneSet set, List<T> result) where T : Component
        {
            result.Clear();
            var roots = new List<GameObject>();
            GetRootObjects(set, roots);
            var found = new List<T>();
            foreach (var root in roots)
            {
                root.GetComponentsInChildren(includeInactive: true, found);
                result.AddRange(found);
            }
        }

        /// <summary>
        /// Moves a root object into the set's active scene (or its first loaded scene), so it unloads with the set.
        /// Returns false if no scene of the set is loaded.
        /// </summary>
        public static bool MoveToSet(GameObject target, SceneSet set)
        {
            if (target == null || set == null) return false;
            var scenes = new List<Scene>();
            GetScenes(set, scenes);
            if (scenes.Count == 0) return false;

            var active = set.ActiveScene != null ? SceneManager.GetSceneByPath(set.ActiveScene.Path) : default;
            var scene = active.IsValid() && active.isLoaded ? active : scenes[scenes.Count - 1];
            if (target.transform.parent != null) target.transform.SetParent(null, worldPositionStays: true);
            SceneManager.MoveGameObjectToScene(target, scene);
            return true;
        }

        #endregion
    }
}
