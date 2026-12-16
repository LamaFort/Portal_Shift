using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

namespace PortalShift
{
    static class AndroidScriptCheck
    {
        [MenuItem("Portal Shift/Verify Android scripts")]
        public static void Run()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Switch to Android first.");
            PrototypeSetup.Verify();
            var settings = new ScriptCompilationSettings
            {
                group = BuildTargetGroup.Android,
                target = BuildTarget.Android,
                options = ScriptCompilationOptions.None
            };
            const string folder = "Library/PortalShiftAndroidCheck";
            Directory.CreateDirectory(folder);
            var result = PlayerBuildInterface.CompilePlayerScripts(settings, folder);
            if (result.assemblies == null || !result.assemblies.Any(path => Path.GetFileName(path) == "Assembly-CSharp.dll"))
                throw new InvalidOperationException("Android gameplay assembly was not compiled.");
            Debug.Log("Portal Shift ANDROID SCRIPT PASS: compiled Android C# player assemblies.");
        }
    }
}
