using System.Collections.Generic;
using UnityEngine;

namespace Nekuzaky.Stackr.Editor
{
    internal sealed class PartitionOptions
    {
        #region Public

        public float m_cellSize = 100f;
        public float m_loadDistance = 50f;
        public float m_unloadDistance = 80f;
        public string m_outputFolder = "Assets/Cells";
        public bool m_openGroups = true;
        public bool m_addToBuild = true;
        public bool m_allowBrokenReferences;
        public bool m_generateProxies;
        public readonly List<GameObject> m_keep = new();

        #endregion
    }

    internal sealed class PartitionCell
    {
        #region Public

        public readonly Vector2Int m_coordinates;
        public readonly List<Transform> m_objects = new();
        public Bounds m_bounds;

        public string Label => $"{m_coordinates.x}_{m_coordinates.y}";

        #endregion


        #region Main API

        public PartitionCell(Vector2Int coordinates) => m_coordinates = coordinates;

        #endregion
    }

    internal sealed class PartitionPlan
    {
        #region Public

        public readonly List<PartitionCell> m_cells = new();
        public readonly List<(Transform target, string reason)> m_core = new();
        public readonly List<Transform> m_groups = new();
        public readonly List<string> m_brokenReferences = new();
        public readonly List<string> m_warnings = new();

        public int ObjectCount
        {
            get
            {
                var count = 0;
                foreach (var cell in m_cells) count += cell.m_objects.Count;
                return count;
            }
        }

        #endregion
    }

    internal sealed class PartitionResult
    {
        #region Public

        public string m_error;
        public string m_corePath;
        public SceneSet m_coreSet;
        public readonly List<string> m_cellPaths = new();
        public readonly List<SceneSet> m_sets = new();
        public PartitionPlan m_plan;
        public readonly List<SceneSet> m_proxies = new();

        public bool Succeeded => m_error == null;

        #endregion
    }
}
