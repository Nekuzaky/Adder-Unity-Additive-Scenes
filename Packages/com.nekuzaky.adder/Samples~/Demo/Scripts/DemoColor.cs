using UnityEngine;
using UnityEngine.Rendering;

namespace Nekuzaky.Adder.Demo
{
    /// <summary>
    /// Tints a renderer without creating a material, in every render pipeline. The demo's objects use Unity's default
    /// material, drawn pink by URP and HDRP: under a render pipeline it is replaced by the pipeline's own default.
    /// </summary>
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

            // Players have no editor default material: build one from the pipeline's lit shader. Never in Edit Mode,
            // where the scene would keep a reference to a material that is not saved.
            if (!Application.isPlaying) return null;
            if (_pipelineMaterial != null) return _pipelineMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("HDRP/Lit");
            if (shader == null) return null;
            _pipelineMaterial = new Material(shader) { name = "Adder Demo", hideFlags = HideFlags.DontSave };
            return _pipelineMaterial;
        }

        #endregion
    }
}
