using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine.XR.OpenXR;

namespace PortalShift
{
    // OpenXR 1.16 preloads settings at order 0 even without a loader. The Standalone
    // asset references Meta features whose assembly only exists on Android/Editor.
    // Leave the source assets and any enabled XR targets alone.
    sealed class PreviewBuildSettings : IPreprocessBuildWithReport
    {
        public int callbackOrder => 1;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platformGroup != BuildTargetGroup.Standalone) return;
            var xr = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            if (xr && xr.Manager && xr.Manager.activeLoaders.Count > 0) return;

            var preloads = PlayerSettings.GetPreloadedAssets();
            var preview = Array.FindAll(preloads, asset => !(asset is OpenXRSettings));
            if (preview.Length == preloads.Length) return;
            PlayerSettings.SetPreloadedAssets(preview);
            UnityEngine.Debug.Log("Portal Shift preview: excluded unused OpenXR settings from player preloads.");
        }
    }

    static class CampaignBuild
    {
        const string Scene = "Assets/PortalShift/Prototype.unity";

        [MenuItem("Portal Shift/Build macOS preview")]
        public static void BuildMac() => Build(BuildTarget.StandaloneOSX, "Builds/macOS/Portal Shift MR.app");

        [MenuItem("Portal Shift/Build Windows preview")]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/Portal Shift MR.exe");

        [MenuItem("Portal Shift/Build Quest APK")]
        public static void BuildQuest()
        {
            QuestSetup.Configure();
            Build(BuildTarget.Android, "Builds/Quest/PortalShiftMR.apk");
        }

        static void Build(BuildTarget target, string path)
        {
            if (EditorUserBuildSettings.activeBuildTarget != target)
                throw new InvalidOperationException($"Switch the active build target to {target} before building.");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new[] { Scene }, path, target, BuildOptions.StrictMode);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"{target} build finished with {report.summary.result}");
            UnityEngine.Debug.Log($"Portal Shift BUILD PASS: {target}, {report.summary.totalSize} bytes.");
        }

        public static void VerifyAndBuildMac()
        {
            PrototypeSetup.Verify();
            BuildMac();
        }
    }
}
