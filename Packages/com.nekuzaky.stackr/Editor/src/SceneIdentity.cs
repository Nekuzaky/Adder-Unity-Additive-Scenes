using System.Collections.Generic;
using UnityEditor;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class SceneIdentity : AssetPostprocessor
    {
        #region Unity API

        [InitializeOnLoadMethod]
        private static void Install() => SceneReference.PathToGuidResolver = path => AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets);

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            var sets = new List<string>();
            foreach (var path in imported)
            {
                if (path.EndsWith(".asset") && AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(SceneSet)) sets.Add(path);
            }
            if (sets.Count > 0) EditorApplication.delayCall += () => AssignIds(sets);
        }

        #endregion


        #region Main API

        internal static void AssignIds(IReadOnlyList<string> paths)
        {
            var taken = new HashSet<string>();
            var targets = new HashSet<string>(paths);
            var all = SceneSetPaths();
            foreach (var path in all)
            {
                if (!targets.Contains(path)) taken.Add(ReadId(AssetDatabase.LoadAssetAtPath<SceneSet>(path)));
            }

            foreach (var path in paths)
            {
                var set = AssetDatabase.LoadAssetAtPath<SceneSet>(path);
                if (set == null) continue;

                var id = ReadId(set);
                if (!string.IsNullOrEmpty(id) && taken.Add(id)) continue;

                var serialized = new SerializedObject(set);
                id = AssetDatabase.AssetPathToGUID(path);
                serialized.FindProperty("_id").stringValue = id;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                taken.Add(id);
                AssetDatabase.SaveAssetIfDirty(set);
            }
        }

        #endregion


        #region Tools and Utilities

        private static List<string> SceneSetPaths()
        {
            var paths = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(SceneSet))) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            return paths;
        }

        private static string ReadId(SceneSet set) => set != null ? new SerializedObject(set).FindProperty("_id").stringValue : string.Empty;

        #endregion
    }
}
