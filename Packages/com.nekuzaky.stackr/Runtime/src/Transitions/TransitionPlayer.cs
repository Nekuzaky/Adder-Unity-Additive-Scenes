using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr
{
    internal static class TransitionPlayer
    {
        #region Public

        public static TransitionOperation Current => _queue.Count > 0 ? _queue[0] : null;

        #endregion


        #region Private and Protected

        private static readonly List<TransitionOperation> _queue = new();
        private static UIDocument _document;
        private static VisualElement _fader;
        private static VisualElement _shape;
        private static VisualElement _overlay;
        private static Image _image;
        private static VisualElement _content;
        private static StackrTransition _drawn;
        private static StackrTransition.Style _drawnStyle;
        private static Texture2D _drawnImage;
        private static VisualTreeAsset _drawnContent;
        private static bool _visible;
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
            _shape = null;
            _overlay = null;
            _image = null;
            _content = null;
            _drawn = null;
            _drawnImage = null;
            _drawnContent = null;
            _visible = false;
            _warned = false;
        }

        public static TransitionOperation Play(StackrTransition transition, Func<StackrOperation> start)
        {
            transition = transition != null ? transition : Default();
            var operation = new TransitionOperation(transition, start);
            _queue.Add(operation);
            return operation;
        }

        public static void Tick(float deltaTime, GameObject host)
        {
            if (_queue.Count == 0)
            {
                if (_visible) Hide();
                return;
            }

            var current = _queue[0];
            current.Tick(deltaTime);
            if (host != null) Draw(current.Transition, current.Cover, current.IsUncovering, host);
            if (current.IsDone) _queue.RemoveAt(0);
        }

        #endregion


        #region Tools and Utilities

        private static StackrTransition Default()
        {
            var configured = StackrProjectSettings.Instance?.m_defaultTransition;
            return configured != null ? configured : StackrTransition.Fade();
        }

        private static void Hide()
        {
            _visible = false;
            if (_fader != null) _fader.style.display = DisplayStyle.None;
        }

        private static void Draw(StackrTransition transition, float cover, bool uncovering, GameObject host)
        {
            if (_fader == null && !CreateFader(host)) return;
            if (transition != _drawn || transition.m_style != _drawnStyle || transition.m_image != _drawnImage || transition.m_content != _drawnContent) Configure(transition);

            _visible = cover > 0f;
            _fader.style.display = _visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_visible) return;

            var fade = transition.m_style == StackrTransition.Style.Fade;
            _fader.style.opacity = fade ? cover : 1f;
            _overlay.style.opacity = fade ? 1f : cover;
            _image.style.width = Length.Percent(transition.m_imageSize * 100f);
            _image.style.height = Length.Percent(transition.m_imageSize * 100f);
            switch (transition.m_style)
            {
                case StackrTransition.Style.Wipe: DrawWipe(transition, cover, uncovering); break;
                case StackrTransition.Style.Circle: DrawCircle(transition, cover); break;
                default: _shape.style.backgroundColor = transition.m_color; break;
            }
        }

        private static void DrawWipe(StackrTransition transition, float cover, bool uncovering)
        {
            var offset = StackrTransition.WipeOffset(transition.m_direction, cover, uncovering);
            _shape.style.backgroundColor = transition.m_color;
            _shape.style.translate = new Translate(Length.Percent(offset.x * 100f), Length.Percent(offset.y * 100f));
        }

        private static void DrawCircle(StackrTransition transition, float cover)
        {
            var size = _fader.layout;
            if (float.IsNaN(size.width) || float.IsNaN(size.height) || size.width <= 0f || size.height <= 0f)
            {
                _fader.style.opacity = cover;
                _shape.style.backgroundColor = transition.m_color;
                return;
            }

            var outer = StackrTransition.CircleOuterRadius(size.width, size.height);
            var ring = outer - StackrTransition.CircleHoleRadius(cover, outer);
            _shape.style.backgroundColor = Color.clear;
            _shape.style.left = size.width * 0.5f - outer;
            _shape.style.top = size.height * 0.5f - outer;
            _shape.style.width = outer * 2f;
            _shape.style.height = outer * 2f;
            SetRadius(_shape, outer);
            _shape.style.borderTopWidth = ring;
            _shape.style.borderBottomWidth = ring;
            _shape.style.borderLeftWidth = ring;
            _shape.style.borderRightWidth = ring;
            _shape.style.borderTopColor = transition.m_color;
            _shape.style.borderBottomColor = transition.m_color;
            _shape.style.borderLeftColor = transition.m_color;
            _shape.style.borderRightColor = transition.m_color;
        }

        private static void Configure(StackrTransition transition)
        {
            _drawn = transition;
            _drawnStyle = transition.m_style;
            _drawnImage = transition.m_image;
            _drawnContent = transition.m_content;

            Stretch(_shape);
            _shape.style.width = StyleKeyword.Null;
            _shape.style.height = StyleKeyword.Null;
            _shape.style.translate = StyleKeyword.Null;
            _shape.style.borderTopWidth = 0f;
            _shape.style.borderBottomWidth = 0f;
            _shape.style.borderLeftWidth = 0f;
            _shape.style.borderRightWidth = 0f;
            SetRadius(_shape, 0f);
            if (transition.m_style == StackrTransition.Style.Circle)
            {
                _shape.style.right = StyleKeyword.Null;
                _shape.style.bottom = StyleKeyword.Null;
            }

            _image.image = transition.m_image;
            _image.style.display = transition.m_image != null ? DisplayStyle.Flex : DisplayStyle.None;
            _content.Clear();
            if (transition.m_content != null) transition.m_content.CloneTree(_content);
        }

        private static bool CreateFader(GameObject host)
        {
            var panel = StackrProjectSettings.Instance?.m_panelSettings;
            if (panel == null && LoadingScreen.Current != null) panel = LoadingScreen.Current.m_panelSettings;
            if (panel == null)
            {
                if (!_warned) Debug.LogWarning("[Stackr] Transitions have no panel to draw on: set Panel Settings in Project Settings > Stackr. The scenes still change, without the transition.");
                _warned = true;
                return false;
            }

            _document = host.AddComponent<UIDocument>();
            _document.panelSettings = panel;
            _document.sortingOrder = 2000f;
            _fader = new VisualElement { name = "stackr-fader", pickingMode = PickingMode.Position };
            Stretch(_fader);
            _fader.style.overflow = Overflow.Hidden;
            _shape = new VisualElement { name = "stackr-fader-shape", pickingMode = PickingMode.Ignore };
            _fader.Add(_shape);
            _overlay = new VisualElement { name = "stackr-fader-overlay", pickingMode = PickingMode.Ignore };
            Stretch(_overlay);
            _overlay.style.alignItems = Align.Center;
            _overlay.style.justifyContent = Justify.Center;
            _image = new Image { name = "stackr-fader-image", scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            _overlay.Add(_image);
            _content = new VisualElement { name = "stackr-fader-content", pickingMode = PickingMode.Ignore };
            Stretch(_content);
            _overlay.Add(_content);
            _fader.Add(_overlay);
            _document.rootVisualElement.Add(_fader);
            _drawn = null;
            return true;
        }

        private static void Stretch(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = 0f;
            element.style.right = 0f;
            element.style.top = 0f;
            element.style.bottom = 0f;
        }

        private static void SetRadius(VisualElement element, float radius)
        {
            element.style.borderTopLeftRadius = radius;
            element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = radius;
            element.style.borderBottomRightRadius = radius;
        }

        #endregion
    }
}
