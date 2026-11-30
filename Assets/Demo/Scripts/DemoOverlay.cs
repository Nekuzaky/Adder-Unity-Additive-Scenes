using System.Collections.Generic;
using UnityEngine;

namespace Nekuzaky.Adder.Demo
{
    /// <summary>Lists what Adder tracks in the corner of the Game view.</summary>
    public sealed class DemoOverlay : MonoBehaviour
    {
        #region Private and Protected

        private readonly List<(string path, SceneState state, int references)> _scenes = new();
        private GUIStyle _style;

        #endregion


        #region Unity API

        private void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, richText = true, padding = new RectOffset(10, 10, 8, 8) };
            Adder.GetScenes(_scenes);

            var text = $"<b>Adder</b>  {(Adder.IsBusy ? $"busy {Adder.Progress:P0}" : "idle")}\n";
            foreach (var (path, state, references) in _scenes)
                text += $"{System.IO.Path.GetFileNameWithoutExtension(path),-16} {Colored(state)}  x{references}\n";

            GUI.Box(new Rect(12f, 12f, 300f, 34f + _scenes.Count * 19f), text, _style);
        }

        #endregion


        #region Tools and Utilities

        private static string Colored(SceneState state) => state switch
        {
            SceneState.Loaded => "<color=#5be37d>Loaded</color>",
            SceneState.Loading => "<color=#ffd24d>Loading</color>",
            SceneState.Unloading => "<color=#ff8a4d>Unloading</color>",
            _ => "<color=#999999>Unloaded</color>",
        };

        #endregion
    }
}
