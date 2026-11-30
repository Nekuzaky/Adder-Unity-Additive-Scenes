using UnityEngine;
using UnityEngine.Events;

namespace Nekuzaky.Adder
{
    /// <summary>
    /// Loads a Scene Set without code: from a boot scene on start, from a door trigger, from a UI button.
    /// </summary>
    [AddComponentMenu("Adder/Scene Set Loader")]
    [HelpURL(AdderLinks.Components)]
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
            [Tooltip("Replace every non-persistent set loaded through Adder with this one.")] Replace,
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
        public AdderTransition m_transition;

        [Space(10), Header("Events")]
        [Tooltip("Raised once every scene of the set is loaded.")]
        public UnityEvent m_onLoaded = new();

        /// <summary>The request in flight or done, null before the first load (and until the screen is covered with a transition).</summary>
        public AdderOperation Operation { get; private set; }

        /// <summary>The transition in flight or done, when the loader uses one.</summary>
        public TransitionOperation Transition { get; private set; }

        #endregion


        #region Private and Protected

        private bool _holdsSet;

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
            if (m_unloadOnDisable) Unload();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (m_timing != Timing.OnTriggerEnter || _holdsSet) return;
            if (string.IsNullOrEmpty(m_triggerTag) || other.CompareTag(m_triggerTag)) Load();
        }

        #endregion


        #region Main API

        /// <summary>Loads the set (once: calling it again while the set is held does nothing).</summary>
        public void Load()
        {
            if (m_sceneSet == null || _holdsSet) return;
            _holdsSet = true;
            if (m_transition != null)
            {
                var set = m_sceneSet;
                var replace = m_mode == Mode.Replace;
                Transition = Adder.Transition(m_transition, () => Operation = replace ? Adder.SwitchTo(set) : Adder.Load(set));
                Transition.Completed += _ => OnCompleted(Operation);
                return;
            }
            Operation = m_mode == Mode.Replace ? Adder.SwitchTo(m_sceneSet) : Adder.Load(m_sceneSet);
            if (m_showLoadingScreen) LoadingScreen.Track(Operation);
            Operation.Completed += OnCompleted;
        }

        /// <summary>Releases the set loaded by this component.</summary>
        public void Unload()
        {
            if (!_holdsSet) return;
            _holdsSet = false;
            if (Adder.IsLoaded(m_sceneSet)) Operation = Adder.Unload(m_sceneSet);
        }

        #endregion


        #region Tools and Utilities

        private void OnCompleted(AdderOperation operation)
        {
            if (this != null) m_onLoaded.Invoke();
        }

        #endregion
    }
}
