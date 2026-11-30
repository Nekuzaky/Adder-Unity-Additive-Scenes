using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder.Editor
{
    /// <summary>
    /// The Map tab: the streaming zones seen from above, with their load and unload distances, which ones are in
    /// range, and the sources with where they are heading. In Edit Mode it shows the zones of the open scenes and
    /// the Scene view camera. Click a zone to select it.
    /// </summary>
    internal sealed class MapView : IStudioView
    {
        #region Public

        public VisualElement Root { get; }

        #endregion


        #region Private and Protected

        private const float Padding = 24f;

        private static readonly Color _boxIn = new(0.22f, 0.66f, 0.44f, 0.55f);
        private static readonly Color _boxOut = new(0.45f, 0.47f, 0.52f, 0.35f);
        private static readonly Color _boxOpen = new(0.36f, 0.65f, 0.84f, 0.45f);
        private static readonly Color _boxProxy = new(0.6f, 0.45f, 0.9f, 0.45f);
        private static readonly Color _loadRing = new(0.38f, 0.75f, 0.52f, 0.5f);
        private static readonly Color _unloadRing = new(0.87f, 0.55f, 0.25f, 0.35f);
        private static readonly Color _source = new(0.95f, 0.95f, 0.97f, 1f);
        private static readonly Color _camera = new(0.36f, 0.65f, 0.84f, 1f);

        private readonly VisualElement _canvas;
        private readonly VisualElement _labels;
        private readonly VisualElement _empty;
        private readonly Label _legend;
        private readonly List<(StreamingZone zone, Rect box, Rect load, Rect unload, bool active, bool proxy)> _zones = new();
        private readonly List<(Vector2 position, Vector2 ahead, bool camera)> _sources = new();
        private readonly List<Label> _labelPool = new();
        private Rect _world;
        private double _nextEditScan;
        private StreamingZone[] _editZones = new StreamingZone[0];

        #endregion


        #region Main API

        public MapView()
        {
            Root = Ui.Box("ad-live");
            _legend = Ui.Help("Green: in range (loaded). Purple: showing its far proxy. Grey: out of range. Blue: set open in the editor. Rings, around the zones in range and the selected one: load (green) and unload (orange) distances. White dots: sources, with where they are heading.");
            Root.Add(_legend);
            _canvas = new VisualElement { style = { flexGrow = 1f, backgroundColor = new Color(0.1f, 0.105f, 0.12f), borderTopLeftRadius = 6f, borderTopRightRadius = 6f, borderBottomLeftRadius = 6f, borderBottomRightRadius = 6f, overflow = Overflow.Hidden } };
            _canvas.generateVisualContent += Draw;
            _canvas.RegisterCallback<ClickEvent>(OnClick);
            _labels = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0f, top = 0f, right = 0f, bottom = 0f } };
            _canvas.Add(_labels);
            Root.Add(_canvas);
            _empty = Ui.Empty(Glyphs.Zone, "No Streaming Zone", "Zones of the open scenes (Edit Mode) or of the running game (Play Mode) appear here, seen from above.");
            Root.Add(_empty);
        }

        public void Refresh()
        {
            Collect();
            Ui.Show(_empty, _zones.Count == 0);
            Ui.Show(_canvas, _zones.Count > 0);
            Ui.Show(_legend, _zones.Count > 0);
            _canvas.MarkDirtyRepaint();
            PlaceLabels();
        }

        public void ProjectChanged() => _nextEditScan = 0;

        #endregion


        #region Tools and Utilities

        private void Collect()
        {
            _zones.Clear();
            _sources.Clear();
            IReadOnlyList<StreamingZone> zones = Application.isPlaying ? StreamingSystem.Zones : EditZones();
            var first = true;
            foreach (var zone in zones)
            {
                if (zone == null) continue;
                var bounds = zone.WorldBounds;
                var box = Flat(bounds, 0f);
                var load = Flat(bounds, zone.m_loadDistance);
                var unload = Flat(bounds, zone.m_unloadDistance);
                var active = Application.isPlaying ? zone.IsInRange : zone.m_sceneSet != null && SceneSetTools.IsOpen(zone.m_sceneSet);
                _zones.Add((zone, box, load, unload, active, Application.isPlaying && !active && zone.HoldsProxy));
                _world = first ? unload : Encapsulate(_world, unload);
                first = false;
            }

            if (Application.isPlaying)
            {
                foreach (var source in StreamingSystem.Sources)
                {
                    if (source == null) continue;
                    _sources.Add((Flat(source.Position), Flat(source.PredictedPosition), false));
                    _world = Encapsulate(_world, new Rect(Flat(source.Position), Vector2.zero));
                }
            }
            else if (SceneView.lastActiveSceneView?.camera != null)
            {
                var position = Flat(SceneView.lastActiveSceneView.camera.transform.position);
                _sources.Add((position, position, true));
            }
        }

        private IReadOnlyList<StreamingZone> EditZones()
        {
            if (EditorApplication.timeSinceStartup < _nextEditScan) return _editZones;
            _nextEditScan = EditorApplication.timeSinceStartup + 1.0;
            _editZones = Object.FindObjectsByType<StreamingZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            return _editZones;
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_zones.Count == 0) return;
            var painter = context.painter2D;
            // Every zone's rings at once overlap into a grid: only the zones that matter now show theirs.
            foreach (var (zone, _, load, unload, active, _) in _zones)
            {
                if (!active && Selection.activeGameObject != zone.gameObject) continue;
                Outline(painter, ToCanvas(unload), _unloadRing);
                Outline(painter, ToCanvas(load), _loadRing);
            }
            foreach (var (zone, box, _, _, active, proxy) in _zones)
            {
                var color = active ? (Application.isPlaying ? _boxIn : _boxOpen) : proxy ? _boxProxy : _boxOut;
                Fill(painter, ToCanvas(box), color);
                if (Selection.activeGameObject == zone.gameObject) Outline(painter, ToCanvas(box), Color.white);
            }
            foreach (var (position, ahead, camera) in _sources)
            {
                var point = ToCanvas(position);
                if (ahead != position)
                {
                    painter.strokeColor = new Color(1f, 1f, 1f, 0.6f);
                    painter.lineWidth = 2f;
                    painter.BeginPath();
                    painter.MoveTo(point);
                    painter.LineTo(ToCanvas(ahead));
                    painter.Stroke();
                }
                painter.fillColor = camera ? _camera : _source;
                painter.BeginPath();
                painter.Arc(point, 5f, 0f, 360f);
                painter.Fill();
            }
        }

        private void PlaceLabels()
        {
            while (_labelPool.Count < _zones.Count)
            {
                var label = new Label { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, fontSize = 10f, color = new Color(0.9f, 0.91f, 0.93f) } };
                _labelPool.Add(label);
                _labels.Add(label);
            }
            for (var i = 0; i < _labelPool.Count; i++)
            {
                var visible = i < _zones.Count;
                Ui.Show(_labelPool[i], visible);
                if (!visible) continue;
                var (zone, box, _, _, _, _) = _zones[i];
                var rect = ToCanvas(box);
                _labelPool[i].text = zone.m_sceneSet != null ? zone.m_sceneSet.name : zone.name;
                _labelPool[i].style.left = rect.xMin + 3f;
                _labelPool[i].style.top = rect.yMin + 2f;
            }
        }

        private void OnClick(ClickEvent click)
        {
            for (var i = _zones.Count - 1; i >= 0; i--)
            {
                if (!ToCanvas(_zones[i].box).Contains(click.localPosition)) continue;
                Selection.activeGameObject = _zones[i].zone.gameObject;
                if (!Application.isPlaying) SceneView.lastActiveSceneView?.Frame(_zones[i].zone.WorldBounds, instant: false);
                return;
            }
        }

        /// <summary>World XZ to canvas pixels: north up, the whole world fitted with a margin, square cells.</summary>
        private Vector2 ToCanvas(Vector2 world)
        {
            var size = _canvas.contentRect.size;
            var span = new Vector2(Mathf.Max(_world.width, 1f), Mathf.Max(_world.height, 1f));
            var scale = Mathf.Min((size.x - Padding * 2f) / span.x, (size.y - Padding * 2f) / span.y);
            var offset = new Vector2((size.x - span.x * scale) * 0.5f, (size.y - span.y * scale) * 0.5f);
            return new Vector2(offset.x + (world.x - _world.xMin) * scale, size.y - (offset.y + (world.y - _world.yMin) * scale));
        }

        private Rect ToCanvas(Rect world)
        {
            var a = ToCanvas(world.min);
            var b = ToCanvas(world.max);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static Vector2 Flat(Vector3 position) => new(position.x, position.z);

        private static Rect Flat(Bounds bounds, float margin) =>
            Rect.MinMaxRect(bounds.min.x - margin, bounds.min.z - margin, bounds.max.x + margin, bounds.max.z + margin);

        private static Rect Encapsulate(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        private static void Fill(Painter2D painter, Rect rect, Color color)
        {
            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(rect.xMin, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax, rect.yMax));
            painter.LineTo(new Vector2(rect.xMin, rect.yMax));
            painter.ClosePath();
            painter.Fill();
        }

        private static void Outline(Painter2D painter, Rect rect, Color color)
        {
            painter.strokeColor = color;
            painter.lineWidth = 1.5f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(rect.xMin, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax, rect.yMax));
            painter.LineTo(new Vector2(rect.xMin, rect.yMax));
            painter.ClosePath();
            painter.Stroke();
        }

        #endregion
    }
}
