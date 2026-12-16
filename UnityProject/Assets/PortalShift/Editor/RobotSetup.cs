using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PortalShift
{
    static class RobotSetup
    {
        const string Root = "Assets/PortalShift/Robot";
        const string Model = Root + "/PIP-01.fbx";

        internal static Material PrepareMaterial()
        {
            string materialPath = Root + "/PIP-01.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            var shader = Shader.Find("Standard");
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.shader = shader;
            material.SetFloat("_Metallic", .18f);
            material.SetFloat("_Glossiness", .48f);
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/PIP-01_BaseColor.png");
            EditorUtility.SetDirty(material);
            return material;
        }

        [MenuItem("Portal Shift/Prepare PIP-01")]
        public static void Prepare()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            importer.optimizeGameObjects = false;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = clip.name.Split('|').Last();
                clip.loopTime = clip.name is "Idle" or "Walk";
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.lockRootRotation = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            if (!AssetDatabase.IsValidFolder(Root + "/Resources")) AssetDatabase.CreateFolder(Root, "Resources");
            var material = PrepareMaterial();

            string controllerPath = Root + "/PIP-01.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var machine = controller.layers[0].stateMachine;
            var importedClips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().ToArray();
            foreach (string stateName in new[] { "Idle", "Celebrate", "Walk" })
            {
                var clip = importedClips.SingleOrDefault(item => item.name == stateName);
                if (!clip) throw new InvalidOperationException($"PIP-01 clip missing: {stateName}");
                var state = machine.states.FirstOrDefault(item => item.state.name == stateName).state;
                if (!state) state = machine.AddState(stateName);
                state.motion = clip;
                if (stateName == "Idle") machine.defaultState = state;
                EditorUtility.SetDirty(state);
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var root = new GameObject("PIP-01");
            try
            {
                var visual = UnityEngine.Object.Instantiate(model, root.transform);
                visual.name = "Rig";
                visual.transform.localScale = Vector3.one * .13f;
                var skin = visual.GetComponentInChildren<SkinnedMeshRenderer>();
                if (!skin || skin.bones.Length < 10)
                    throw new InvalidOperationException("PIP-01 skin or skeleton is missing");
                skin.sharedMaterials = Enumerable.Repeat(material, skin.sharedMaterials.Length).ToArray();
                var animator = visual.GetComponent<Animator>();
                if (!animator) animator = visual.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                PrefabUtility.SaveAsPrefabAsset(root, Root + "/Resources/PIP-01.prefab");
                AssetDatabase.SaveAssets();
                Debug.Log($"PIP-01 import PASS: {skin.bones.Length} bones, {importedClips.Length} clips, Idle/Celebrate/Walk.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
