using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// Project-wide Stackr settings, edited in Project Settings > Stackr and stored in a Resources folder so
    /// players read them too: scheduling defaults, the boot set loaded at start, the panel transitions draw on,
    /// and the catalog of every Scene Set (so saves can find sets by id in a build).
    /// </summary>
    public sealed class StackrProjectSettings : ScriptableObject
    {
        #region Public

        /// <summary>The name the settings asset is loaded by, from a Resources folder.</summary>
        public const string ResourceName = "StackrProjectSettings";
        /// <summary>Where the editor creates the settings asset.</summary>
        public const string DefaultAssetPath = "Assets/Settings/Resources/StackrProjectSettings.asset";

        [Header("Scheduling")]
        [Tooltip("Defaults of Stackr.Settings when the game starts.")]
        public StackrSettings m_scheduling = new();

        [Space(10), Header("Startup")]
        [Tooltip("The persistent set with the player, cameras, managers and UI. Loaded when the game starts if Load Boot Set On Start is on.")]
        public SceneSet m_bootSet;

        [Tooltip("Load the boot set when the game starts, in players and in Play Mode. Press Play from any level scene: the boot set comes with it.")]
        public bool m_loadBootSetOnStart = true;

        [Space(10), Header("Presentation")]
        [Tooltip("UI Toolkit panel used by transitions (fades) and by default by Loading Screens.")]
        public PanelSettings m_panelSettings;

        [Tooltip("Transition used by Scene Set Loaders and Stackr.SwitchTo(set, transition: null) when they ask for the default one.")]
        public StackrTransition m_defaultTransition;

        [Space(10), Header("Catalog")]
        [Tooltip("Every Scene Set of the project, kept up to date by the editor. Lets Stackr.Find and saves resolve sets in a build.")]
        public SceneSet[] m_catalog = Array.Empty<SceneSet>();

        /// <summary>The settings asset, or null if the project has none (Project Settings > Stackr creates it).</summary>
        public static StackrProjectSettings Instance
        {
            get
            {
                if (!_searched)
                {
                    _instance = Resources.Load<StackrProjectSettings>(ResourceName);
                    _searched = true;
                }
                return _instance;
            }
        }

        #endregion


        #region Private and Protected

        private static StackrProjectSettings _instance;
        private static bool _searched;

        #endregion


        #region Unity API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _searched = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var settings = Instance;
            if (settings == null || !settings.m_loadBootSetOnStart || settings.m_bootSet == null) return;
            Stackr.Load(settings.m_bootSet, LoadPriority.High);
        }

        #endregion


        #region Main API

        /// <summary>A copy of the project's scheduling defaults, or the built-in defaults.</summary>
        public static StackrSettings CreateRuntimeSettings()
        {
            var settings = Instance;
            return settings != null && settings.m_scheduling != null ? JsonUtility.FromJson<StackrSettings>(JsonUtility.ToJson(settings.m_scheduling)) : new StackrSettings();
        }

        internal static void SetInstance(StackrProjectSettings settings)
        {
            _instance = settings;
            _searched = true;
        }

        #endregion
    }
}
