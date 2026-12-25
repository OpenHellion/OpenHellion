using UnityEngine;

namespace Hellion.Audio
{
    // Data types populated by the generated AudioRegistry.g.cs.
    public struct Point
    {
        public float x, y;
        public Point(float x, float y) { this.x = x; this.y = y; }
    }

    public struct RtpcDef
    {
        public string control;  // game parameter name
        public string prop;     // "Volume" | "Pitch"
        public Point[] pts;     // curve: parameter value -> dB / cents
    }

    public struct SoundDef
    {
        public string id, name, wav, bus, atten;
        public float volDb;
        public float pitchCents;   // Wwise cents: 100 = 1 semitone
        public bool loop;
        public RtpcDef[] rtpcs;
    }

    public struct ContainerDef
    {
        public string id, name, type, bus, swGroup, swDefault;
        public float volDb;
        public float pitchCents;   // Wwise cents: 100 = 1 semitone
        public bool loop;
        public string[] children;   // child ids
        public string[] playlist;   // ids (Random / Sequence containers)
        public string[] swPairs;    // "switchValue|childId"
        public RtpcDef[] rtpcs;
    }

    public struct ActionDef
    {
        public string type;      // Play | Stop | Pause | Resume
        public string target;    // display name (debugging)
        public string targetId;  // GUID
        public float fade;       // seconds, -1 = none
    }

    public struct EventDef
    {
        public string name, folder;
        public ActionDef[] actions;
    }

    public struct BusRtpcDef
    {
        public string busPath, prop, control;
        public Point[] pts;
    }

    public struct AttenDef
    {
        public string name;   // e.g. "Attenuation_20m"
        public Point[] pts;   // curve: distance (m) -> dB
    }

    public struct BindingDef
    {
        public string control;  // game parameter (RTPC), e.g. "VoiceDuck"
        public string target;   // bus name ("WorldMixer") or sound name ("Breathing")
        public string prop;     // "Volume" | "Lowpass" | "Pitch" | ...
        public Point[] pts;     // curve: parameter value -> dB
    }

    public struct ParamDef
    {
        public string name;
        public float def;
    }

    // Always-alive host object: the AudioSource pool, fade coroutines and the
    // per-frame follow update live here so they survive even if the game
    // disables the AudioHub GameObject.
    public class AudioHubRunner : MonoBehaviour
    {
        public AudioHub Owner;

        void LateUpdate()
        {
            if (Owner != null) Owner.UpdateFollowPositions();
        }
    }
}
