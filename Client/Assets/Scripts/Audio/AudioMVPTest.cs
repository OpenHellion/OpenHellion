using UnityEngine;

namespace Hellion.Audio
{
    /// <summary>
    /// Temporary debug panel for audio verification: Intro/UI/Ambience/Footsteps
    /// events, switches and the MasterVolume parameter. Remove after debugging.
    /// </summary>
    public class AudioMVPTest : MonoBehaviour
    {
        static readonly string[] Folders = { "Intro", "UI", "Ambience", "Character/Footsteps" };

        Vector2 _scroll;
        float _master = 100f;

        void OnGUI()
        {
            if (AudioHub.I == null)
            {
                GUI.Label(new Rect(10, 10, 500, 30), "No AudioHub — add the AudioHub component to a GameObject.");
                return;
            }

            GUILayout.BeginArea(new Rect(8, 8, 400, Screen.height - 16), GUI.skin.box);
            _scroll = GUILayout.BeginScrollView(_scroll);

            GUILayout.Label("Hellion Audio — MVP test (" + AudioRegistry.Events.Length + " events in registry)");

            // Hub status — visible right in the panel, no digging in the log.
            var hub = AudioHub.I;
            GUILayout.Label(hub == null
                ? "AudioHub: NOT on scene!"
                : "AudioHub: " + (hub.enabled ? "on" : "OFF!!")
                  + ", GO " + (hub.gameObject.activeInHierarchy ? "active" : "INACTIVE!!")
                  + ", mixer " + (hub.mixer != null ? hub.mixer.name : "NOT ASSIGNED"));
            GUILayout.Label("↓ below — event buttons by folder: scroll the panel down ↓");

            if (GUILayout.Button("■ Stop everything (StopAll)"))
                AudioHub.I.StopAll();

            // ---- switches ----
            GUILayout.Label("-- Ambience switch --");
            GUILayout.BeginHorizontal();
            DrawSwitch("Ambience", "Space_ambience");
            DrawSwitch("Ambience", "Outpost_ambience");
            DrawSwitch("Ambience", "CQM_ambience");
            DrawSwitch("Ambience", "MainMenu");
            GUILayout.EndHorizontal();

            GUILayout.Label("-- WalkRun switch --");
            GUILayout.BeginHorizontal();
            DrawSwitch("WalkRun", "Run");
            DrawSwitch("WalkRun", "Walk");
            GUILayout.EndHorizontal();

            // ---- parameter ----
            GUILayout.Label("-- MasterVolume: " + Mathf.RoundToInt(_master) + " --");
            float nv = GUILayout.HorizontalSlider(_master, 0f, 100f);
            if (!Mathf.Approximately(nv, _master))
            {
                _master = nv;
                AudioHub.I.SetParam("MasterVolume", _master);
            }

            // ---- events by folder ----
            foreach (string folder in Folders)
            {
                GUILayout.Label("-- " + folder + " --");
                foreach (EventDef e in AudioRegistry.Events)
                {
                    if (e.folder != folder) continue;
                    if (GUILayout.Button(e.name))
                    {
                        Debug.Log("[MVP] Post " + e.name);
                        AudioHub.I.Post(e.name);
                    }
                }
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawSwitch(string group, string value)
        {
            if (GUILayout.Button(value, GUILayout.Height(22)))
            {
                AudioHub.I.SetSwitch(group, value);
                Debug.Log("[MVP] SetSwitch(" + group + ", " + value + ")");
            }
        }
    }
}
