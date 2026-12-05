using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class StreamingView : IStudioView
    {
        #region Public

        public VisualElement Root { get; }

        #endregion


        #region Private and Protected

        private const double EditRefreshInterval = 1.0;

        private readonly VisualElement _empty;
        private readonly VisualElement _content;
        private readonly Label _zones;
        private readonly Label _inRange;
        private readonly Label _sources;
        private readonly Label _cycle;
        private readonly Table _zoneTable;
        private readonly Table _sourceTable;
        private readonly List<StreamingZone> _editZones = new();
        private readonly List<StreamingZone> _playZones = new();
        private IReadOnlyList<StreamingZone> _shownZones = new List<StreamingZone>();
        private double _nextEditRefresh;

        #endregion


        #region Main API

        public StreamingView()
        {
            Root = new VisualElement();
            _empty = Ui.Empty(Glyphs.Streaming, "No Streaming Zone", "Add a Streaming Zone to an object of a persistent scene, one per chunk of the world, and a Streaming Source to the player. Zones load their set when a source comes near.");
            Root.Add(_empty);

            _content = Ui.Box("ad-live");
            var stats = Ui.Box("ad-stats");
            stats.Add(Ui.Stat("Zones", out _zones));
            stats.Add(Ui.Stat("In range", out _inRange));
            stats.Add(Ui.Stat("Sources", out _sources));
            stats.Add(Ui.Stat("Frames per full check", out _cycle));
            _content.Add(stats);
            _content.Add(Ui.Help("Zones are checked in turn, Zones Per Frame at a time (Stackr.Settings), with box distances: no physics and no allocation."));

            var columns = Ui.Box("ad-columns");
            _zoneTable = new Table(Glyphs.Zone, "Zones", ("Zone", -1f), ("Scene Set", 130f), ("State", 80f), ("Distance", 70f), ("Load / unload", 100f));
            _sourceTable = new Table(Glyphs.Streaming, "Sources", ("Source", -1f), ("Position", 160f));
            _zoneTable.Clicked = SelectZone;
            _sourceTable.Clicked = SelectSource;
            _sourceTable.Root.style.flexGrow = 0.45f;
            columns.Add(_zoneTable.Root);
            columns.Add(_sourceTable.Root);
            _content.Add(columns);
            Root.Add(_content);
            Refresh();
        }

        public void Refresh()
        {
            var zones = Zones();
            Ui.Show(_empty, zones.Count == 0);
            Ui.Show(_content, zones.Count > 0);
            if (zones.Count == 0) return;

            var inRange = 0;
            foreach (var zone in zones) inRange += zone != null && zone.IsInRange ? 1 : 0;
            var budget = Mathf.Max(1, (Stackr.SettingsIfRunning ?? StackrProjectSettings.Instance?.m_scheduling)?.m_zonesPerFrame ?? 16);
            _zones.text = zones.Count.ToString();
            _inRange.text = Application.isPlaying ? inRange.ToString() : "-";
            _sources.text = Application.isPlaying ? StreamingSystem.SourceCount.ToString() : "-";
            _cycle.text = Mathf.CeilToInt(zones.Count / (float)budget).ToString();

            RefreshZones(zones);
            RefreshSources();
        }

        public void ProjectChanged() => _nextEditRefresh = 0;

        #endregion


        #region Tools and Utilities

        private IReadOnlyList<StreamingZone> Zones()
        {
            if (Application.isPlaying)
            {
                _playZones.Clear();
                _playZones.AddRange(StreamingSystem.Zones);
                _playZones.Sort((a, b) => a == null || b == null ? 0 : string.CompareOrdinal(a.name, b.name));
                return _playZones;
            }
            if (EditorApplication.timeSinceStartup < _nextEditRefresh) return _editZones;

            _nextEditRefresh = EditorApplication.timeSinceStartup + EditRefreshInterval;
            _editZones.Clear();
            _editZones.AddRange(Object.FindObjectsByType<StreamingZone>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            _editZones.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return _editZones;
        }

        private void SelectZone(int index)
        {
            if (index >= _shownZones.Count || _shownZones[index] == null) return;
            var zone = _shownZones[index];
            Selection.activeGameObject = zone.gameObject;
            EditorGUIUtility.PingObject(zone.gameObject);
            SceneView.lastActiveSceneView?.Frame(zone.WorldBounds, instant: false);
        }

        private static void SelectSource(int index)
        {
            var sources = StreamingSystem.Sources;
            if (!Application.isPlaying || index >= sources.Count || sources[index] == null) return;
            Selection.activeGameObject = sources[index].gameObject;
            EditorGUIUtility.PingObject(sources[index].gameObject);
        }

        private void RefreshZones(IReadOnlyList<StreamingZone> zones)
        {
            _shownZones = zones;
            _zoneTable.Resize(zones.Count, string.Empty);
            for (var i = 0; i < zones.Count; i++)
            {
                var zone = zones[i];
                var row = _zoneTable.Row(i);
                if (zone == null)
                {
                    row.Set(0, "(destroyed)", "ad-cell--dim");
                    continue;
                }
                row.Set(0, zone.name, null, "Click to select it and frame its box in the Scene view.");
                row.Set(1, zone.m_sceneSet != null ? zone.m_sceneSet.name : "(none)", zone.m_sceneSet != null ? "ad-cell--dim" : "ad-cell--bad");
                if (Application.isPlaying)
                {
                    var distance = StreamingSystem.DistanceToClosestSource(zone);
                    var state = zone.IsInRange ? "In range" : zone.HoldsProxy ? "Proxy" : zone.HoldsSet ? "Leaving" : "Out";
                    row.Set(2, state, zone.IsInRange ? "ad-cell--good" : zone.HoldsProxy ? "ad-cell--info" : "ad-cell--dim");
                    row.Set(3, float.IsInfinity(distance) ? "-" : $"{distance:0.0} m", "ad-cell--dim");
                }
                else
                {
                    row.Set(2, "-", "ad-cell--dim");
                    row.Set(3, "-", "ad-cell--dim");
                }
                row.Set(4, $"{zone.LoadDistance:0} / {zone.UnloadDistance:0} m", "ad-cell--dim");
            }
        }

        private void RefreshSources()
        {
            var sources = StreamingSystem.Sources;
            var count = Application.isPlaying ? sources.Count : 0;
            _sourceTable.Resize(count, Application.isPlaying ? "No Streaming Source enabled: zones keep their state." : "Sources are listed in Play Mode.");
            for (var i = 0; i < count; i++)
            {
                var source = sources[i];
                var row = _sourceTable.Row(i);
                if (source == null) continue;
                var position = source.Position;
                row.Set(0, source.name, null);
                row.Set(1, $"{position.x:0}, {position.y:0}, {position.z:0}", "ad-cell--dim");
            }
        }

        #endregion
    }
}
