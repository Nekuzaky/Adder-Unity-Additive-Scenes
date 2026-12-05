using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    [CustomEditor(typeof(PersistentObject))]
    [CanEditMultipleObjects]
    internal sealed class PersistentObjectEditor : UnityEditor.Editor
    {
        #region Public

        public const string Docs = "persistence.md";

        #endregion


        #region Unity API

        public override VisualElement CreateInspectorGUI()
        {
            var persistent = (PersistentObject)target;
            var root = InspectorKit.Begin(this, "PersistentObject", "Persistent Object", "Keeps this object as the player left it when its scene streams out and back in: active, moved, destroyed, and the state of its IPersistentState components.", Docs);
            root.Add(InspectorKit.Status(() => Status(persistent)));
            root.Add(InspectorKit.Problems(() => Key(persistent), container => BuildProblems(persistent, container)));
            return root;
        }

        #endregion


        #region Main API

        internal static int CountStates(PersistentObject persistent) => persistent.GetComponents<IPersistentState>().Length;

        internal static bool SavesNothing(PersistentObject persistent) =>
            !persistent.m_saveActive && !persistent.m_saveTransform && !persistent.m_rememberDestroyed && !persistent.m_saveComponents;

        #endregion


        #region Tools and Utilities

        private static (string, string, string) Status(PersistentObject persistent)
        {
            if (!Application.isPlaying || persistent == null) return (null, null, null);
            var id = persistent.Id;
            if (Stackr.WorldState.IsDestroyed(id)) return (Glyphs.Unloaded, "Remembered as destroyed", "live");
            return Stackr.WorldState.HasObject(id)
                ? (Glyphs.Persistent, "State remembered: restored when its scene loads", "live")
                : (Glyphs.Persistent, "Nothing remembered yet: captured when its scene unloads", "idle");
        }

        private static string Key(PersistentObject persistent) =>
            persistent == null ? string.Empty : $"{SavesNothing(persistent)}{persistent.m_saveComponents}{CountStates(persistent)}{persistent.gameObject.scene.IsValid()}";

        private static void BuildProblems(PersistentObject persistent, VisualElement container)
        {
            if (persistent == null) return;
            if (SavesNothing(persistent)) container.Add(Ui.Problem("Every option is off: this object keeps nothing."));
            if (!persistent.gameObject.scene.IsValid())
                container.Add(Ui.Problem("Objects saved in a scene are kept: instances spawned at runtime share the prefab's id, so use Stackr.WorldState for them.", tone: "info"));
            var states = CountStates(persistent);
            if (persistent.m_saveComponents && states > 0)
                container.Add(Ui.Problem($"{Ui.Count(states, "component")} with IPersistentState on this object.", tone: "info"));
        }

        #endregion
    }
}
