using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Nekuzaky.Stackr.OpenWorld
{
    [DisallowMultipleComponent]
    public sealed class OpenWorldMaterials : MonoBehaviour
    {
        #region Private and Protected

        private const string BuiltInShader = "Standard";
        private const float DefaultSmoothness = 0.1f;

        private static readonly int _baseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int _color = Shader.PropertyToID("_Color");
        private static readonly int _glossiness = Shader.PropertyToID("_Glossiness");
        private static readonly int _smoothnessId = Shader.PropertyToID("_Smoothness");

        private readonly Dictionary<Material, Material> _converted = new();
        private readonly List<Material> _materials = new();
        private readonly List<Renderer> _renderers = new();
        private Material _template;
        private Shader _shader;

        #endregion


        #region Unity API

        private void OnEnable()
        {
            if (!FindPipelineShader()) return;
            SceneManager.sceneLoaded += OnSceneLoaded;
            for (var i = 0; i < SceneManager.sceneCount; i++) Convert(SceneManager.GetSceneAt(i));
        }

        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnDestroy()
        {
            foreach (var material in _converted.Values) Destroy(material);
            _converted.Clear();
        }

        #endregion


        #region Main API

        public void Convert(Scene scene)
        {
            if (_shader == null || !scene.isLoaded) return;
            foreach (var root in scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(includeInactive: true, _renderers);
                foreach (var target in _renderers) Convert(target);
            }
            _renderers.Clear();
        }

        #endregion


        #region Tools and Utilities

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Convert(scene);

        private void Convert(Renderer target)
        {
            target.GetSharedMaterials(_materials);
            var changed = false;
            for (var i = 0; i < _materials.Count; i++)
            {
                var source = _materials[i];
                if (source == null || source.shader == null || source.shader.name != BuiltInShader) continue;
                _materials[i] = Converted(source);
                changed = true;
            }
            if (changed) target.SetSharedMaterials(_materials);
            _materials.Clear();
        }

        private Material Converted(Material source)
        {
            if (_converted.TryGetValue(source, out var material)) return material;
            material = _template != null ? new Material(_template) : new Material(_shader);
            material.name = source.name;
            material.hideFlags = HideFlags.DontSave;
            var color = source.HasProperty(_color) ? source.GetColor(_color) : Color.white;
            if (material.HasProperty(_baseColor)) material.SetColor(_baseColor, color);
            if (material.HasProperty(_color)) material.SetColor(_color, color);
            var smoothness = source.HasProperty(_glossiness) ? source.GetFloat(_glossiness) : DefaultSmoothness;
            if (material.HasProperty(_smoothnessId)) material.SetFloat(_smoothnessId, smoothness);
            _converted[source] = material;
            return material;
        }

        private bool FindPipelineShader()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline == null) return false;
            _template = pipeline.defaultMaterial;
            _shader = _template != null ? _template.shader : Shader.Find("Universal Render Pipeline/Lit");
            if (_shader == null) _shader = Shader.Find("HDRP/Lit");
            return _shader != null;
        }

        #endregion
    }
}
