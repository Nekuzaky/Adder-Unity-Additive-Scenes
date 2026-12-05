using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Examples
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class LoadingBar : MonoBehaviour
    {
        #region Public

        [Header("Look")]
        [Tooltip("The text above the bar.")]
        public string m_title = "Loading";

        #endregion


        #region Private and Protected

        private ProgressBar _bar;

        #endregion


        #region Unity API

        private void OnEnable()
        {
            _bar = new ProgressBar { title = m_title, lowValue = 0f, highValue = 1f };
            _bar.style.width = Length.Percent(40f);
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;
            root.Add(_bar);
            Stackr.BusyChanged += OnBusyChanged;
            OnBusyChanged(Stackr.IsBusy);
        }

        private void OnDisable()
        {
            Stackr.BusyChanged -= OnBusyChanged;
            _bar?.RemoveFromHierarchy();
        }

        private void Update()
        {
            if (Stackr.IsBusy) _bar.value = Stackr.Progress;
        }

        #endregion


        #region Tools and Utilities

        private void OnBusyChanged(bool busy) => _bar.style.display = busy ? DisplayStyle.Flex : DisplayStyle.None;

        #endregion
    }
}
