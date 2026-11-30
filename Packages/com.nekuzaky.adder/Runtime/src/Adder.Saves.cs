using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nekuzaky.Adder
{
    /// <summary>Which sets and scenes are loaded, to write in a save file and restore later.</summary>
    [Serializable]
    public sealed class AdderState
    {
        #region Public

        /// <summary>Ids of the loaded sets (<see cref="SceneSet.Id"/>).</summary>
        public string[] m_sets = Array.Empty<string>();

        /// <summary>Paths of the single scenes loaded with <see cref="Adder.LoadScene"/>.</summary>
        public string[] m_scenes = Array.Empty<string>();

        #endregion


        #region Main API

        /// <summary>The state as JSON, for a save file.</summary>
        public string ToJson() => JsonUtility.ToJson(this);

        /// <summary>Reads a state written by <see cref="ToJson"/>.</summary>
        public static AdderState FromJson(string json) => string.IsNullOrEmpty(json) ? new AdderState() : JsonUtility.FromJson<AdderState>(json);

        #endregion
    }

    public static partial class Adder
    {
        #region Main API

        /// <summary>
        /// Captures the loaded sets and scenes, for a save file. Persistent sets are left out unless
        /// <paramref name="includePersistent"/>: they are loaded at start anyway.
        /// </summary>
        public static AdderState CaptureState(bool includePersistent = false)
        {
            var state = new AdderState();
            if (_director == null) return state;

            var sets = new List<SceneSet>();
            _director.GetLoadedSets(sets);
            var ids = new List<string>();
            foreach (var set in sets)
            {
                if (set != null && (includePersistent || !set.m_persistent)) ids.Add(set.Id);
            }
            var scenes = new List<string>();
            _director.GetLoadedScenes(scenes);
            state.m_sets = ids.ToArray();
            state.m_scenes = scenes.ToArray();
            return state;
        }

        /// <summary>
        /// Makes the loaded sets and scenes match a saved state: what the save does not list is unloaded (except
        /// persistent sets), what it lists is loaded, and what both share does not move. Unknown set ids are
        /// reported and skipped.
        /// </summary>
        public static AdderOperation RestoreState(AdderState state)
        {
            if (state == null || !Ready(_everything)) return AdderOperation.AlreadyDone;

            var sets = new List<SceneSet>();
            foreach (var id in state.m_sets ?? Array.Empty<string>())
            {
                var set = Find(id);
                if (set != null) sets.Add(set);
                else Debug.LogWarning($"[Adder] The saved state lists a Scene Set Adder cannot find: {id}. Is it in the catalog (Project Settings > Adder)?");
            }
            return Director.Replace(sets, state.m_scenes ?? Array.Empty<string>());
        }

        /// <summary>Finds a Scene Set by id or by name: sets in memory first, then the catalog of Project Settings > Adder.</summary>
        public static SceneSet Find(string idOrName)
        {
            if (string.IsNullOrEmpty(idOrName)) return null;
            foreach (var set in SceneSet.Loaded)
            {
                if (set != null && (set.Id == idOrName || set.name == idOrName)) return set;
            }

            var catalog = AdderProjectSettings.Instance?.m_catalog;
            if (catalog == null) return null;
            foreach (var set in catalog)
            {
                if (set != null && (set.Id == idOrName || set.name == idOrName)) return set;
            }
            return null;
        }

        #endregion
    }
}
