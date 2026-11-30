using UnityEngine;
using UnityEngine.Events;

namespace Nekuzaky.Strata
{
    /// <summary>
    /// Loads a Scene Set without code: from a boot scene on start, from a door trigger, from a UI button.
    /// </summary>
    [AddComponentMenu("Strata/Scene Set Loader")]
    [HelpURL(StrataLinks.Components)]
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
            [Tooltip("Replace every non-persistent set loaded through Strata with this one.")] Replace,
        }

        [Header("Scenes")]
        public SceneSet m_sceneSet;

        [Space(10), Header("When")]
        public Timing m_timing = Timing.OnStart;

        [Tooltip("Only colliders with this tag start the load (On Trigger Enter). Empty: any collider.")]
        public string m_triggerTag = "Player";

        public Mode m_mode = Mode.Additive;

        [Tooltip("Unload the set when this component is disabled or destroyed (Additive mode).")]
        public bool m_unloadOnDisable;

        [Space(10), Header("Events")]
        public UnityEvent m_onLoaded = new();

        /// <summary>The request in flight or done, null before the first load.</summary>
        public StrataOperation Operation { get; private set; }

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
            Operation = m_mode == Mode.Replace ? Strata.SwitchTo(m_sceneSet) : Strata.Load(m_sceneSet);
            Operation.Completed += OnCompleted;
        }

        /// <summary>Releases the set loaded by this component.</summary>
        public void Unload()
        {
            if (!_holdsSet) return;
            _holdsSet = false;
            if (Strata.IsLoaded(m_sceneSet)) Operation = Strata.Unload(m_sceneSet);
        }

        #endregion


        #region Tools and Utilities

        private void OnCompleted(StrataOperation operation)
        {
            if (this != null) m_onLoaded.Invoke();
        }

        #endregion
    }
}
