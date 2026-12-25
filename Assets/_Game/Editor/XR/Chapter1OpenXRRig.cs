using System;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace CuteDefense.EditorXR
{
    public static class Chapter1OpenXRRig
    {
        const string StartScene = "Assets/_Game/Scenes/START.unity";
        const string HandSamples = "Assets/Samples/XR Hands/1.9.0/HandVisualizer/Prefabs/";
        public static void Configure()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Leave Play Mode before changing rig");
            var scene = EditorSceneManager.OpenScene(StartScene);
            var origin = UnityEngine.Object.FindAnyObjectByType<XROrigin>();
            if (origin == null) throw new InvalidOperationException("Existing XR Origin missing");
            var modality = origin.GetComponentInChildren<XRInputModalityManager>(true);
            if (modality == null || modality.leftController == null || modality.rightController == null) throw new InvalidOperationException("Existing controller/modality references missing");
            var frame = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : origin.transform;
            modality.leftHand = Hand(origin, frame, modality.leftHand, InteractorHandedness.Left, "Left");
            modality.rightHand = Hand(origin, frame, modality.rightHand, InteractorHandedness.Right, "Right");
            EditorUtility.SetDirty(modality);
            PrefabUtility.RecordPrefabInstancePropertyModifications(modality);
            foreach (var gate in origin.GetComponentsInChildren<PicoRuntimeHandGate>(true))
            {
                var data = new SerializedObject(gate);
                var list = data.FindProperty("picoHandBehaviours");
                for (int i = list.arraySize - 1; i >= 0; i--)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == null)
                    {
                        int size = list.arraySize;
                        list.DeleteArrayElementAtIndex(i);
                        if (list.arraySize == size) list.DeleteArrayElementAtIndex(i);
                    }
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(gate);
            }
            int missing = origin.GetComponentsInChildren<Transform>(true).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if (missing != 0) throw new InvalidOperationException("XR Origin still has missing scripts: " + missing);
            if (origin.Camera != null) { origin.Camera.clearFlags = CameraClearFlags.SolidColor; origin.Camera.backgroundColor = Color.clear; }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("CH1_OPENXR_RIG_CONFIGURED: retained controllers/interactors; XR Hands models and modality groups connected");
        }
        static GameObject Hand(XROrigin origin, Transform frame, GameObject previous, InteractorHandedness side, string name)
        {
            var existing = frame.Find("OpenXR " + name + " hand group");
            if (existing != null) return existing.gameObject;
            var interactors = origin.GetComponentsInChildren<NearFarInteractor>(true).Where(i => i.handedness == side &&
                i.transform.parent != null && i.transform.parent.name.Contains("Hand Interactor")).ToArray();
            if (interactors.Length != 1) throw new InvalidOperationException("Expected one existing " + name + " hand interactor, found " + interactors.Length);
            var group = new GameObject("OpenXR " + name + " hand group");
            group.transform.SetParent(frame, false);
            interactors[0].transform.parent.SetParent(group.transform, false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HandSamples + name + " Hand Tracking.prefab");
            if (prefab == null) throw new InvalidOperationException("Imported XR Hands prefab missing for " + name);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group.transform);
            if (visual.GetComponentInChildren<XRHandTrackingEvents>(true) == null) throw new InvalidOperationException("XR Hands tracking events missing");
            // Native PXR_Hand is excluded by the OpenXR mode symbol. Remove its old model instance.
            if (previous != null && previous != group && !group.transform.IsChildOf(previous.transform)) UnityEngine.Object.DestroyImmediate(previous);
            return group;
        }
    }
}
