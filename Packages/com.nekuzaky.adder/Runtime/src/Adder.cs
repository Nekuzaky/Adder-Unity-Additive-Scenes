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
    /// await Adder.Load(forest);
    /// Adder.Switch(forest, cave).Completed += _ => Debug.Log("In the cave");
    /// </code>
    /// </summary>
    public static partial class Adder
    {
        #region Public

        /// <summary>Scheduling options. Changes apply from the next frame. Defaults come from Project Settings > Adder.</summary>
        public static AdderSettings Settings => Director.m_settings;

        internal static AdderSettings SettingsIfRunning => _director?.m_settings;

        /// <summary>True while a scene loads or unloads, or unused assets are released.</summary>
        public static bool IsBusy => _director != null && _director.IsBusy;

        /// <summary>Average progress of the requests in flight, 1 when idle. Drive a loading bar with it.</summary>
        public static float Progress => _director?.Progress ?? 1f;

        /// <summary>Counters and the recent event log. Null until the first request.</summary>
        public static AdderStats Stats => _director?.m_stats;

        /// <summary>Raised with the scene's path when Adder finished loading it.</summary>
        public static event Action<string> SceneLoaded;

        /// <summary>Raised with the scene's path right before Adder unloads it: its objects still exist.</summary>
        public static event Action<string> SceneUnloading;

        /// <summary>Raised with the scene's path when Adder finished unloading it.</summary>
        public static event Action<string> SceneUnloaded;

        /// <summary>Raised when a load or switch request completes: every scene of the set (and its includes) is loaded.</summary>
        public static event Action<SceneSet> SetLoaded;

        /// <summary>Raised when an unload request completes and nothing holds the set any more.</summary>
        public static event Action<SceneSet> SetUnloaded;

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
            Detach();
            _director = null;
            _runner = null;
            _quitting = false;
            SceneLoaded = null;
            SceneUnloading = null;
            SceneUnloaded = null;
            SetLoaded = null;
            SetUnloaded = null;
            BusyChanged = null;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
        }

        #endregion


        #region Main API

        /// <summary>Loads every scene of the set (includes first) that is not loaded yet, then makes its active scene active.</summary>
        public static AdderOperation Load(SceneSet set) => Ready(set) ? Director.Load(set) : AdderOperation.AlreadyDone;

        /// <summary>Loads the set with a priority other than its own: high priority scenes load before the others.</summary>
        public static AdderOperation Load(SceneSet set, LoadPriority priority) => Ready(set) ? Director.Load(set, priority) : AdderOperation.AlreadyDone;

        /// <summary>Unloads the scenes of the set that no other loaded set uses.</summary>
        public static AdderOperation Unload(SceneSet set) => Ready(set) ? Director.Unload(set) : AdderOperation.AlreadyDone;

        /// <summary>Replaces <paramref name="from"/> with <paramref name="to"/>. Scenes in both sets stay loaded.</summary>
        public static AdderOperation Switch(SceneSet from, SceneSet to) => Ready(to ?? from) ? Director.Switch(from, to) : AdderOperation.AlreadyDone;

        /// <summary>Unloads every set and scene loaded through Adder, except persistent sets and preloads, and loads <paramref name="to"/>.</summary>
        public static AdderOperation SwitchTo(SceneSet to) => Ready(_everything) ? Director.SwitchTo(to) : AdderOperation.AlreadyDone;

        /// <summary>Unloads every set, scene and preload of Adder. Persistent sets stay unless <paramref name="includePersistent"/>.</summary>
        public static AdderOperation UnloadAll(bool includePersistent = false) => Ready(_everything) ? Director.UnloadAll(includePersistent) : AdderOperation.AlreadyDone;

        /// <summary>
        /// Loads the set into memory without creating its objects, so <see cref="Activate"/> shows it almost at once:
        /// the next level behind a menu, the room behind a door. While a preload waits, Unity queues other scene loads
        /// behind it: preload one set at a time, shortly before you need it.
        /// </summary>
        public static AdderOperation Preload(SceneSet set) => Ready(set) ? Director.Preload(set) : AdderOperation.AlreadyDone;

        /// <summary>Loads a set for real. If it was preloaded, only the activation is left.</summary>
        public static AdderOperation Activate(SceneSet set) => Ready(set) ? Director.Activate(set) : AdderOperation.AlreadyDone;

        /// <summary>Drops a preload. Unity cannot cancel a load, so its scenes are activated then unloaded.</summary>
        public static AdderOperation CancelPreload(SceneSet set) => Ready(set) ? Director.CancelPreload(set) : AdderOperation.AlreadyDone;

        /// <summary>Loads one scene by path, reference counted like the scenes of a set.</summary>
        public static AdderOperation LoadScene(string path) => Ready(path) ? Director.LoadScene(path) : AdderOperation.AlreadyDone;

        /// <summary>Releases one scene loaded with <see cref="LoadScene"/>.</summary>
        public static AdderOperation UnloadScene(string path) => Ready(path) ? Director.UnloadScene(path) : AdderOperation.AlreadyDone;

        /// <summary>True if the set was loaded through Adder and not unloaded since (its scenes may still be loading).</summary>
        public static bool IsLoaded(SceneSet set) => set != null && _director != null && _director.HolderCount(set) > 0;

        /// <summary>True if the set is loaded through Adder and every one of its scenes (includes too) is in.</summary>
        public static bool IsReady(SceneSet set) => _director != null && _director.IsReady(set);

        /// <summary>True if the set is preloaded (or being preloaded) and not activated yet.</summary>
        public static bool IsPreloaded(SceneSet set) => _director != null && _director.IsPreloaded(set);

        /// <summary>The state of a scene, as Adder tracks it. Scenes Adder never touched report <see cref="SceneState.Unloaded"/>.</summary>
        public static SceneState GetState(string path) => _director != null && _director.TryGetState(path, out var state, out _) ? state : SceneState.Unloaded;

        /// <summary>Every scene Adder tracks, with its state and how many requests hold it.</summary>
        public static void GetScenes(List<(string path, SceneState state, int references)> result)
        {
            if (_director != null) _director.GetEntries(result);
            else result.Clear();
        }

        /// <summary>Every set loaded through Adder.</summary>
        public static void GetLoadedSets(List<SceneSet> result)
        {
            if (_director != null) _director.GetLoadedSets(result);
            else result.Clear();
        }

        /// <summary>
        /// Replaces the scene loader, for Addressables or asset bundles. Call it before the first request.
        /// </summary>
        public static void SetBackend(ISceneBackend backend)
        {
            if (_director != null && _director.EntryCount > 0)
                throw new InvalidOperationException("[Adder] Set the backend before loading any scene.");
            Install(new SceneDirector(backend, _director?.m_settings ?? AdderProjectSettings.CreateRuntimeSettings()));
        }

        #endregion


        #region Tools and Utilities

        internal static void Override(SceneDirector director) => Install(director);

        internal static void Tick() => _director?.Tick();

        internal static void EnsureStarted()
        {
            if (Application.isPlaying && !_quitting) EnsureRuntime();
        }

        private static bool Ready(object request)
        {
            if (_quitting || request == null) return false;
            if (Application.isPlaying || _director != null) return true;

            Debug.LogWarning("[Adder] Scene sets load in Play Mode. In Edit Mode, use Adder Studio or the Scene Set inspector.");
            return false;
        }

        private static void EnsureRuntime()
        {
            if (_director == null) Install(new SceneDirector(new UnitySceneBackend(), AdderProjectSettings.CreateRuntimeSettings()));
            if (_runner == null && Application.isPlaying && !_quitting) _runner = AdderRunner.Create();
        }

        private static void Install(SceneDirector director)
        {
            Detach();
            _director = director;
            if (director == null) return;

            director.SceneLoaded += RaiseLoaded;
            director.SceneUnloading += RaiseUnloading;
            director.SceneUnloaded += RaiseUnloaded;
            director.SetLoaded += RaiseSetLoaded;
            director.SetUnloaded += RaiseSetUnloaded;
            director.BusyChanged += RaiseBusy;
        }

        private static void Detach()
        {
            if (_director == null) return;
            _director.SceneLoaded -= RaiseLoaded;
            _director.SceneUnloading -= RaiseUnloading;
            _director.SceneUnloaded -= RaiseUnloaded;
            _director.SetLoaded -= RaiseSetLoaded;
            _director.SetUnloaded -= RaiseSetUnloaded;
            _director.BusyChanged -= RaiseBusy;
        }

        private static void RaiseLoaded(string path) => SceneLoaded?.Invoke(path);

        private static void RaiseUnloading(string path) => SceneUnloading?.Invoke(path);

        private static void RaiseUnloaded(string path) => SceneUnloaded?.Invoke(path);

        private static void RaiseSetLoaded(SceneSet set) => SetLoaded?.Invoke(set);

        private static void RaiseSetUnloaded(SceneSet set) => SetUnloaded?.Invoke(set);

        private static void RaiseBusy(bool busy) => BusyChanged?.Invoke(busy);

        private static void OnQuitting() => _quitting = true;

#if UNITY_EDITOR
        private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change == UnityEditor.PlayModeStateChange.ExitingPlayMode) _quitting = true;
            else if (change == UnityEditor.PlayModeStateChange.EnteredEditMode) _quitting = false;
        }
#endif

        private static void OnSceneUnloaded(Scene scene) => _director?.NotifyExternalUnload(scene.path);

        #endregion
    }
}
