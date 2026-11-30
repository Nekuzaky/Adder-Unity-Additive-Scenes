using UnityEngine;

namespace Nekuzaky.Strata.Demo
{
    /// <summary>Tints a renderer without creating a material, in every render pipeline.</summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class DemoColor : MonoBehaviour
    {
        #region Public

        [Header("Color")]
        public Color m_color = Color.white;

        #endregion


        #region Private and Protected

        private static readonly int _baseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int _color = Shader.PropertyToID("_Color");

        #endregion


        #region Unity API

        private void Start()
        {
            var block = new MaterialPropertyBlock();
            block.SetColor(_baseColor, m_color);
            block.SetColor(_color, m_color);
            GetComponent<Renderer>().SetPropertyBlock(block);
        }

        #endregion
    }
}
