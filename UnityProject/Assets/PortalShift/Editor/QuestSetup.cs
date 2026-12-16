using System;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.CompositionLayers;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.Meta;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace PortalShift
{
    static class QuestSetup
    {
        [MenuItem("Portal Shift/Configure Quest prototype")]
        public static void Configure()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new InvalidOperationException("Install Unity Android Build Support before configuring Quest.");
            const BuildTargetGroup android = BuildTargetGroup.Android;
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,
                    out XRGeneralSettingsPerBuildTarget general))
            {
                general = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(general, "Assets/PortalShift/AndroidXRSettings.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, general, true);
            }
            if (!general.HasManagerSettingsForBuildTarget(android))
                general.CreateDefaultManagerSettingsForBuildTarget(android);
            var manager = general.ManagerSettingsForBuildTarget(android);
            if (!XRPackageMetadataStore.AssignLoader(manager, typeof(OpenXRLoader).FullName, android))
                throw new InvalidOperationException("Could not assign Android OpenXR loader");

            FeatureHelpers.RefreshFeatures(android);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(android);
            var quest = Enable<MetaQuestFeature>(settings);
            quest.ForceRemoveInternetPermission = true;
            Enable<OpenXRCompositionLayersFeature>(settings);
            Enable<ARSessionFeature>(settings);
            Enable<ARCameraFeature>(settings);
            Enable<HandTracking>(settings);
            Enable<HandInteractionProfile>(settings);

            var targets = new SerializedObject(quest);
            var devices = targets.FindProperty("targetDevices");
            for (int i = 0; i < devices.arraySize; i++)
            {
                var device = devices.GetArrayElementAtIndex(i);
                string name = device.FindPropertyRelative("manifestName").stringValue;
                device.FindPropertyRelative("enabled").boolValue = name is "quest2" or "eureka";
            }
            targets.ApplyModifiedPropertiesWithoutUndo();
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.portalshift.mr");
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(quest);
            AssetDatabase.SaveAssets();
            Debug.Log("Portal Shift Quest configuration saved.");
        }

        static T Enable<T>(OpenXRSettings settings) where T : OpenXRFeature
        {
            var feature = settings.GetFeature<T>();
            if (!feature) throw new InvalidOperationException($"Missing Android OpenXR feature {typeof(T).Name}");
            feature.enabled = true;
            EditorUtility.SetDirty(feature);
            return feature;
        }
    }
}
