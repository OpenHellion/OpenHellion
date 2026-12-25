using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Hellion.Audio;

namespace Hellion.EditorTools
{
    /// <summary>
    /// Builds Assets/Audio/Hellion.mixer: all17 groups from AudioRegistry.BusPaths.
    /// Run via menu Hellion -> Audio -> Build AudioMixer from Registry.
    /// </summary>
    public static class HellionMixerBuilder
    {
        const string FolderPath = "Assets/Audio";
        const string MixerPath = FolderPath + "/Hellion.mixer";

        [MenuItem("Hellion/Audio/Build AudioMixer from Registry")]
        public static void Build()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null)
            {
                if (!AssetDatabase.IsValidFolder(FolderPath))
                    AssetDatabase.CreateFolder("Assets", "Audio");

                // In Unity6 AudioMixer is not a ScriptableObject — CreateInstance
                // does not compile. Create it through the standard Create menu
                // and move it into place.
                string created = TryCreateMixerAsset();
                if (created == null)
                {
                    Debug.LogError("[Hellion] Create the mixer manually: Project window -> right click -> " +
                                   "Create -> Audio Mixer, name it Hellion, put it in Assets/Audio — then run " +
                                   "this menu again and the groups will be built automatically.");
                    return;
                }
                if (created != MixerPath)
                {
                    string moveErr = AssetDatabase.MoveAsset(created, MixerPath);
                    if (!string.IsNullOrEmpty(moveErr))
                    {
                        Debug.LogWarning("[Hellion] Mixer created (" + created + ") but could not be moved: " + moveErr +
                                         ". Drag it into " + FolderPath + ", name it Hellion, run the menu again.");
                        return;
                    }
                }
                mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
                if (mixer == null)
                {
                    Debug.LogError("[Hellion] Mixer not picked up after creation — restart Unity and retry.");
                    return;
                }
            }

            // Internal editor API (AudioMixerController — the same methods the
            // Audio Mixer window uses for "Add child group"):
            //   CreateNewGroup(name, storeUndoState) -> AudioMixerGroupController
            //   AddChildToParent(child, parent)
            MethodInfo createNewGroup = null;
            MethodInfo addChildToParent = null;
            foreach (MethodInfo mi in mixer.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (mi.Name == "CreateNewGroup" && mi.GetParameters().Length == 2) createNewGroup = mi;
                if (mi.Name == "AddChildToParent" && mi.GetParameters().Length == 2) addChildToParent = mi;
            }
            if (createNewGroup == null || addChildToParent == null)
            {
                Debug.LogError("[Hellion] CreateNewGroup/AddChildToParent not found — build the groups manually in " +
                               "the Audio Mixer window (right click a group -> Add child group), using the names from " +
                               "AudioRegistry.BusPaths in Assets/Scripts/Audio/AudioRegistry.g.cs.");
                return;
            }

            // A fresh mixer names its master group "Master" — rename it to the
            // registry root so AudioHub bus paths line up.
            PropertyInfo masterProp = mixer.GetType().GetProperty("masterGroup",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            object master = null;
            try { master = masterProp != null ? masterProp.GetValue(mixer) : null; }
            catch (Exception e) { Debug.LogError("[Hellion] masterGroup: " + e.Message); }
            if (master == null)
            {
                Debug.LogError("[Hellion] Mixer master group not found — check " + MixerPath);
                return;
            }

            var known = new Dictionary<string, object>();
            string rootPath = AudioRegistry.BusPaths[0];
            ((UnityEngine.Object)master).name = rootPath;
            known[rootPath] = master;
            int built = 1;

            for (int i = 1; i < AudioRegistry.BusPaths.Length; i++)
            {
                string path = AudioRegistry.BusPaths[i];

                // Re-run / partial build: keep groups that already exist.
                AudioMixerGroup[] exist = mixer.FindMatchingGroups(path);
                if (exist != null && exist.Length > 0 && exist[0] != null)
                {
                    known[path] = exist[0];
                    built++;
                    continue;
                }

                int slash = path.LastIndexOf('/');
                string parentPath = slash < 0 ? null : path.Substring(0, slash);
                string gname = slash < 0 ? path : path.Substring(slash + 1);

                object parent;
                if (parentPath == null || !known.TryGetValue(parentPath, out parent))
                {
                    Debug.LogError("[Hellion] Parent group missing: " + parentPath);
                    continue;
                }

                object grp;
                try { grp = createNewGroup.Invoke(mixer, new object[] { gname, false }); }
                catch (Exception e)
                {
                    Debug.LogError("[Hellion] CreateNewGroup(" + gname + "): " + e.Message);
                    continue;
                }
                if (grp == null) continue;

                try { addChildToParent.Invoke(mixer, new object[] { grp, parent }); }
                catch (Exception e)
                {
                    Debug.LogError("[Hellion] AddChildToParent(" + gname + "): " + e.Message);
                    continue;
                }

                known[path] = grp;
                built++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Hellion] AudioMixer built: " + built + " groups -> " + MixerPath +
                      "\nNow drag it into the AudioHub component (Mixer field).");
        }

        // Creates a mixer asset via the standard Create menu; returns its path
        // or null. The menu item path changed between Unity versions — try both.
        static string TryCreateMixerAsset()
        {
            var before = new HashSet<string>();
            foreach (string g in AssetDatabase.FindAssets("t:AudioMixer"))
                before.Add(AssetDatabase.GUIDToAssetPath(g));

            string[] menus = { "Assets/Create/Audio Mixer", "Assets/Create/Audio/Audio Mixer" };
            foreach (string menu in menus)
            {
                try
                {
                    if (EditorApplication.ExecuteMenuItem(menu)) break;
                }
                catch
                {
                    // menu item missing in this Unity version — try the next one
                }
            }
            AssetDatabase.Refresh();

            foreach (string g in AssetDatabase.FindAssets("t:AudioMixer"))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (!before.Contains(p)) return p;
            }
            return null;
        }
    }

    /// <summary>
    /// WAV import settings: long files (&gt;1.5 MB) -> Streaming, the rest ->
    /// DecompressOnLoad. Run via menu Hellion -> Audio -> WAV Import Settings.
    /// </summary>
    public static class HellionAudioImport
    {
        const string AudioRoot = "Assets/Resources/Audio";

        [MenuItem("Hellion/Audio/WAV Import Settings")]
        public static void Configure()
        {
            if (!AssetDatabase.IsValidFolder(AudioRoot))
            {
                Debug.LogError("[Hellion] Folder " + AudioRoot + " missing — copy the WAVs first (copy_wav.py).");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot });
            int updated = 0, streamed = 0;

            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var ai = AssetImporter.GetAtPath(path) as AudioImporter;
                if (ai == null) continue;

                string full = System.IO.Path.GetFullPath(path);
                long size;
                try { size = new System.IO.FileInfo(full).Length; }
                catch { continue; }

                AudioImporterSampleSettings st = ai.defaultSampleSettings;
                AudioClipLoadType want = size > 1500000 ? AudioClipLoadType.Streaming
                                                 : AudioClipLoadType.DecompressOnLoad;
                if (want == AudioClipLoadType.Streaming) streamed++;

                if (st.loadType != want)
                {
                    st.loadType = want;
                    ai.defaultSampleSettings = st;
                    ai.SaveAndReimport();
                    updated++;
                }
            }

            Debug.Log("[Hellion] WAV import: checked " + guids.Length +
                      ", updated " + updated + " (Streaming: " + streamed + ").");
        }
    }

}
