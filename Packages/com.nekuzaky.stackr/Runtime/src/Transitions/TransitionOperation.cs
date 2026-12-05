using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// A scene change wrapped in a transition: fade out, run the request (with the Loading Screen if asked),
    /// fade back in. Yield or <c>await</c> it; <see cref="Request"/> is the scene request once it started.
    /// </summary>
    public sealed class TransitionOperation : CustomYieldInstruction
    {
        #region Public

        public enum Phase
        {
            Waiting,
            FadingOut,
            Loading,
            RevealingScreen,
            CoveringScreen,
            FadingIn,
            Done,
        }

        /// <summary>Where the transition is: fading out, changing the scenes, fading in, done.</summary>
        public Phase CurrentPhase { get; private set; } = Phase.Waiting;

        /// <summary>True once the screen is uncovered again.</summary>
        public bool IsDone => CurrentPhase == Phase.Done;

        /// <summary>The scene request, null until the screen is covered.</summary>
        public StackrOperation Request { get; private set; }

        /// <summary>The transition asset played.</summary>
        public StackrTransition Transition { get; }

        /// <summary>Progress of the scene request, from 0 to 1 (1 once it is done, while fading back in).</summary>
        public float Progress => Request?.Progress ?? 0f;

        /// <summary>How covered the screen is, from 0 (game visible) to 1 (fully covered), whatever the style.</summary>
        public float Cover { get; private set; }

        /// <summary>Raised once the transition is over. Subscribing to a finished transition calls the handler right away.</summary>
        public event Action<TransitionOperation> Completed
        {
            add
            {
                if (IsDone) value?.Invoke(this);
                else _completed += value;
            }
            remove => _completed -= value;
        }

        public override bool keepWaiting => !IsDone;

        internal bool IsUncovering => CurrentPhase is Phase.RevealingScreen or Phase.FadingIn;

        #endregion


        #region Private and Protected

        private readonly Func<StackrOperation> _start;
        private Action<TransitionOperation> _completed;
        private LoadingScreen _screen;
        private float _phaseTime;
        private float _coveredTime;
        private float _savedTimeScale = 1f;

        #endregion


        #region Main API

        internal TransitionOperation(StackrTransition transition, Func<StackrOperation> start)
        {
            Transition = transition;
            _start = start;
        }

        public Awaiter GetAwaiter() => new(this);

        internal void Tick(float deltaTime)
        {
            if (CurrentPhase == Phase.Waiting) Enter(Phase.FadingOut);
            _phaseTime += deltaTime;
            if (CurrentPhase is Phase.Loading or Phase.RevealingScreen) _coveredTime += deltaTime;
            switch (CurrentPhase)
            {
                case Phase.FadingOut: FadeOut(); break;
                case Phase.Loading: WaitForScenes(); break;
                case Phase.RevealingScreen: Reveal(); break;
                case Phase.CoveringScreen: CoverScreen(); break;
                case Phase.FadingIn: FadeIn(); break;
            }
        }

        public readonly struct Awaiter : INotifyCompletion
        {
            private readonly TransitionOperation _operation;

            public Awaiter(TransitionOperation operation) => _operation = operation;

            public bool IsCompleted => _operation.IsDone;

            public void OnCompleted(Action continuation) => _operation.Completed += _ => continuation();

            public TransitionOperation GetResult() => _operation;
        }

        #endregion


        #region Tools and Utilities

        private void FadeOut()
        {
            Cover = Transition.Ease(Ratio(Transition.m_fadeOutDuration));
            if (Cover < 1f) return;

            if (Transition.m_pauseTime)
            {
                _savedTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            Request = StartRequest();
            _screen = Transition.m_showLoadingScreen && !Request.IsDone ? LoadingScreen.Current : null;
            if (_screen == null)
            {
                Enter(Phase.Loading);
                return;
            }
            _screen.Hold(Request);
            Enter(Phase.RevealingScreen);
        }

        private void Reveal()
        {
            Cover = 1f - Transition.Ease(Ratio(Transition.m_fadeInDuration));
            if (Cover <= 0f) Enter(Phase.Loading);
        }

        private void WaitForScenes()
        {
            var screenDone = _screen == null || !_screen.isActiveAndEnabled || (_screen.Progress >= 0.999f && !_screen.IsWaitingForInput);
            if (!Request.IsDone || !screenDone || _coveredTime < Transition.m_minimumDuration) return;
            Enter(_screen != null ? Phase.CoveringScreen : Phase.FadingIn);
        }

        private void CoverScreen()
        {
            Cover = Transition.Ease(Ratio(Transition.m_fadeOutDuration));
            if (Cover < 1f) return;
            if (_screen != null) _screen.HideImmediately();
            Enter(Phase.FadingIn);
        }

        private void FadeIn()
        {
            if (Transition.m_pauseTime && Time.timeScale == 0f) Time.timeScale = _savedTimeScale;
            Cover = 1f - Transition.Ease(Ratio(Transition.m_fadeInDuration));
            if (Cover > 0f) return;

            Cover = 0f;
            CurrentPhase = Phase.Done;
            var handler = _completed;
            _completed = null;
            try
            {
                handler?.Invoke(this);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private StackrOperation StartRequest()
        {
            try
            {
                return _start() ?? StackrOperation.AlreadyDone;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return StackrOperation.AlreadyDone;
            }
        }

        private void Enter(Phase phase)
        {
            CurrentPhase = phase;
            _phaseTime = 0f;
        }

        private float Ratio(float duration) => duration <= 0f ? 1f : Mathf.Clamp01(_phaseTime / duration);

        #endregion
    }
}
