#if !UNITY_SERVER
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using WaterWar.Client.Audio;

namespace WaterWar.Art.Editor
{
    // Add sound components to the FX prefabs and create SFX_StoneBreak. Safe to rerun:
    // only the clip list is refreshed; existing AudioSource values are never touched,
    // except StoneBreak spatialBlend, which is enforced to 0 (2D announcement).
    public static class SfxCreator
    {
        public const string PrefabsFolder = ArtPaths.AudioRoot + "/Prefabs";
        public const string StoneBreakPrefabPath = PrefabsFolder + "/SFX_StoneBreak.prefab";

        const string ShotPrefix = "SFX_Shot_";
        const string WetHitPrefix = "SFX_WetHit_";
        const string StoneBreakPrefix = ArtPaths.StoneBreakClipPrefix;
        const string RefillPrefix = "SFX_Refill_";

        [MenuItem("Tools/Art/Create SFX")]
        public static void CreateSfx()
        {
            EnsureFolder(ArtPaths.AudioRoot, "SFX");
            EnsureFolder(ArtPaths.AudioRoot, "Music");
            EnsureFolder(ArtPaths.AudioRoot, "Prefabs");

            var shot = FindClips(ShotPrefix);
            var wetHit = FindClips(WetHitPrefix);
            EnsureStereoImport(FindClips(StoneBreakPrefix));
            var stoneBreak = FindClips(StoneBreakPrefix);

            var summary = new List<string>();
            summary.Add(Setup(WaterFxCreator.MuzzlePrefabPath, shot, "Shot", 4, 2f, 35f, 0.8f));
            summary.Add(Setup(WaterFxCreator.SplashPrefabPath, wetHit, "WetHit", 4, 2f, 35f, 0.8f));

            if (AssetDatabase.LoadAssetAtPath<GameObject>(StoneBreakPrefabPath) == null)
                CreateStoneBreakPrefab();
            summary.Add(Setup(StoneBreakPrefabPath, stoneBreak, "StoneBreak", 2, 4f, 80f, 1f, force2D: true));

            summary.Add(WireRefillClip());

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Create SFX: " + string.Join("; ", summary));

            if (shot.Length + wetHit.Length + stoneBreak.Length == 0)
                Debug.LogWarning($"Create SFX: no audio clips found in {ArtPaths.SfxFolder}. " +
                    $"Add files named {ShotPrefix}*, {WetHitPrefix}*, {StoneBreakPrefix}* and run the menu again.");
        }

        // Assign the refill loop to the depot visual. Change nothing while the clip or the prefab is missing.
        public static string WireRefillClip()
        {
            var clips = FindClips(RefillPrefix);
            if (clips.Length == 0)
                return $"Refill: no {RefillPrefix}* clip";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(StoneDepotCreator.DepotVisualPath) == null)
                return "Refill: depot prefab missing (run Tools/Art/Create Stone And Depot)";

            var root = PrefabUtility.LoadPrefabContents(StoneDepotCreator.DepotVisualPath);
            try
            {
                var source = root.GetComponentInChildren<AudioSource>(true);
                if (source == null)
                    return "Refill: AudioSource missing on the depot prefab";
                if (source.clip == clips[0])
                    return "Refill: unchanged";
                source.clip = clips[0];
                PrefabUtility.SaveAsPrefabAsset(root, StoneDepotCreator.DepotVisualPath);
                return $"Refill: {clips[0].name}";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static string Setup(string prefabPath, AudioClip[] clips, string label, int maxVoices, float minDistance, float maxDistance, float volume, bool force2D = false)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                Debug.LogError($"Create SFX: {prefabPath} not found. Run Tools/Art/Create Water FX first.");
                return $"{label}: prefab missing";
            }

            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                bool changed = false;
                var added = new List<string>();
                var source = root.GetComponent<AudioSource>();
                if (source == null)
                {
                    source = root.AddComponent<AudioSource>();
                    ConfigureNewSource(source, minDistance, maxDistance, volume, force2D);
                    added.Add("AudioSource");
                    changed = true;
                }

                if (force2D && source.spatialBlend != 0f)
                {
                    source.spatialBlend = 0f;
                    changed = true;
                    Debug.Log($"Create SFX: set {label} spatialBlend to 0 (2D announcement sound).");
                }

                var shot = root.GetComponent<RandomOneShot>();
                bool isNew = shot == null;
                if (isNew)
                {
                    shot = root.AddComponent<RandomOneShot>();
                    added.Add("RandomOneShot");
                    changed = true;
                }

                var so = new SerializedObject(shot);
                if (isNew)
                {
                    so.FindProperty("key").stringValue = label;
                    so.FindProperty("maxVoices").intValue = maxVoices;
                }

                var list = so.FindProperty("clips");
                if (clips.Length == 0)
                {
                    if (list.arraySize > 0)
                        Debug.LogWarning($"Create SFX: no clips found for {label}; kept the existing {list.arraySize} reference(s).");
                }
                else if (!SameClips(list, clips))
                {
                    list.arraySize = clips.Length;
                    for (int i = 0; i < clips.Length; i++)
                        list.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
                    changed = true;
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                if (changed)
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return $"{label}: {list.arraySize} clip(s)" + (added.Count > 0 ? ", added " + string.Join("+", added) : "") + (changed ? "" : ", unchanged");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static bool SameClips(SerializedProperty list, AudioClip[] clips)
        {
            if (list.arraySize != clips.Length)
                return false;
            for (int i = 0; i < clips.Length; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue != clips[i])
                    return false;
            }
            return true;
        }

        // Stone break is a stereo 2D announcement: keep its clips out of the mono SFX default.
        static void EnsureStereoImport(AudioClip[] clips)
        {
            foreach (var clip in clips)
            {
                string path = AssetDatabase.GetAssetPath(clip);
                if (!(AssetImporter.GetAtPath(path) is AudioImporter importer) || !importer.forceToMono)
                    continue;
                importer.forceToMono = false;
                importer.SaveAndReimport();
                Debug.Log($"Create SFX: set forceToMono=false on {path}.");
            }
        }

        static void ConfigureNewSource(AudioSource source, float minDistance, float maxDistance, float volume, bool force2D = false)
        {
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = force2D ? 0f : 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            source.volume = volume;
        }

        static void CreateStoneBreakPrefab()
        {
            var go = new GameObject("SFX_StoneBreak");
            try
            {
                var source = go.AddComponent<AudioSource>();
                ConfigureNewSource(source, 4f, 80f, 1f, force2D: true);
                PrefabUtility.SaveAsPrefabAsset(go, StoneBreakPrefabPath);
                Debug.Log($"Created: {StoneBreakPrefabPath}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static AudioClip[] FindClips(string prefix)
        {
            var result = new List<AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { ArtPaths.SfxFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileName(path).StartsWith(prefix, StringComparison.Ordinal))
                    continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null)
                    result.Add(clip);
            }
            result.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return result.ToArray();
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
