using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr
{
    internal static class WorldPersistence
    {
        #region Public

        public static WorldState State => _state ??= new WorldState();

        #endregion


        #region Private and Protected

        private static WorldState _state;
        private static bool _quitting;
        private static readonly HashSet<string> _closing = new(StringComparer.Ordinal);
        private static readonly List<PersistentObject> _found = new();
        private static readonly List<PersistentObject> _children = new();
        private static readonly List<GameObject> _roots = new();
        private static readonly List<IPersistentState> _states = new();
        private static readonly List<string> _keys = new();
        private static readonly List<string> _values = new();

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _state = null;
            _quitting = false;
            _closing.Clear();
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
            SceneManager.sceneLoaded -= OnUnitySceneLoaded;
            SceneManager.sceneLoaded += OnUnitySceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Hook()
        {
            Stackr.SceneUnloading -= OnSceneUnloading;
            Stackr.SceneUnloading += OnSceneUnloading;
            Stackr.SceneUnloaded -= OnSceneUnloaded;
            Stackr.SceneUnloaded += OnSceneUnloaded;
        }

        #endregion


        #region Main API

        public static void OnSceneUnloading(string path)
        {
            if (!Application.isPlaying) return;
            var scene = SceneManager.GetSceneByPath(path);
            if (!scene.IsValid() || !scene.isLoaded) return;
            _closing.Add(path);
            CaptureScene(scene);
        }

        public static void OnSceneUnloaded(string path) => _closing.Remove(path);

        public static void CaptureScene(Scene scene)
        {
            foreach (var persistent in Collect(scene)) Capture(persistent);
        }

        public static void RestoreScene(Scene scene, bool force)
        {
            foreach (var persistent in Collect(scene))
            {
                if (persistent != null && (force || !persistent.Restored)) Restore(persistent);
            }
        }

        public static void CaptureLoadedScenes()
        {
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded) CaptureScene(scene);
            }
        }

        public static void RestoreLoadedScenes()
        {
            if (!Application.isPlaying) return;
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded) RestoreScene(scene, force: true);
            }
        }

        public static void Capture(PersistentObject persistent)
        {
            if (persistent == null || persistent.Discarding) return;
            var id = persistent.Id;
            if (string.IsNullOrEmpty(id) || State.IsDestroyed(id)) return;

            var record = new ObjectRecord();
            if (persistent.m_saveActive)
            {
                record.m_hasActive = true;
                record.m_active = persistent.gameObject.activeSelf;
            }
            if (persistent.m_saveTransform)
            {
                var transform = persistent.transform;
                record.m_hasTransform = true;
                record.m_position = transform.localPosition;
                record.m_rotation = transform.localRotation;
                record.m_scale = transform.localScale;
            }
            if (persistent.m_saveComponents)
            {
                var pending = persistent.PendingComponents;
                if (pending != null)
                {
                    record.m_componentKeys = pending.m_componentKeys;
                    record.m_componentStates = pending.m_componentStates;
                }
                else CaptureComponents(persistent, record);
            }
            State.SetObject(id, JsonUtility.ToJson(record));
        }

        public static void Restore(PersistentObject persistent)
        {
            persistent.Restored = true;
            var id = persistent.Id;
            if (string.IsNullOrEmpty(id)) return;

            if (State.IsDestroyed(id))
            {
                if (persistent.m_rememberDestroyed) Discard(persistent);
                return;
            }
            if (!State.TryGetObject(id, out var json)) return;
            ObjectRecord record;
            try
            {
                record = JsonUtility.FromJson<ObjectRecord>(json);
            }
            catch (ArgumentException)
            {
                return;
            }
            if (record == null) return;

            if (persistent.m_saveTransform && record.m_hasTransform)
            {
                var transform = persistent.transform;
                transform.localPosition = record.m_position;
                transform.localRotation = record.m_rotation;
                transform.localScale = record.m_scale;
            }
            persistent.PendingComponents = persistent.m_saveComponents && record.m_componentKeys != null && record.m_componentKeys.Length > 0 ? record : null;
            if (persistent.Started) RestoreComponents(persistent);
            if (persistent.m_saveActive && record.m_hasActive && persistent.gameObject.activeSelf != record.m_active) persistent.gameObject.SetActive(record.m_active);
        }

        public static void RestoreComponents(PersistentObject persistent)
        {
            var record = persistent.PendingComponents;
            if (record == null) return;
            persistent.PendingComponents = null;

            persistent.GetComponents(_states);
            var count = Mathf.Min(record.m_componentKeys.Length, record.m_componentStates?.Length ?? 0);
            for (var i = 0; i < _states.Count; i++)
            {
                var key = Key(_states, i);
                for (var k = 0; k < count; k++)
                {
                    if (record.m_componentKeys[k] != key) continue;
                    try
                    {
                        _states[i].RestoreState(record.m_componentStates[k]);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception, _states[i] as UnityEngine.Object);
                    }
                    break;
                }
            }
            _states.Clear();
        }

        public static void OnDestroyed(PersistentObject persistent)
        {
            if (persistent.Discarding || _quitting || !Application.isPlaying) return;
            var scene = persistent.gameObject.scene;
            if (_closing.Contains(scene.path)) return;
            HandleDestroyed(persistent, !scene.isLoaded);
        }

        public static void HandleDestroyed(PersistentObject persistent, bool sceneClosing)
        {
            if (sceneClosing) Capture(persistent);
            else if (persistent.m_rememberDestroyed) State.MarkDestroyed(persistent.Id);
        }

        public static void Reset()
        {
            _state = null;
            _closing.Clear();
        }

        #endregion


        #region Tools and Utilities

        private static void OnQuitting() => _quitting = true;

        private static void OnUnitySceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _closing.Remove(scene.path);
            if (!Application.isPlaying) return;
            RestoreScene(scene, force: false);
        }

        private static PersistentObject[] Collect(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return Array.Empty<PersistentObject>();
            scene.GetRootGameObjects(_roots);
            foreach (var root in _roots)
            {
                root.GetComponentsInChildren(true, _children);
                _found.AddRange(_children);
            }
            var found = _found.ToArray();
            _found.Clear();
            _children.Clear();
            _roots.Clear();
            return found;
        }

        private static void CaptureComponents(PersistentObject persistent, ObjectRecord record)
        {
            persistent.GetComponents(_states);
            for (var i = 0; i < _states.Count; i++)
            {
                string state;
                try
                {
                    state = _states[i].CaptureState();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, _states[i] as UnityEngine.Object);
                    continue;
                }
                if (state == null) continue;
                _keys.Add(Key(_states, i));
                _values.Add(state);
            }
            record.m_componentKeys = _keys.ToArray();
            record.m_componentStates = _values.ToArray();
            _keys.Clear();
            _values.Clear();
            _states.Clear();
        }

        private static string Key(List<IPersistentState> states, int index)
        {
            var type = states[index].GetType();
            var rank = 0;
            for (var i = 0; i < index; i++)
            {
                if (states[i].GetType() == type) rank++;
            }
            return rank == 0 ? type.FullName : type.FullName + "#" + rank;
        }

        private static void Discard(PersistentObject persistent)
        {
            persistent.Discarding = true;
            var gameObject = persistent.gameObject;
            gameObject.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(gameObject);
            else UnityEngine.Object.DestroyImmediate(gameObject);
        }

        #endregion
    }
}
