using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class LiveView : IStudioView
    {
        #region Public

        public VisualElement Root { get; }

        #endregion


        #region Private and Protected

        private readonly VisualElement _empty;
        private readonly VisualElement _live;
        private readonly Label _tracked;
        private readonly Label _loaded;
        private readonly Label _inFlight;
        private readonly Label _loads;
        private readonly Label _unloads;
        private readonly Label _failures;
        private readonly Label _averageLoad;
        private readonly Label _lastRequest;
        private readonly Label _lastCleanup;
        private readonly VisualElement _progressFill;
        private readonly Label _progressValue;
        private readonly Table _scenes;
        private readonly Table _log;
        private readonly List<(string path, SceneState state, int references)> _entries = new();
        private readonly List<StackrEvent> _events = new();
        private readonly List<StackrEvent> _shownEvents = new();
        private const string FilterKey = "Stackr.LiveEventFilter";
        private static readonly List<string> _filters = new() { "All events", "Without cleanups", "Loads", "Unloads", "Failures" };
        private int _filter;

        #endregion


        #region Main API

        public LiveView()
        {
            Root = new VisualElement();
            _empty = Ui.Empty(Glyphs.Live, "Enter Play Mode", "The Live tab shows every scene Stackr tracks, the requests in flight and the recent loads and unloads with their durations.");
            Root.Add(_empty);

            _live = Ui.Box("ad-live");
            var stats = Ui.Box("ad-stats");
            stats.Add(Ui.Stat("Tracked scenes", out _tracked));
            stats.Add(Ui.Stat("Loaded", out _loaded));
            stats.Add(Ui.Stat("Loading or unloading", out _inFlight));
            stats.Add(Ui.Stat("Loads", out _loads));
            stats.Add(Ui.Stat("Unloads", out _unloads));
            stats.Add(Ui.Stat("Failed", out _failures));
            stats.Add(Ui.Stat("Average load", out _averageLoad));
            stats.Add(Ui.Stat("Last request", out _lastRequest));
            stats.Add(Ui.Stat("Last asset cleanup", out _lastCleanup));
            _live.Add(stats);

            var progress = Ui.Box("ad-progress");
            progress.Add(new Label("Progress"));
            var level = Ui.Box("ad-level");
            _progressFill = Ui.Box("ad-level-fill");
            level.Add(_progressFill);
            progress.Add(level);
            _progressValue = Ui.Styled("100%", "ad-progress-value");
            progress.Add(_progressValue);
            _live.Add(progress);

            var columns = Ui.Box("ad-columns");
            _scenes = new Table(Glyphs.Scene, "Tracked scenes", ("Scene", -1f), ("State", 80f), ("Holders", 60f));
            _log = new Table(Glyphs.History, "Recent events", ("Time", 70f), ("Event", 80f), ("Scene", -1f), ("Took", 70f));
            _scenes.Clicked = index => PingScene(index < _entries.Count ? _entries[index].path : null);
            _log.Clicked = index => PingScene(index < _shownEvents.Count ? _shownEvents[index].m_path : null);
            _filter = Mathf.Clamp(SessionState.GetInt(FilterKey, 0), 0, _filters.Count - 1);
            var filter = new DropdownField(_filters, _filter) { tooltip = "Which events to list" };
            filter.AddToClassList("ad-log-filter");
            filter.RegisterValueChangedCallback(_ =>
            {
                _filter = filter.index;
                SessionState.SetInt(FilterKey, _filter);
                if (Application.isPlaying && Stackr.Stats != null) RefreshLog();
            });
            _log.Root.Insert(1, filter);
            columns.Add(_scenes.Root);
            columns.Add(_log.Root);
            _live.Add(columns);
            Root.Add(_live);
            Refresh();
        }

        public void Refresh()
        {
            var playing = Application.isPlaying && Stackr.Stats != null;
            Ui.Show(_empty, !playing);
            Ui.Show(_live, playing);
            if (!playing) return;

            RefreshStats();
            RefreshScenes();
            RefreshLog();
        }

        public void ProjectChanged() => Refresh();

        #endregion


        #region Tools and Utilities

        private void RefreshStats()
        {
            var stats = Stackr.Stats;
            Stackr.GetScenes(_entries);
            var loaded = 0;
            var moving = 0;
            foreach (var (_, state, _) in _entries)
            {
                if (state == SceneState.Loaded) loaded++;
                if (state == SceneState.Loading || state == SceneState.Unloading) moving++;
            }

            _tracked.text = _entries.Count.ToString();
            _loaded.text = loaded.ToString();
            _inFlight.text = moving.ToString();
            _loads.text = stats.Loads.ToString();
            _unloads.text = stats.Unloads.ToString();
            _failures.text = stats.Failures.ToString();
            _averageLoad.text = stats.Loads > 0 ? Ui.Milliseconds(stats.AverageLoadMilliseconds) : "-";
            _lastRequest.text = stats.LastRequestMilliseconds > 0f ? Ui.Milliseconds(stats.LastRequestMilliseconds) : "-";
            _lastCleanup.text = stats.Cleanups > 0 ? Ui.Milliseconds(stats.LastCleanupMilliseconds) : "-";

            var progress = Stackr.IsBusy ? Stackr.Progress : 1f;
            _progressFill.style.width = Length.Percent(Stackr.IsBusy ? progress * 100f : 0f);
            _progressValue.text = Stackr.IsBusy ? $"{progress:P0}" : "Idle";
        }

        private void RefreshScenes()
        {
            _scenes.Resize(_entries.Count, "Nothing loaded through Stackr yet.");
            for (var i = 0; i < _entries.Count; i++)
            {
                var (path, state, references) = _entries[i];
                var row = _scenes.Row(i);
                row.Set(0, System.IO.Path.GetFileNameWithoutExtension(path), null, path);
                row.Set(1, state.ToString(), Ui.StateClass(state));
                row.Set(2, references.ToString(), "ad-cell--dim");
            }
        }

        internal static bool Matches(int filter, StackrEventKind kind) => filter switch
        {
            1 => kind != StackrEventKind.Cleanup && kind != StackrEventKind.LightProbes,
            2 => kind == StackrEventKind.Loaded,
            3 => kind == StackrEventKind.Unloaded,
            4 => kind == StackrEventKind.Failed,
            _ => true,
        };

        private static void PingScene(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (asset == null) return;
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        private void RefreshLog()
        {
            Stackr.Stats.CopyLog(_events);
            _shownEvents.Clear();
            foreach (var entry in _events)
            {
                if (Matches(_filter, entry.m_kind)) _shownEvents.Add(entry);
            }
            _log.Resize(_shownEvents.Count, _events.Count == 0 ? "No load or unload yet." : "No event of this kind.");
            var now = StackrStats.Now;
            for (var i = 0; i < _shownEvents.Count; i++)
            {
                var entry = _shownEvents[i];
                var row = _log.Row(i);
                row.Set(0, $"-{now - entry.m_time:0.0} s", "ad-cell--dim");
                row.Set(1, entry.m_kind.ToString(), entry.m_kind == StackrEventKind.Failed ? "ad-cell--bad" : entry.m_kind == StackrEventKind.Loaded ? "ad-cell--good" : "ad-cell--dim");
                var subject = entry.m_path != null ? System.IO.Path.GetFileNameWithoutExtension(entry.m_path) : entry.m_kind == StackrEventKind.LightProbes ? "LightProbes.TetrahedralizeAsync" : "Resources.UnloadUnusedAssets";
                row.Set(2, subject, null, entry.m_path);
                var timed = entry.m_kind != StackrEventKind.Failed && entry.m_kind != StackrEventKind.LightProbes;
                row.Set(3, timed ? Ui.Milliseconds(entry.m_milliseconds) : "-", "ad-cell--dim");
            }
        }

        #endregion
    }
}
