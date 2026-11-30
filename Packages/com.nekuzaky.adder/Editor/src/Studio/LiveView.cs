using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// The Live tab: in Play Mode, the scheduler's counters, the progress of the requests in flight, every scene
    /// Adder tracks with its state and holders, and the recent loads, unloads and cleanups with their durations.
    /// </summary>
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
        private readonly Label _averageLoad;
        private readonly Label _lastRequest;
        private readonly Label _lastCleanup;
        private readonly VisualElement _progressFill;
        private readonly Label _progressValue;
        private readonly Table _scenes;
        private readonly Table _log;
        private readonly List<(string path, SceneState state, int references)> _entries = new();
        private readonly List<AdderEvent> _events = new();

        #endregion


        #region Main API

        public LiveView()
        {
            Root = new VisualElement();
            _empty = Ui.Empty(Glyphs.Live, "Enter Play Mode", "The Live tab shows every scene Adder tracks, the requests in flight and the recent loads and unloads with their durations.");
            Root.Add(_empty);

            _live = Ui.Box("ad-live");
            var stats = Ui.Box("ad-stats");
            stats.Add(Ui.Stat("Tracked scenes", out _tracked));
            stats.Add(Ui.Stat("Loaded", out _loaded));
            stats.Add(Ui.Stat("Loading or unloading", out _inFlight));
            stats.Add(Ui.Stat("Loads", out _loads));
            stats.Add(Ui.Stat("Unloads", out _unloads));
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
            columns.Add(_scenes.Root);
            columns.Add(_log.Root);
            _live.Add(columns);
            Root.Add(_live);
            Refresh();
        }

        public void Refresh()
        {
            var playing = Application.isPlaying && Adder.Stats != null;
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
            var stats = Adder.Stats;
            Adder.GetScenes(_entries);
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
            _averageLoad.text = stats.Loads > 0 ? Ui.Milliseconds(stats.AverageLoadMilliseconds) : "-";
            _lastRequest.text = stats.LastRequestMilliseconds > 0f ? Ui.Milliseconds(stats.LastRequestMilliseconds) : "-";
            _lastCleanup.text = stats.Cleanups > 0 ? Ui.Milliseconds(stats.LastCleanupMilliseconds) : "-";

            var progress = Adder.IsBusy ? Adder.Progress : 1f;
            // Idle shows an empty bar: a full one reads as "something just finished".
            _progressFill.style.width = Length.Percent(Adder.IsBusy ? progress * 100f : 0f);
            _progressValue.text = Adder.IsBusy ? $"{progress:P0}" : "Idle";
        }

        private void RefreshScenes()
        {
            _scenes.Resize(_entries.Count, "Nothing loaded through Adder yet.");
            for (var i = 0; i < _entries.Count; i++)
            {
                var (path, state, references) = _entries[i];
                var row = _scenes.Row(i);
                row.Set(0, System.IO.Path.GetFileNameWithoutExtension(path), null, path);
                row.Set(1, state.ToString(), Ui.StateClass(state));
                row.Set(2, references.ToString(), "ad-cell--dim");
            }
        }

        private void RefreshLog()
        {
            Adder.Stats.CopyLog(_events);
            _log.Resize(_events.Count, "No load or unload yet.");
            var now = AdderStats.Now;
            for (var i = 0; i < _events.Count; i++)
            {
                var entry = _events[i];
                var row = _log.Row(i);
                row.Set(0, $"-{now - entry.m_time:0.0} s", "ad-cell--dim");
                row.Set(1, entry.m_kind.ToString(), entry.m_kind == AdderEventKind.Failed ? "ad-cell--bad" : entry.m_kind == AdderEventKind.Loaded ? "ad-cell--good" : "ad-cell--dim");
                var subject = entry.m_path != null ? System.IO.Path.GetFileNameWithoutExtension(entry.m_path) : entry.m_kind == AdderEventKind.LightProbes ? "LightProbes.TetrahedralizeAsync" : "Resources.UnloadUnusedAssets";
                row.Set(2, subject, null, entry.m_path);
                var timed = entry.m_kind != AdderEventKind.Failed && entry.m_kind != AdderEventKind.LightProbes;
                row.Set(3, timed ? Ui.Milliseconds(entry.m_milliseconds) : "-", "ad-cell--dim");
            }
        }

        #endregion
    }
}
