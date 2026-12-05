using System;
using UnityEngine;

namespace Nekuzaky.Stackr
{
    /// <summary>
    /// A reference to a scene asset that survives renames and moves. The editor stores the scene's GUID and
    /// keeps its path up to date; players use the path, refreshed before every build.
    /// </summary>
    [Serializable]
    public sealed class SceneReference : IEquatable<SceneReference>, ISerializationCallbackReceiver
    {
        #region Public

        /// <summary>The GUID of the scene asset, empty when nothing is assigned.</summary>
        public string Guid => _guid ?? string.Empty;

        /// <summary>The project path of the scene, such as <c>Assets/Levels/Forest.unity</c>.</summary>
        public string Path => ResolvePath();

        /// <summary>The scene's file name without extension.</summary>
        public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);

        /// <summary>True when a scene is assigned.</summary>
        public bool IsValid => !string.IsNullOrEmpty(Path);

        #endregion


        #region Private and Protected

        [SerializeField] private string _guid;
        [SerializeField] private string _path;

        internal static Func<string, string> GuidResolver;
        internal static Func<string, string> PathToGuidResolver;

        #endregion


        #region Main API

        /// <summary>An empty reference, for serialization.</summary>
        public SceneReference() { }

        /// <summary>A reference to the scene at <paramref name="path"/>; the GUID lets it follow the scene when it moves.</summary>
        public SceneReference(string path, string guid = null)
        {
            _path = path;
            _guid = guid;
        }

        /// <summary>Replaces the stored path with the one the editor resolves from the GUID. Returns true if it changed.</summary>
        public bool Refresh()
        {
            var path = ResolvePath();
            if (path == _path) return false;
            _path = path;
            return true;
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize()
        {
#if UNITY_EDITOR
            if (GuidResolver == null || string.IsNullOrEmpty(_guid)) return;
            try
            {
                _path = ResolvePath();
            }
            catch (UnityException)
            {
            }
#endif
        }

        void ISerializationCallbackReceiver.OnAfterDeserialize() { }

        /// <summary>True if both point to the same scene path.</summary>
        public bool Equals(SceneReference other) => other is not null && string.Equals(Path, other.Path, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is SceneReference other && Equals(other);

        public override int GetHashCode() => Path?.GetHashCode() ?? 0;

        public override string ToString() => IsValid ? Path : "(no scene)";

        /// <summary>The scene's path, so a reference can be passed where a path is expected.</summary>
        public static implicit operator string(SceneReference reference) => reference?.Path;

        #endregion


        #region Tools and Utilities

        private string ResolvePath()
        {
            if (GuidResolver == null || string.IsNullOrEmpty(_guid)) return _path ?? string.Empty;

            var resolved = GuidResolver(_guid);
            return string.IsNullOrEmpty(resolved) ? _path ?? string.Empty : resolved;
        }

        #endregion
    }
}
