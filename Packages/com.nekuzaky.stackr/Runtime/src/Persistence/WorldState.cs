using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// What changed in the world, kept in memory while scenes stream in and out: the state of every
    /// <see cref="PersistentObject"/> whose scene was unloaded, the objects destroyed during play, and your own values by key.
    /// Reach it with <see cref="Stackr.WorldState"/>.
    /// <code>
    /// Stackr.WorldState.Set("quest.bridge", new BridgeQuest { m_step = 2 });
    /// if (Stackr.WorldState.TryGet&lt;BridgeQuest&gt;("quest.bridge", out var quest)) Debug.Log(quest.m_step);
    /// </code>
    /// </summary>
    public sealed class WorldState
    {
        #region Public

        /// <summary>The number of values stored with <see cref="Set(string, string)"/>.</summary>
        public int Count => _values.Count;

        /// <summary>The number of persistent objects whose state is remembered.</summary>
        public int ObjectCount => _objects.Count;

        /// <summary>The number of objects remembered as destroyed.</summary>
        public int DestroyedCount => _destroyed.Count;

        /// <summary>Raised when the content changes (a value, an object's state, a destroyed object, a clear or a load).</summary>
        public event Action Changed;

        #endregion


        #region Private and Protected

        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _objects = new(StringComparer.Ordinal);
        private readonly HashSet<string> _destroyed = new(StringComparer.Ordinal);

        #endregion


        #region Main API

        /// <summary>Stores a text value under <paramref name="key"/>, replacing the previous one. A null value removes it.</summary>
        public void Set(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (value == null)
            {
                Remove(key);
                return;
            }
            _values[key] = value;
            Changed?.Invoke();
        }

        /// <summary>Stores a [Serializable] class or struct under <paramref name="key"/>, as JSON (JsonUtility).</summary>
        public void Set<T>(string key, T value) => Set(key, value == null ? null : JsonUtility.ToJson(value));

        /// <summary>The text value stored under <paramref name="key"/>, or null.</summary>
        public string Get(string key) => TryGet(key, out var value) ? value : null;

        /// <summary>The value stored under <paramref name="key"/>, or <paramref name="fallback"/> if there is none.</summary>
        public T Get<T>(string key, T fallback) => TryGet<T>(key, out var value) ? value : fallback;

        /// <summary>Finds the text value stored under <paramref name="key"/>.</summary>
        public bool TryGet(string key, out string value)
        {
            value = null;
            return !string.IsNullOrEmpty(key) && _values.TryGetValue(key, out value);
        }

        /// <summary>Reads the value stored under <paramref name="key"/> with <see cref="Set{T}(string, T)"/>.</summary>
        public bool TryGet<T>(string key, out T value)
        {
            value = default;
            if (!TryGet(key, out var json)) return false;
            try
            {
                value = JsonUtility.FromJson<T>(json);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /// <summary>True if a value is stored under <paramref name="key"/>.</summary>
        public bool Has(string key) => !string.IsNullOrEmpty(key) && _values.ContainsKey(key);

        /// <summary>Removes the value stored under <paramref name="key"/>. Returns false if there was none.</summary>
        public bool Remove(string key)
        {
            if (string.IsNullOrEmpty(key) || !_values.Remove(key)) return false;
            Changed?.Invoke();
            return true;
        }

        /// <summary>True if the object with this Scene Object Id was destroyed during play and stays destroyed.</summary>
        public bool IsDestroyed(string objectId) => !string.IsNullOrEmpty(objectId) && _destroyed.Contains(objectId);

        /// <summary>True if the state of the object with this Scene Object Id is remembered.</summary>
        public bool HasObject(string objectId) => !string.IsNullOrEmpty(objectId) && _objects.ContainsKey(objectId);

        /// <summary>Remembers the object with this Scene Object Id as destroyed: it is destroyed again each time its scene loads.</summary>
        public void MarkDestroyed(string objectId)
        {
            if (string.IsNullOrEmpty(objectId)) return;
            _objects.Remove(objectId);
            if (_destroyed.Add(objectId)) Changed?.Invoke();
        }

        /// <summary>
        /// Forgets what is remembered about the object with this Scene Object Id (its state, or that it was destroyed):
        /// it comes back as the scene has it the next time its scene loads.
        /// </summary>
        public bool Forget(string objectId)
        {
            if (string.IsNullOrEmpty(objectId)) return false;
            var removed = _objects.Remove(objectId) | _destroyed.Remove(objectId);
            if (removed) Changed?.Invoke();
            return removed;
        }

        /// <summary>Forgets everything: values, object states and destroyed objects.</summary>
        public void Clear()
        {
            _values.Clear();
            _objects.Clear();
            _destroyed.Clear();
            Changed?.Invoke();
        }

        /// <summary>Every key stored with <see cref="Set(string, string)"/>.</summary>
        public void GetKeys(List<string> result)
        {
            result.Clear();
            result.AddRange(_values.Keys);
        }

        /// <summary>The whole state as JSON, for a save file.</summary>
        public string ToJson()
        {
            var data = new WorldStateData
            {
                m_keys = new string[_values.Count],
                m_values = new string[_values.Count],
                m_objectIds = new string[_objects.Count],
                m_objectStates = new string[_objects.Count],
                m_destroyed = new string[_destroyed.Count],
            };
            var index = 0;
            foreach (var pair in _values)
            {
                data.m_keys[index] = pair.Key;
                data.m_values[index++] = pair.Value;
            }
            index = 0;
            foreach (var pair in _objects)
            {
                data.m_objectIds[index] = pair.Key;
                data.m_objectStates[index++] = pair.Value;
            }
            _destroyed.CopyTo(data.m_destroyed);
            return JsonUtility.ToJson(data);
        }

        /// <summary>Replaces the whole state with one written by <see cref="ToJson"/>. Null or empty clears it.</summary>
        public void FromJson(string json)
        {
            _values.Clear();
            _objects.Clear();
            _destroyed.Clear();
            var data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<WorldStateData>(json);
            if (data != null)
            {
                Fill(_values, data.m_keys, data.m_values);
                Fill(_objects, data.m_objectIds, data.m_objectStates);
                foreach (var id in data.m_destroyed ?? Array.Empty<string>())
                {
                    if (!string.IsNullOrEmpty(id)) _destroyed.Add(id);
                }
            }
            Changed?.Invoke();
        }

        internal void SetObject(string objectId, string state)
        {
            if (string.IsNullOrEmpty(objectId) || _destroyed.Contains(objectId)) return;
            _objects[objectId] = state;
            Changed?.Invoke();
        }

        internal bool TryGetObject(string objectId, out string state)
        {
            state = null;
            return !string.IsNullOrEmpty(objectId) && _objects.TryGetValue(objectId, out state);
        }

        #endregion


        #region Tools and Utilities

        private static void Fill(Dictionary<string, string> target, string[] keys, string[] values)
        {
            if (keys == null || values == null) return;
            var count = Mathf.Min(keys.Length, values.Length);
            for (var i = 0; i < count; i++)
            {
                if (!string.IsNullOrEmpty(keys[i]) && values[i] != null) target[keys[i]] = values[i];
            }
        }

        #endregion
    }

    [Serializable]
    internal sealed class WorldStateData
    {
        #region Public

        public string[] m_keys = Array.Empty<string>();
        public string[] m_values = Array.Empty<string>();
        public string[] m_objectIds = Array.Empty<string>();
        public string[] m_objectStates = Array.Empty<string>();
        public string[] m_destroyed = Array.Empty<string>();

        #endregion
    }

    [Serializable]
    internal sealed class ObjectRecord
    {
        #region Public

        public bool m_hasActive;
        public bool m_active;
        public bool m_hasTransform;
        public Vector3 m_position;
        public Quaternion m_rotation = Quaternion.identity;
        public Vector3 m_scale = Vector3.one;
        public string[] m_componentKeys = Array.Empty<string>();
        public string[] m_componentStates = Array.Empty<string>();

        #endregion
    }
}
