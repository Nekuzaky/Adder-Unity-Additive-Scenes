using System;
using UnityEngine;
using UnityEngine.Events;

namespace Nekuzaky.Strata
{
    /// <summary>
    /// Connects a loading screen to Strata without code: shows it while scenes load, fills a bar with the
    /// progress, hides it once everything is settled.
    /// </summary>
    [AddComponentMenu("Strata/Loading Progress")]
    [HelpURL(StrataLinks.Components)]
    public sealed class LoadingProgress : MonoBehaviour
    {
        #region Public

        [Serializable] public sealed class ProgressEvent : UnityEvent<float> { }

        [Header("Events")]
        [Tooltip("Called when Strata starts loading or unloading. Show the loading screen here.")]
        public UnityEvent m_onStarted = new();

        [Tooltip("Called every frame while busy, with the progress from 0 to 1. Connect a Slider or an Image fill amount.")]
        public ProgressEvent m_onProgress = new();

        [Tooltip("Called once every scene is settled. Hide the loading screen here.")]
        public UnityEvent m_onFinished = new();

        [Space(10), Header("Display")]
        [Tooltip("Keep the screen at least this long, in unscaled seconds, so a fast load does not flash it.")]
        [Min(0f)] public float m_minimumDuration = 0.25f;

        #endregion


        #region Private and Protected

        private bool _shown;
        private float _shownAt;
        private float _lastProgress = -1f;

        #endregion


        #region Unity API

        private void OnEnable()
        {
            _lastProgress = -1f;
            if (Strata.IsBusy) Show();
        }

        private void Update()
        {
            if (Strata.IsBusy && !_shown) Show();
            if (!_shown) return;

            var progress = Strata.IsBusy ? Strata.Progress : 1f;
            if (!Mathf.Approximately(progress, _lastProgress))
            {
                _lastProgress = progress;
                m_onProgress.Invoke(progress);
            }

            if (!Strata.IsBusy && Time.unscaledTime - _shownAt >= m_minimumDuration) Hide();
        }

        #endregion


        #region Tools and Utilities

        private void Show()
        {
            _shown = true;
            _shownAt = Time.unscaledTime;
            m_onStarted.Invoke();
        }

        private void Hide()
        {
            _shown = false;
            _lastProgress = -1f;
            m_onFinished.Invoke();
        }

        #endregion
    }
}
