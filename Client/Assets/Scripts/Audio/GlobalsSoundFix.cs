using System.Reflection;
using UnityEngine;
using OpenHellion;

namespace Hellion.Audio
{
    /// <summary>
    /// Workaround for an OpenHellion data bug: Globals (DontDestroyOnLoad)
    /// keeps _soundEffect/_uiSoundEffect pointing at objects from the startup
    /// scene. InitialisingSceneManager loads the menu with LoadSceneMode.Single,
    /// the startup scene is unloaded, the references become Missing, and
    /// MainMenuGUI.DisclaimerAgree / SfxUI throw MissingReferenceException
    /// (menu music and UI sounds never start because of this).
    ///
    /// Runs twice (guarded by _done): after the first scene loads and from the
    /// hub Awake — while the targets are still alive it makes their GameObjects
    /// persistent. Game code is not modified.
    /// </summary>
    public static class GlobalsSoundFix
    {
        static bool _done;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Preserve()
        {
            if (_done) return;

            var g = Object.FindFirstObjectByType<Globals>(FindObjectsInactive.Include);
            if (g == null)
            {
                Debug.LogWarning("[GlobalsSoundFix] Globals not found — will retry from hub Awake");
                return;
            }
            _done = true;

            Fix(g, "_soundEffect");
            Fix(g, "_uiSoundEffect");
        }

        static void Fix(Globals g, string fieldName)
        {
            FieldInfo f = typeof(Globals).GetField(fieldName,
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (f == null)
            {
                Debug.LogWarning("[GlobalsSoundFix] field '" + fieldName + "' not found");
                return;
            }

            var se = f.GetValue(g) as SoundEffect;
            if (se == null)
            {
                Debug.LogWarning("[GlobalsSoundFix] '" + fieldName + "' already unavailable — too late to fix");
                return;
            }

            GameObject go = se.gameObject;
            if (go.transform.parent != null)
                go.transform.SetParent(null, true);   // DontDestroyOnLoad only works on root objects
            Object.DontDestroyOnLoad(go);
            Debug.Log("[GlobalsSoundFix] made object '" + go.name + "' persistent (" + fieldName + ")");
        }
    }
}
