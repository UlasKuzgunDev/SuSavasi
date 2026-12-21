#if !UNITY_SERVER
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WaterWar.Art.Editor
{
    // Look-dev experiment: imports the four stylized HQ jump takes (ArtSource/LookDev/CharacterHQ/build_hq_jump.py) the same way as HQ_Run
    // (Humanoid, avatar copied from SplashKid, root rotation and Y baked as Original, no root motion), adds the JumpStart -> JumpAir -> Land
    // states to AC_PlayerHQ, and places a fourth kid that loops HQ_JumpPreview (AC_HQJumpPreview). AC_Player is never modified. Re-runnable.
    // The AC_PlayerHQ jump states are a template: nothing in the game sets "Jump" or "IsGrounded" yet (see docs/assets.md, HQ character).
    public static class LookDevCharacterHQJumpImporter
    {
        public const string JumpTrigger = "Jump";
        public const string GroundedBool = "IsGrounded";
        public const string LocomotionState = "Locomotion";
        public const string PreviewControllerPath = LookDevCharacterHQGripCreator.AnimationsFolder + "/AC_HQJumpPreview.controller";
        public const string PreviewKidName = "SplashKid_Pink_JumpPreview";
        const string PreviewState = "JumpPreview";
        static readonly Vector3 PreviewKidPosition = new Vector3(14.1f, 0f, 0f);
        const float PreviewKidYaw = 180f;

        // Clip name, fbx name, loops.
        public static readonly (string Name, bool Loop)[] Takes =
        {
            ("HQ_JumpStart", false),
            ("HQ_JumpAir", true),
            ("HQ_Land", false),
            ("HQ_JumpPreview", true),
        };

        public static string FbxPath(string clipName) => LookDevCharacterHQGripCreator.AnimationsFolder + "/" + clipName + ".fbx";

        // Batch entry: clips, AC_PlayerHQ states, preview controller, then the scene kid.
        public static void BuildAll()
        {
            ImportJump();
            PlacePreviewKid();
        }

        [MenuItem("Tools/Art/Import HQ Jump Takes (LookDev)")]
        public static void ImportJump()
        {
            foreach (var (name, loop) in Takes)
            {
                if (!LookDevCharacterHQRunImporter.ConfigureImporter(FbxPath(name), name, loop))
                    return;
            }
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(LookDevCharacterHQGripCreator.ControllerPath);
            if (controller == null)
            {
                Debug.LogError("Import HQ Jump: AC_PlayerHQ is missing. Run Tools/Art/Create HQ Character Grip (LookDev) first.");
                return;
            }
            EnsureJumpStates(controller);
            EnsurePreviewController();
            AssetDatabase.SaveAssets();
            Debug.Log("Import HQ Jump: done.");
        }

        public static AnimationClip LoadClip(string clipName)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(FbxPath(clipName)))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    return clip;
            }
            return null;
        }

        static void EnsureParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            foreach (var parameter in controller.parameters)
            {
                if (parameter.name == name)
                    return;
            }
            controller.AddParameter(name, type);
        }

        static AnimatorState EnsureState(AnimatorStateMachine machine, string name, AnimationClip clip, bool writeDefaults)
        {
            AnimatorState state = null;
            foreach (var child in machine.states)
            {
                if (child.state.name == name)
                    state = child.state;
            }
            if (state == null)
                state = machine.AddState(name);
            state.motion = clip;
            state.writeDefaultValues = writeDefaults;
            return state;
        }

        static void ClearTransitions(AnimatorState state)
        {
            foreach (var transition in state.transitions)
                state.RemoveTransition(transition);
        }

        // Jump trigger and IsGrounded bool, states JumpStart -> JumpAir -> Land -> Locomotion. Transitions are rebuilt each run so the result is deterministic.
        static void EnsureJumpStates(AnimatorController controller)
        {
            var machine = controller.layers[0].stateMachine;
            AnimatorState locomotion = null;
            foreach (var child in machine.states)
            {
                if (child.state.name == LocomotionState)
                    locomotion = child.state;
            }
            if (locomotion == null)
            {
                Debug.LogError($"Import HQ Jump: no {LocomotionState} state in the base layer of AC_PlayerHQ.");
                return;
            }
            EnsureParameter(controller, JumpTrigger, AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, GroundedBool, AnimatorControllerParameterType.Bool);

            var startClip = LoadClip("HQ_JumpStart");
            var airClip = LoadClip("HQ_JumpAir");
            var landClip = LoadClip("HQ_Land");
            if (startClip == null || airClip == null || landClip == null)
            {
                Debug.LogError("Import HQ Jump: a jump clip failed to load; AC_PlayerHQ jump states were not changed.");
                return;
            }
            bool wdv = locomotion.writeDefaultValues;
            var start = EnsureState(machine, "JumpStart", startClip, wdv);
            var air = EnsureState(machine, "JumpAir", airClip, wdv);
            var land = EnsureState(machine, "Land", landClip, wdv);

            foreach (var transition in machine.anyStateTransitions)
            {
                if (transition.destinationState == start)
                    machine.RemoveAnyStateTransition(transition);
            }
            ClearTransitions(start);
            ClearTransitions(air);
            ClearTransitions(land);

            var anyToStart = machine.AddAnyStateTransition(start);
            anyToStart.hasExitTime = false;
            anyToStart.duration = 0.05f;
            anyToStart.canTransitionToSelf = false;
            anyToStart.AddCondition(AnimatorConditionMode.If, 0f, JumpTrigger);

            var startToAir = start.AddTransition(air);
            startToAir.hasExitTime = true;
            startToAir.exitTime = 1f;
            startToAir.duration = 0.05f;

            var airToLand = air.AddTransition(land);
            airToLand.hasExitTime = false;
            airToLand.duration = 0.05f;
            airToLand.AddCondition(AnimatorConditionMode.If, 0f, GroundedBool);

            var landToLoco = land.AddTransition(locomotion);
            landToLoco.hasExitTime = true;
            landToLoco.exitTime = 0.9f;
            landToLoco.duration = 0.1f;

            EditorUtility.SetDirty(controller);
        }

        // Single-state controller (HQ_JumpPreview looping) plus the finger Grip layer, for the look-dev scene kid.
        static void EnsurePreviewController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PreviewControllerPath);
            if (controller == null)
                controller = AnimatorController.CreateAnimatorControllerAtPath(PreviewControllerPath);
            var machine = controller.layers[0].stateMachine;
            var state = EnsureState(machine, PreviewState, LoadClip("HQ_JumpPreview"), true);
            machine.defaultState = state;
            LookDevCharacterHQGripCreator.EnsureGripLayer(controller, LookDevCharacterHQGripCreator.WriteClip(), LookDevCharacterHQGripCreator.WriteMask());
        }

        [MenuItem("Tools/Art/Place HQ Jump Preview Kid In Stylized Scene")]
        public static void PlacePreviewKid()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LookDevCharacterHQCreator.PrefabPath);
            var pistol = AssetDatabase.LoadAssetAtPath<GameObject>(LookDevPistolHQCreator.PrefabPath);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PreviewControllerPath);
            if (prefab == null || pistol == null || controller == null)
            {
                Debug.LogError("Place HQ Jump Kid: needs the HQ prefab, the HQ pistol prefab and AC_HQJumpPreview (Tools/Art/Import HQ Jump Takes).");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LookDevStylizedSceneCreator.ScenePath) == null)
            {
                Debug.LogWarning($"Place HQ Jump Kid: {LookDevStylizedSceneCreator.ScenePath} does not exist.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(LookDevStylizedSceneCreator.ScenePath, OpenSceneMode.Single);
            var root = LookDevCharacterHQCreator.FindRoot(scene, LookDevCharacterHQCreator.ScenesRootName);
            bool changed = false;
            if (root == null)
            {
                root = new GameObject(LookDevCharacterHQCreator.ScenesRootName);
                changed = true;
            }
            var existing = root.transform.Find(PreviewKidName);
            if (existing == null)
            {
                if (LookDevCharacterHQCreator.InstantiateKid(root.transform, PreviewKidName, "Pink", PreviewKidPosition, PreviewKidYaw, prefab, pistol, controller) == null)
                    return;
                changed = true;
            }
            else
            {
                var animator = existing.GetComponentInChildren<Animator>();
                if (animator != null && animator.runtimeAnimatorController != controller)
                {
                    animator.runtimeAnimatorController = controller;
                    changed = true;
                }
            }
            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("Place HQ Jump Kid: placed.");
            }
            else
            {
                Debug.Log("Place HQ Jump Kid: already placed, nothing to do.");
            }
        }
    }
}
#endif
