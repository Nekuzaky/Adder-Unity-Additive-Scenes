using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

namespace Nekuzaky.Strata.Dev
{
    /// <summary>
    /// Compiles the player scripts (no editor assemblies) to prove the runtime does not depend on the editor.
    /// Batch mode: -executeMethod Nekuzaky.Strata.Dev.PlayerCompileCheck.Run
    /// </summary>
    public static class PlayerCompileCheck
    {
        #region Main API

        public static void Run()
        {
            var settings = new ScriptCompilationSettings { target = BuildTarget.StandaloneWindows64, group = BuildTargetGroup.Standalone };
            var result = PlayerBuildInterface.CompilePlayerScripts(settings, "Temp/StrataPlayerCompile");
            var assemblies = result.assemblies?.ToArray() ?? new string[0];
            var ok = assemblies.Contains("Nekuzaky.Strata.dll") && !assemblies.Contains("Nekuzaky.Strata.Editor.dll");
            Debug.Log($"[Strata] Player compile: {(ok ? "OK" : "FAILED")} ({string.Join(", ", assemblies.Where(a => a.StartsWith("Nekuzaky")))})");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        #endregion
    }
}
