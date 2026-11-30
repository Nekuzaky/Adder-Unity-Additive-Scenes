using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Additive scene loading. Every scene is reference counted: sets that share a scene load it once,
    /// switching between two sets only touches the scenes that differ, and unloads run before loads.
    /// <code>
    /// yield return Adder.Load(forest);
    /// Adder.Switch(forest, cave).Completed += _ => Debug.Log("In the cave");
    /// </code>
    /// </summary>
    public static class Adder
    {
        #region Public

        /// <summary>Scheduling options. Changes apply from the next frame.</summary>
        public static AdderSettings Settings => Director.m_settings;

        /// <summary>True while a scene loads or unloads, or unused assets are released.</summary>
        public static bool IsBusy => _director != null && _director.IsBusy;

        /// <summary>Average progress of the requests in flight, 1 when idle. Drive a loading bar with it.</summary>
        public static float Progress => _director?.Progress ?? 1f;

        /// <summary>Counters and the recent event log. Null until the first request.</summary>
        public static AdderStats Stats => _director?.m_stats;

        /// <summary>Raised with the scene's path when Adder finished loading it.</summary>
        public static event Action<string> SceneLoaded;

        /// <summary>Raised with the scene's path when Adder finished unloading it.</summary>
        public static event Action<string> SceneUnloaded;

        /// <summary>Raised when Adder starts working (true) and when everything is settled (false).</summary>
        public static event Action<bool> BusyChanged;

        #endregion


        #region Private and Protected

        private static SceneDirector _director;
        private static AdderRunner _runner;
        private static bool _quitting;
        private static readonly object _everything = new();

        internal static SceneDirector Director
        {
            get
            {
                EnsureRuntime();
                return _director;
            }
        }

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // Enter Play Mode without domain reload keeps statics: start every session clean.
            Detach();
            _director = null;
            _runner = null;
            _quitting = false;
            SceneLoaded = null;
            SceneUnloaded = null;
            BusyChanged = null;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        #endregion


        #region Main API

        /// <summary>Loads every scene of the set that is not loaded yet, then makes its active scene active.</summary>
        public static AdderOperation Load(SceneSet set) => Ready(set) ? Director.Load(set) : AdderOperation.AlreadyDone;

        /// <summary>Unloads the scenes of the set that no other loaded set uses.</summary>
        public static AdderOperation Unload(SceneSet set) => Ready(set) ? Director.Unload(set) : AdderOperation.AlreadyDone;

        /// <summary>Replaces <paramref name="from"/> with <paramref name="to"/>. Scenes in both sets stay loaded.</summary>
        public static AdderOperation Switch(SceneSet from, SceneSet to) => Ready(to ?? from) ? Director.Switch(from, to) : AdderOperation.AlreadyDone;

        /// <summary>Unloads every set and scene loaded through Adder, except persistent sets, and loads <paramref name="to"/>.</summary>
        public static AdderOperation SwitchTo(SceneSet to) => Ready(_everything) ? Director.SwitchTo(to) : AdderOperation.AlreadyDone;

        /// <summary>Unloads every set and scene loaded through Adder. Persistent sets stay unless <paramref name="includePersistent"/>.</summary>
        public static AdderOperation UnloadAll(bool includePersistent = false) => Ready(_everything) ? Director.UnloadAll(includePersistent) : AdderOperation.AlreadyDone;

        /// <summary>Loads one scene by path, reference counted like the scenes of a set.</summary>
        public static AdderOperation LoadScene(string path) => Ready(path) ? Director.LoadScene(path) : AdderOperation.AlreadyDone;

        /// <summary>Releases one scene loaded with <see cref="LoadScene"/>.</summary>
        public static AdderOperation UnloadScene(string path) => Ready(path) ? Director.UnloadScene(path) : AdderOperation.AlreadyDone;

        /// <summary>True if the set was loaded through Adder and not unloaded since (its scenes may still be loading).</summary>
        public static bool IsLoaded(SceneSet set) => set != null && _director != null && _director.HolderCount(set) > 0;

        /// <summary>The state of a scene, as Adder tracks it. Scenes Adder never touched report <see cref="SceneState.Unloaded"/>.</summary>
        public static SceneState GetState(string path) => _director != null && _director.TryGetState(path, out var state, out _) ? state : SceneState.Unloaded;

        /// <summary>Every scene Adder tracks, with its state and how many sets hold it.</summary>
        public static void GetScenes(List<(string path, SceneState state, int references)> result)
        {
            if (_director != null) _director.GetEntries(result);
            else result.Clear();
        }

        /// <summary>
        /// Replaces the scene loader, for Addressables or asset bundles. Call it before the first request.
        /// </summary>
        public static void SetBackend(ISceneBackend backend)
        {
            if (_director != null && _director.EntryCount > 0)
                throw new InvalidOperationException("[Adder] Set the backend before loading any scene.");
            Install(new SceneDirector(backend, _director?.m_settings));
        }

        #endregion


        #region Tools and Utilities

        /// <summary>Installs a director (tests, custom backends). Null goes back to the default backend.</summary>
        internal static void Override(SceneDirector director)
        {
            Install(director);
        }

        internal static void Tick() => _director?.Tick();

        /// <summary>Starts the runner in Play Mode, for components that need ticks before any request.</summary>
        internal static void EnsureStarted()
        {
            if (Application.isPlaying && !_quitting) EnsureRuntime();
        }

        private static bool Ready(object request)
        {
            if (_quitting || request == null) return false;
            if (Application.isPlaying || _director != null) return true;

            Debug.LogWarning("[Adder] Scene sets load in Play Mode. In Edit Mode, use the Adder window or the Scene Set inspector.");
            return false;
        }

        private static void EnsureRuntime()
        {
            if (_director == null) Install(new SceneDirector(new UnitySceneBackend()));
            if (_runner == null && Application.isPlaying && !_quitting) _runner = AdderRunner.Create();
        }

        private static void Install(SceneDirector director)
        {
            Detach();
            _director = director;
            if (director == null) return;

            director.SceneLoaded += RaiseLoaded;
            director.SceneUnloaded += RaiseUnloaded;
            director.BusyChanged += RaiseBusy;
        }

        private static void Detach()
        {
            if (_director == null) return;
            _director.SceneLoaded -= RaiseLoaded;
            _director.SceneUnloaded -= RaiseUnloaded;
            _director.BusyChanged -= RaiseBusy;
        }

        private static void RaiseLoaded(string path) => SceneLoaded?.Invoke(path);

        private static void RaiseUnloaded(string path) => SceneUnloaded?.Invoke(path);

        private static void RaiseBusy(bool busy) => BusyChanged?.Invoke(busy);

        private static void OnQuitting() => _quitting = true;

        private static void OnSceneUnloaded(Scene scene) => _director?.NotifyExternalUnload(scene.path);

        #endregion
    }
}
