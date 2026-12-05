using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine.UIElements;

namespace Nekuzaky.Stackr.Editor
{
    internal static class SceneDrop
    {
        #region Main API

        public static void Register(VisualElement target, Action<List<string>> drop)
        {
            target.RegisterCallback<DragUpdatedEvent>(change =>
            {
                if (!HasScenes()) return;
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                target.AddToClassList("ad-drop--hover");
                change.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            target.RegisterCallback<DragPerformEvent>(perform =>
            {
                if (!HasScenes()) return;
                DragAndDrop.AcceptDrag();
                target.RemoveFromClassList("ad-drop--hover");
                perform.StopImmediatePropagation();
                drop(SceneSetWorkflow.ScenePaths(DragAndDrop.objectReferences));
            }, TrickleDown.TrickleDown);
            target.RegisterCallback<DragLeaveEvent>(_ => target.RemoveFromClassList("ad-drop--hover"));
            target.RegisterCallback<DragExitedEvent>(_ => target.RemoveFromClassList("ad-drop--hover"));
        }

        #endregion


        #region Tools and Utilities

        private static bool HasScenes() => SceneSetWorkflow.ScenePaths(DragAndDrop.objectReferences).Count > 0;

        #endregion
    }
}
