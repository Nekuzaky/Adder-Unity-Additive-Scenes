using UnityEngine;

namespace Nekuzaky.Stackr.Examples
{
    public sealed class LevelButton : MonoBehaviour
    {
        #region Public

        [Header("Level")]
        [Tooltip("The level to go to.")]
        public SceneSet m_level;

        [Space(10), Header("Transition")]
        [Tooltip("The fade to play. Empty: the Default Transition of Project Settings > Stackr.")]
        public StackrTransition m_fade;

        #endregion


        #region Main API

        public async void Play()
        {
            await Stackr.SwitchTo(m_level, m_fade);
            Debug.Log($"{m_level.name} is ready.");
        }

        #endregion
    }
}
