using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

namespace Nekuzaky.Stackr.Dev
{
    public static class PlayerCompileCheck
    {
        #region Main API

        public static void Run()
        {
            var settings = new ScriptCompilationSettings { target = BuildTarget.StandaloneWindows64, group = BuildTargetGroup.Standalone };
            var result = PlayerBuildInterface.CompilePlayerScripts(settings, "Temp/StackrPlayerCompile");
            var assemblies = result.assemblies?.ToArray() ?? new string[0];
            var ok = assemblies.Contains("Nekuzaky.Stackr.dll") && !assemblies.Contains("Nekuzaky.Stackr.Editor.dll");
            Debug.Log($"[Stackr] Player compile: {(ok ? "OK" : "FAILED")} ({string.Join(", ", assemblies.Where(a => a.StartsWith("Nekuzaky")))})");
            EditorApplication.Exit(ok ? 0 : 1);
        }

        #endregion
    }
}
