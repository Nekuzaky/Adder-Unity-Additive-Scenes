using UnityEngine;
using UnityEngine.Events;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// Loads a Scene Set without code: from a boot scene on start, from a door trigger, from a UI button.
    /// </summary>
    [AddComponentMenu("Stackr/Scene Set Loader")]
    public sealed class SceneSetLoader : MonoBehaviour
    {
        #region Public

        public enum Timing
        {
            [Tooltip("Load in Start.")] OnStart,
            [Tooltip("Load every time the component is enabled.")] OnEnable,
            [Tooltip("Load when a collider with the tag enters this object's trigger.")] OnTriggerEnter,
            [Tooltip("Only when Load() is called, from a UI button or a UnityEvent.")] Manual,
        }

        public enum Mode
        {
            [Tooltip("Add the set to what is loaded.")] Additive,
            [Tooltip("Replace every non-persistent set loaded through Stackr with this one.")] Replace,
        }

        [Header("Scenes")]
        [Tooltip("The set to load.")]
        public SceneSet m_sceneSet;

        [Space(10), Header("When")]
        [Tooltip("When the set loads.")]
        public Timing m_timing = Timing.OnStart;

        [Tooltip("Only colliders with this tag start the load (On Trigger Enter). Empty: any collider.")]
        public string m_triggerTag = "Player";

        [Tooltip("Add the set to what is loaded, or replace every non-persistent set with it.")]
        public Mode m_mode = Mode.Additive;

        [Tooltip("Unload the set when this component is disabled or destroyed (Additive mode).")]
        public bool m_unloadOnDisable;

        [Tooltip("Show the Loading Screen (a Loading Screen component must be enabled) until the set is loaded.")]
        public bool m_showLoadingScreen;

        [Tooltip("Fade out, load, fade back in. Empty: no transition. The transition's own option decides whether the Loading Screen shows.")]
        public StackrTransition m_transition;

        [Space(10), Header("Events")]
        [Tooltip("Raised once every scene of the set is loaded.")]
        public UnityEvent m_onLoaded = new();

        /// <summary>The request in flight or done, null before the first load (and until the screen is covered with a transition).</summary>
        public StackrOperation Operation { get; private set; }

        /// <summary>The transition in flight or done, when the loader uses one.</summary>
        public TransitionOperation Transition { get; private set; }

        #endregion


        #region Private and Protected

        private SceneSet _held;
        private bool _holdsSet;
        private bool _ownsReference;
        private int _generation;

        #endregion


        #region Unity API

        private void Start()
        {
            if (m_timing == Timing.OnStart) Load();
        }

        private void OnEnable()
        {
            if (m_timing == Timing.OnEnable) Load();
        }

        private void OnDisable()
        {
            if (m_unloadOnDisable && m_mode == Mode.Additive) Unload();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (m_timing != Timing.OnTriggerEnter || IsHolding()) return;
            if (string.IsNullOrEmpty(m_triggerTag) || other.CompareTag(m_triggerTag)) Load();
        }

        #endregion


        #region Main API

        /// <summary>Loads the set (once: calling it again while the set is held does nothing).</summary>
        public void Load()
        {
            if (m_sceneSet == null || IsHolding()) return;
            if (_holdsSet) Unload();

            var set = m_sceneSet;
            var replace = m_mode == Mode.Replace;
            var generation = ++_generation;
            _held = set;
            _holdsSet = true;
            Operation = null;
            if (m_transition != null)
            {
                Transition = Stackr.Transition(m_transition, () => generation == _generation ? Request(set, replace) : null);
                Transition.Completed += _ => OnCompleted(generation == _generation ? Operation : null);
                return;
            }
            Request(set, replace);
            if (m_showLoadingScreen) LoadingScreen.Track(Operation);
            Operation.Completed += OnCompleted;
        }

        /// <summary>Releases the set loaded by this component.</summary>
        public void Unload()
        {
            if (!_holdsSet) return;
            _holdsSet = false;
            _generation++;
            if (_ownsReference) Operation = Stackr.UnloadOwned(_held);
            else if (Operation != null && Stackr.IsLoaded(_held)) Operation = Stackr.Unload(_held);
            _ownsReference = false;
        }

        #endregion


        #region Tools and Utilities

        private bool IsHolding()
        {
            if (!_holdsSet || _held != m_sceneSet) return false;
            return _ownsReference || Operation == null || !Operation.IsDone || Stackr.IsLoaded(_held);
        }

        private StackrOperation Request(SceneSet set, bool replace)
        {
            _ownsReference = !replace;
            return Operation = replace ? Stackr.SwitchTo(set) : Stackr.LoadOwned(set);
        }

        private void OnCompleted(StackrOperation operation)
        {
            if (this != null && operation != null && !operation.HasFailed) m_onLoaded.Invoke();
        }

        #endregion
    }
}
