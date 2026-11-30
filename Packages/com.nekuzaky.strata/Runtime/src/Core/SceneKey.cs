using System;

namespace Nekuzaky.Strata
{
    /// <summary>Holder key for a single scene requested by path, equal by path.</summary>
    internal sealed class SceneKey : IEquatable<SceneKey>
    {
        #region Public

        public readonly string m_path;

        #endregion


        #region Main API

        private SceneKey(string path) => m_path = path;

        public static SceneKey Get(string path) => new(path);

        public bool Equals(SceneKey other) => other is not null && string.Equals(m_path, other.m_path, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is SceneKey other && Equals(other);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(m_path);

        public override string ToString() => m_path;

        #endregion
    }
}
