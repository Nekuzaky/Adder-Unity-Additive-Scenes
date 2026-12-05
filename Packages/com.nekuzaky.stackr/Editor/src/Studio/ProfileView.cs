using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class SceneRecord
    {
        #region Public

        public string m_path;
        public int m_loads;
        public double m_totalLoad;
        public float m_lastLoad;
        public float m_maxLoad;
        public int m_unloads;
        public double m_totalUnload;
        public float m_lastUnload;
        public int m_failures;
        public long m_memory;

        public string Name => string.IsNullOrEmpty(m_path) ? string.Empty : System.IO.Path.GetFileNameWithoutExtension(m_path);
        public float AverageLoad => m_loads == 0 ? 0f : (float)(m_totalLoad / m_loads);
        public float AverageUnload => m_unloads == 0 ? 0f : (float)(m_totalUnload / m_unloads);

        #endregion
    }

    internal sealed class SceneProfile
    {
        #region Public

        public const string CsvHeader = "scene,path,loads,average_load_ms,last_load_ms,max_load_ms,unloads,average_unload_ms,last_unload_ms,failures,allocated_bytes";

        public int Loads { get; private set; }
        public int Unloads { get; private set; }
        public int Failures { get; private set; }
        public int Cleanups { get; private set; }
        public double TotalLoadMilliseconds { get; private set; }
        public double TotalCleanupMilliseconds { get; private set; }
        public int Version { get; private set; }
        public int Count => _records.Count;
        public float AverageLoadMilliseconds => Loads == 0 ? 0f : (float)(TotalLoadMilliseconds / Loads);

        #endregion


        #region Private and Protected

        private readonly Dictionary<string, SceneRecord> _records = new();

        #endregion


        #region Main API

        public void Add(StackrEvent entry, long allocated = 0L)
        {
            switch (entry.m_kind)
            {
                case StackrEventKind.Loaded:
                {
                    var record = Record(entry.m_path);
                    record.m_loads++;
                    record.m_totalLoad += entry.m_milliseconds;
                    record.m_lastLoad = entry.m_milliseconds;
                    record.m_maxLoad = Mathf.Max(record.m_maxLoad, entry.m_milliseconds);
                    record.m_memory += allocated;
                    Loads++;
                    TotalLoadMilliseconds += entry.m_milliseconds;
                    break;
                }
                case StackrEventKind.Unloaded:
                {
                    var record = Record(entry.m_path);
                    record.m_unloads++;
                    record.m_totalUnload += entry.m_milliseconds;
                    record.m_lastUnload = entry.m_milliseconds;
                    Unloads++;
                    break;
                }
                case StackrEventKind.Failed:
                    Record(entry.m_path).m_failures++;
                    Failures++;
                    break;
                case StackrEventKind.Cleanup:
                    Cleanups++;
                    TotalCleanupMilliseconds += entry.m_milliseconds;
                    break;
                default:
                    return;
            }
            Version++;
        }

        public void Clear()
        {
            _records.Clear();
            Loads = 0;
            Unloads = 0;
            Failures = 0;
            Cleanups = 0;
            TotalLoadMilliseconds = 0d;
            TotalCleanupMilliseconds = 0d;
            Version++;
        }

        public SceneRecord Find(string path) => path != null && _records.TryGetValue(path, out var record) ? record : null;

        public void Sorted(List<SceneRecord> result)
        {
            result.Clear();
            result.AddRange(_records.Values);
            result.Sort(Slowest);
        }

        public string ToCsv()
        {
            var rows = new List<SceneRecord>();
            Sorted(rows);
            var csv = new StringBuilder();
            csv.Append(CsvHeader).Append('\n');
            foreach (var record in rows)
            {
                csv.Append(Escape(record.Name)).Append(',')
                    .Append(Escape(record.m_path)).Append(',')
                    .Append(record.m_loads.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(Number(record.AverageLoad)).Append(',')
                    .Append(Number(record.m_lastLoad)).Append(',')
                    .Append(Number(record.m_maxLoad)).Append(',')
                    .Append(record.m_unloads.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(Number(record.AverageUnload)).Append(',')
                    .Append(Number(record.m_lastUnload)).Append(',')
                    .Append(record.m_failures.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(record.m_memory.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            return csv.ToString();
        }

        public static int Slowest(SceneRecord a, SceneRecord b)
        {
            var order = b.AverageLoad.CompareTo(a.AverageLoad);
            if (order != 0) return order;
            order = b.m_maxLoad.CompareTo(a.m_maxLoad);
            return order != 0 ? order : string.CompareOrdinal(a.m_path, b.m_path);
        }

        public static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        #endregion


        #region Tools and Utilities

        private SceneRecord Record(string path)
        {
            path ??= string.Empty;
            if (!_records.TryGetValue(path, out var record)) _records[path] = record = new SceneRecord { m_path = path };
            return record;
        }

        private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        #endregion
    }

    internal sealed class ProfileRecorder
    {
        #region Public

        public SceneProfile Profile { get; } = new();

        #endregion


        #region Private and Protected

        private readonly List<StackrEvent> _events = new();
        private StackrStats _stats;
        private int _seen;
        private bool _busy;
        private long _baseline;

        #endregion


        #region Main API

        public static int Logged(StackrStats stats) => stats.Loads + stats.Unloads + stats.Failures + stats.Cleanups + stats.LightProbeMerges;

        public void Poll(StackrStats stats, bool busy, long allocated)
        {
            if (stats == null) return;
            if (!ReferenceEquals(stats, _stats))
            {
                _stats = stats;
                _seen = 0;
                _baseline = allocated;
            }
            if (busy && !_busy) _baseline = allocated;
            _busy = busy;

            var logged = Logged(stats);
            if (logged < _seen) _seen = 0;
            if (logged > _seen)
            {
                stats.CopyLog(_events);
                var fresh = Mathf.Min(logged - _seen, _events.Count);
                var loads = 0;
                for (var i = 0; i < fresh; i++)
                {
                    if (_events[i].m_kind == StackrEventKind.Loaded) loads++;
                }
                var share = loads > 0 ? (allocated - _baseline) / loads : 0L;
                for (var i = fresh - 1; i >= 0; i--) Profile.Add(_events[i], _events[i].m_kind == StackrEventKind.Loaded ? share : 0L);
                if (loads > 0) _baseline = allocated;
                _seen = logged;
            }
            if (!busy) _baseline = allocated;
        }

        public void Clear()
        {
            Profile.Clear();
            _stats = null;
            _seen = 0;
            _busy = false;
            _baseline = 0L;
        }

        #endregion
    }

    [InitializeOnLoad]
    internal static class ProfileSession
    {
        #region Public

        public static ProfileRecorder Recorder { get; } = new();

        public static SceneProfile Profile => Recorder.Profile;

        #endregion


        #region Unity API

        static ProfileSession()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        #endregion


        #region Tools and Utilities

        private static void Poll()
        {
            if (!Application.isPlaying) return;
            var stats = Stackr.Stats;
            if (stats == null) return;
            Recorder.Poll(stats, Stackr.IsBusy, Profiler.GetTotalAllocatedMemoryLong());
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) Recorder.Clear();
            if (change == PlayModeStateChange.ExitingPlayMode) Poll();
        }

        #endregion
    }

    internal sealed class ProfileView : IStudioView
    {
        #region Public

        public VisualElement Root { get; }

        public const int Highlighted = 3;

        #endregion


        #region Private and Protected

        private readonly VisualElement _empty;
        private readonly VisualElement _profile;
        private readonly Label _session;
        private readonly Label _scenes;
        private readonly Label _loads;
        private readonly Label _averageLoad;
        private readonly Label _unloads;
        private readonly Label _failures;
        private readonly Label _cleanups;
        private readonly Table _table;
        private readonly List<SceneRecord> _rows = new();
        private int _version = -1;
        private bool _wasPlaying;

        #endregion


        #region Main API

        public ProfileView()
        {
            Root = new VisualElement();
            _empty = Ui.Empty(Glyphs.Time, "Enter Play Mode", "The Profile tab lists every scene Stackr loads during Play Mode with its load and unload times, slowest first. The last session stays here after you leave Play Mode.");
            Root.Add(_empty);

            _profile = Ui.Box("ad-live");
            var bar = Ui.Box("ad-profile-bar");
            _session = Ui.Styled(string.Empty, "ad-profile-session");
            bar.Add(_session);
            bar.Add(Ui.Spacer());
            bar.Add(Ui.TextButton(Glyphs.Reference, "Copy as CSV", CopyCsv, "ad-button--small"));
            bar.Add(Ui.TextButton(Glyphs.Close, "Clear", Clear, "ad-button--small"));
            _profile.Add(bar);

            var stats = Ui.Box("ad-stats");
            stats.Add(Ui.Stat("Scenes", out _scenes));
            stats.Add(Ui.Stat("Loads", out _loads));
            stats.Add(Ui.Stat("Average load", out _averageLoad));
            stats.Add(Ui.Stat("Unloads", out _unloads));
            stats.Add(Ui.Stat("Failed", out _failures));
            stats.Add(Ui.Stat("Asset cleanups", out _cleanups));
            _profile.Add(stats);

            _table = new Table(Glyphs.Time, "Scenes, slowest first", ("Scene", -1f), ("Loads", 50f), ("Average", 70f), ("Last", 70f), ("Max", 70f), ("Unload", 70f), ("Allocated", 80f));
            _table.Clicked = index => Ping(index < _rows.Count ? _rows[index].m_path : null);
            _profile.Add(_table.Root);
            _profile.Add(Ui.Help("Times are measured by Stackr from the request to the end of the load or unload. Allocated is the change of Profiler.GetTotalAllocatedMemoryLong between the start of the request and the load, shared between the scenes that finished in the same frame: an estimate that includes anything else allocated meanwhile. Click a row to select the scene."));
            Root.Add(_profile);
            Refresh();
        }

        public void Refresh()
        {
            var profile = ProfileSession.Profile;
            var playing = Application.isPlaying;
            var any = profile.Count > 0 || profile.Cleanups > 0;
            Ui.Show(_empty, !any);
            Ui.Show(_profile, any);
            if (!any || (_version == profile.Version && _wasPlaying == playing)) return;
            _version = profile.Version;
            _wasPlaying = playing;

            _session.text = playing ? "Current Play Mode session" : "Last Play Mode session";
            _scenes.text = profile.Count.ToString();
            _loads.text = profile.Loads.ToString();
            _averageLoad.text = profile.Loads > 0 ? Ui.Milliseconds(profile.AverageLoadMilliseconds) : "-";
            _unloads.text = profile.Unloads.ToString();
            _failures.text = profile.Failures.ToString();
            _cleanups.text = profile.Cleanups.ToString();

            profile.Sorted(_rows);
            _table.Resize(_rows.Count, "No scene loaded yet.");
            for (var i = 0; i < _rows.Count; i++)
            {
                var record = _rows[i];
                var slow = i < Highlighted && record.m_loads > 0;
                var row = _table.Row(i);
                row.Root.EnableInClassList("ad-table-row--slow", slow);
                var tone = slow ? "ad-cell--warn" : null;
                row.Set(0, record.Name, record.m_failures > 0 ? "ad-cell--bad" : null, record.m_failures > 0 ? $"{record.m_path}\nFailed {Ui.Count(record.m_failures, "time")}" : record.m_path);
                row.Set(1, record.m_loads.ToString(), "ad-cell--dim");
                row.Set(2, record.m_loads > 0 ? Ui.Milliseconds(record.AverageLoad) : "-", tone);
                row.Set(3, record.m_loads > 0 ? Ui.Milliseconds(record.m_lastLoad) : "-", "ad-cell--dim");
                row.Set(4, record.m_loads > 0 ? Ui.Milliseconds(record.m_maxLoad) : "-", tone);
                row.Set(5, record.m_unloads > 0 ? Ui.Milliseconds(record.AverageUnload) : "-", "ad-cell--dim", record.m_unloads > 0 ? $"Average of {Ui.Count(record.m_unloads, "unload")}, last {Ui.Milliseconds(record.m_lastUnload)}" : null);
                row.Set(6, record.m_loads > 0 ? Bytes(record.m_memory) : "-", "ad-cell--dim");
            }
        }

        public void ProjectChanged() => Refresh();

        public static string Bytes(long bytes)
        {
            var sign = bytes < 0 ? "-" : "+";
            var size = System.Math.Abs((double)bytes);
            if (size < 1024d) return $"{sign}{size:0} B";
            if (size < 1024d * 1024d) return $"{sign}{size / 1024d:0.0} KB";
            if (size < 1024d * 1024d * 1024d) return $"{sign}{size / (1024d * 1024d):0.0} MB";
            return $"{sign}{size / (1024d * 1024d * 1024d):0.00} GB";
        }

        #endregion


        #region Tools and Utilities

        private void CopyCsv()
        {
            EditorGUIUtility.systemCopyBuffer = ProfileSession.Profile.ToCsv();
            Debug.Log($"[Stackr] Copied the profile of {Ui.Count(ProfileSession.Profile.Count, "scene")} as CSV.");
        }

        private void Clear()
        {
            ProfileSession.Profile.Clear();
            Refresh();
        }

        private static void Ping(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (asset == null) return;
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        #endregion
    }
}
