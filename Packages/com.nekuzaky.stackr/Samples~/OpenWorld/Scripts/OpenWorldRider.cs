using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if STACKR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Nekuzaky.Stackr.OpenWorld
{
    public sealed class OpenWorldRider : MonoBehaviour
    {
        #region Public

        [Header("Road")]
        [Tooltip("The loop the rider follows on autopilot, in world space. The height comes from the ground.")]
        public Vector3[] m_path = { };

        [Tooltip("Autopilot speed, in metres per second.")]
        [Min(1f)] public float m_speed = 22f;

        [Space(10), Header("Free Flight")]
        [Tooltip("Speed while you steer, in metres per second.")]
        [Min(1f)] public float m_flightSpeed = 30f;

        [Tooltip("Speed multiplier while Shift is held.")]
        [Min(1f)] public float m_boost = 3f;

        [Tooltip("Turn speed, in degrees per second.")]
        [Min(1f)] public float m_turnSpeed = 90f;

        [Tooltip("Climb speed, in metres per second.")]
        [Min(0f)] public float m_climbSpeed = 25f;

        [Tooltip("Highest altitude above the ground, in metres.")]
        [Min(0f)] public float m_maximumAltitude = 300f;

        [Space(10), Header("Ground")]
        [Tooltip("Height of the rider above the ground, in metres.")]
        public float m_height = 1f;

        [Tooltip("What the rider stands on.")]
        public LayerMask m_ground = ~0;

        [Space(10), Header("Start")]
        [Tooltip("Load the cells around the rider behind the Loading Screen before it moves.")]
        public bool m_waitForStreaming = true;

        [Tooltip("Show the controls in a corner of the screen.")]
        public bool m_showHelp = true;

        public bool IsReady => _ready;

        public bool IsOnRoad => _onRoad;

        public float Altitude => _altitude;

        #endregion


        #region Private and Protected

        private enum Control
        {
            Forward,
            Back,
            Left,
            Right,
            Up,
            Down,
            Boost,
        }

        private const float Lookahead = 14f;
        private const float StartTimeout = 60f;
        private const string RoadHelp = "<b>Open World</b>  autopilot\nWASD or arrows: fly yourself   Q / E: down / up\nShift: faster   F3: debug overlay";
        private const string FlightHelp = "<b>Open World</b>  free flight\nWASD or arrows: fly   Q / E: down / up   Shift: faster\nR: back to the road   F3: debug overlay";

        private readonly List<SceneSet> _startSets = new();
        private float[] _lengths = { };
        private float _total;
        private float _distance;
        private float _altitude;
        private float _ground;
        private bool _onRoad = true;
        private bool _ready;
        private GUIStyle _style;

        #endregion


        #region Unity API

        private void Awake()
        {
            Measure();
            _ground = transform.position.y - m_height;
            if (_total > 0f) _distance = NearestDistance(transform.position);
        }

        private IEnumerator Start()
        {
            if (m_waitForStreaming) yield return LoadAround();
            _ready = true;
        }

        private void Update()
        {
            if (!_ready) return;
            var delta = Time.deltaTime;
            if (IsSteering()) _onRoad = false;
            if (WasRejoinPressed()) Rejoin();

            if (_onRoad && _total > 0f) FollowRoad(delta);
            else Fly(delta);
        }

        private void OnGUI()
        {
            if (!m_showHelp) return;
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, wordWrap = false };
            var area = new Rect(14f, Screen.height - 74f, 640f, 64f);
            GUI.Label(area, _onRoad ? RoadHelp : FlightHelp, _style);
        }

        #endregion


        #region Main API

        public void Rejoin()
        {
            if (_total <= 0f) return;
            _distance = NearestDistance(transform.position);
            _onRoad = true;
        }

        #endregion


        #region Tools and Utilities

        private IEnumerator LoadAround()
        {
            yield return null;
            var position = transform.position;
            foreach (var zone in FindObjectsByType<StreamingZone>(FindObjectsSortMode.None))
            {
                if (zone.m_sceneSet == null || _startSets.Contains(zone.m_sceneSet)) continue;
                var range = zone.LoadDistance;
                if (zone.WorldBounds.SqrDistance(position) > range * range) continue;
                _startSets.Add(zone.m_sceneSet);
                LoadingScreen.Track(Stackr.Load(zone.m_sceneSet));
            }

            var giveUpAt = Time.realtimeSinceStartup + StartTimeout;
            while (!AllReady() && Time.realtimeSinceStartup < giveUpAt) yield return null;
            foreach (var set in _startSets) Stackr.Unload(set);
            _startSets.Clear();
            if (TryGround(transform.position, out var ground)) _ground = ground;
        }

        private bool AllReady()
        {
            foreach (var set in _startSets)
            {
                if (!Stackr.IsReady(set)) return false;
            }
            return true;
        }

        private void FollowRoad(float delta)
        {
            _distance = Mathf.Repeat(_distance + m_speed * delta, _total);
            _altitude = Mathf.MoveTowards(_altitude, 0f, m_climbSpeed * delta);
            var point = PointAt(_distance);
            var direction = PointAt(_distance + Lookahead) - point;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.01f)
            {
                var facing = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, facing, 1f - Mathf.Exp(-4f * delta));
            }
            Place(point, delta);
        }

        private void Fly(float delta)
        {
            var turn = Axis(Control.Right, Control.Left);
            var move = Axis(Control.Forward, Control.Back);
            var climb = Axis(Control.Up, Control.Down);
            var speed = m_flightSpeed * (IsHeld(Control.Boost) ? m_boost : 1f);

            transform.Rotate(0f, turn * m_turnSpeed * delta, 0f, Space.World);
            _altitude = Mathf.Clamp(_altitude + climb * m_climbSpeed * (IsHeld(Control.Boost) ? m_boost : 1f) * delta, 0f, m_maximumAltitude);
            var forward = transform.forward;
            forward.y = 0f;
            Place(transform.position + forward.normalized * (move * speed * delta), delta);
        }

        private void Place(Vector3 target, float delta)
        {
            if (TryGround(target, out var ground)) _ground = ground;
            var height = _ground + m_height + _altitude;
            var y = Mathf.Lerp(transform.position.y, height, 1f - Mathf.Exp(-8f * delta));
            transform.position = new Vector3(target.x, Mathf.Max(y, _ground + m_height), target.z);
        }

        private bool TryGround(Vector3 position, out float height)
        {
            var origin = new Vector3(position.x, 2000f, position.z);
            if (Physics.Raycast(origin, Vector3.down, out var hit, 4000f, m_ground, QueryTriggerInteraction.Ignore))
            {
                height = hit.point.y;
                return true;
            }
            height = 0f;
            return false;
        }

        private void Measure()
        {
            var count = m_path?.Length ?? 0;
            _lengths = new float[count + 1];
            _total = 0f;
            if (count < 2) return;
            for (var i = 0; i < count; i++)
            {
                _lengths[i] = _total;
                _total += Flat(m_path[(i + 1) % count] - m_path[i]).magnitude;
            }
            _lengths[count] = _total;
        }

        private Vector3 PointAt(float distance)
        {
            distance = Mathf.Repeat(distance, _total);
            var count = m_path.Length;
            var low = 0;
            var high = count;
            while (high - low > 1)
            {
                var middle = (low + high) / 2;
                if (_lengths[middle] <= distance) low = middle;
                else high = middle;
            }
            var span = _lengths[low + 1] - _lengths[low];
            var t = span > 0f ? (distance - _lengths[low]) / span : 0f;
            return Vector3.Lerp(m_path[low], m_path[(low + 1) % count], t);
        }

        private float NearestDistance(Vector3 position)
        {
            var best = 0f;
            var bestSqr = float.MaxValue;
            for (var i = 0; i < m_path.Length; i++)
            {
                var sqr = Flat(m_path[i] - position).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = _lengths[i];
            }
            return best;
        }

        private static Vector3 Flat(Vector3 value) => new(value.x, 0f, value.z);

        private static float Axis(Control positive, Control negative) => (IsHeld(positive) ? 1f : 0f) - (IsHeld(negative) ? 1f : 0f);

        private static bool IsSteering() =>
            IsHeld(Control.Forward) || IsHeld(Control.Back) || IsHeld(Control.Left) || IsHeld(Control.Right) || IsHeld(Control.Up) || IsHeld(Control.Down);

        private static bool IsHeld(Control control)
        {
#if STACKR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            return control switch
            {
                Control.Forward => keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed,
                Control.Back => keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed,
                Control.Left => keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed,
                Control.Right => keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed,
                Control.Up => keyboard.eKey.isPressed || keyboard.pageUpKey.isPressed,
                Control.Down => keyboard.qKey.isPressed || keyboard.pageDownKey.isPressed,
                Control.Boost => keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed,
                _ => false,
            };
#elif ENABLE_LEGACY_INPUT_MANAGER
            return control switch
            {
                Control.Forward => Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow),
                Control.Back => Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow),
                Control.Left => Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow),
                Control.Right => Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow),
                Control.Up => Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.PageUp),
                Control.Down => Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.PageDown),
                Control.Boost => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift),
                _ => false,
            };
#else
            return false;
#endif
        }

        private static bool WasRejoinPressed()
        {
#if STACKR_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            return keyboard != null && keyboard.rKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.R);
#else
            return false;
#endif
        }

        #endregion
    }
}
