using UnityEngine;
using UnityEngine.Rendering;

namespace Nekuzaky.Stackr.Demo
{
    [ExecuteAlways, RequireComponent(typeof(Renderer))]
    public sealed class DemoColor : MonoBehaviour
    {
        #region Public

        [Header("Color")]
        public Color m_color = Color.white;

        #endregion


        #region Private and Protected

        private static readonly int _baseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int _color = Shader.PropertyToID("_Color");
        private static Material _pipelineMaterial;

        #endregion


        #region Unity API

        private void OnEnable()
        {
            UsePipelineMaterial();
            Tint();
        }

        private void OnValidate() => Tint();

        #endregion


        #region Tools and Utilities

        private void UsePipelineMaterial()
        {
            var target = GetComponent<Renderer>();
            if (!IsBuiltInDefault(target.sharedMaterial)) return;
            var material = PipelineMaterial();
            if (material != null) target.sharedMaterial = material;
        }

        private void Tint()
        {
            var target = GetComponent<Renderer>();
            if (target == null) return;
            var block = new MaterialPropertyBlock();
            block.SetColor(_baseColor, m_color);
            block.SetColor(_color, m_color);
            target.SetPropertyBlock(block);
        }

        private static bool IsBuiltInDefault(Material material) => material == null || material.shader == null || material.shader.name == "Standard";

        private static Material PipelineMaterial()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline == null) return null;
            if (pipeline.defaultMaterial != null) return pipeline.defaultMaterial;

            if (!Application.isPlaying) return null;
            if (_pipelineMaterial != null) return _pipelineMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("HDRP/Lit");
            if (shader == null) return null;
            _pipelineMaterial = new Material(shader) { name = "Stackr Demo", hideFlags = HideFlags.DontSave };
            return _pipelineMaterial;
        }

        #endregion
    }
}
