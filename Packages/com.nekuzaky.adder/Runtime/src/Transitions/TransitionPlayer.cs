using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Plays transitions one after the other and draws their fade on a full-screen UI Toolkit element, above the
    /// Loading Screen. Ticked by Adder's runner in unscaled time.
    /// </summary>
    internal static class TransitionPlayer
    {
        #region Public

        public static TransitionOperation Current => _queue.Count > 0 ? _queue[0] : null;

        #endregion


        #region Private and Protected

        private static readonly List<TransitionOperation> _queue = new();
        private static UIDocument _document;
        private static VisualElement _fader;
        private static bool _warned;

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Clear();

        #endregion


        #region Main API

        public static void Clear()
        {
            _queue.Clear();
            _document = null;
            _fader = null;
            _warned = false;
        }

        public static TransitionOperation Play(AdderTransition transition, Func<AdderOperation> start)
        {
            transition = transition != null ? transition : Default();
            var operation = new TransitionOperation(transition, start);
            _queue.Add(operation);
            return operation;
        }

        /// <summary>Advances the current transition. <paramref name="host"/> carries the fader in Play Mode (null in tests).</summary>
        public static void Tick(float deltaTime, GameObject host)
        {
            if (_queue.Count == 0)
            {
                if (_fader != null && _fader.resolvedStyle.opacity > 0f) Draw(0f, Color.black);
                return;
            }

            var current = _queue[0];
            current.Tick(deltaTime);
            if (host != null) Draw(current.Cover, current.Transition.m_color, host);
            if (current.IsDone) _queue.RemoveAt(0);
        }

        #endregion


        #region Tools and Utilities

        private static AdderTransition Default()
        {
            var configured = AdderProjectSettings.Instance?.m_defaultTransition;
            return configured != null ? configured : AdderTransition.Fade();
        }

        private static void Draw(float cover, Color color, GameObject host = null)
        {
            if (_fader == null && (host == null || !CreateFader(host))) return;
            _fader.style.backgroundColor = color;
            _fader.style.opacity = cover;
            _fader.style.display = cover > 0f ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static bool CreateFader(GameObject host)
        {
            var panel = AdderProjectSettings.Instance?.m_panelSettings;
            if (panel == null && LoadingScreen.Current != null) panel = LoadingScreen.Current.m_panelSettings;
            if (panel == null)
            {
                if (!_warned) Debug.LogWarning("[Adder] Transitions have no panel to draw their fade on: set Panel Settings in Project Settings > Adder. The scenes still change, without the fade.");
                _warned = true;
                return false;
            }

            _document = host.AddComponent<UIDocument>();
            _document.panelSettings = panel;
            _document.sortingOrder = 2000f;
            _fader = new VisualElement { name = "adder-fader", pickingMode = PickingMode.Position };
            _fader.style.position = Position.Absolute;
            _fader.style.left = 0f;
            _fader.style.right = 0f;
            _fader.style.top = 0f;
            _fader.style.bottom = 0f;
            _document.rootVisualElement.Add(_fader);
            return true;
        }

        #endregion
    }
}
