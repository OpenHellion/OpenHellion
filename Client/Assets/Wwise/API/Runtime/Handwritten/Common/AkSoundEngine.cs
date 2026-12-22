// Managed stub replacing the native Wwise sound engine: every call routes
// to Hellion.Audio.AudioHub through AkHellionBridge instead of the plugin.
// Generated file — regenerate rather than edit by hand; the .meta (GUID) is
// preserved, so scene references keep working.

using System;
using UnityEngine;

public enum AKRESULT
{
    AK_Success = 0,
    AK_Fail = 1,
}

public enum AkCallbackType
{
    AK_EndOfEvent = 0x0001,
    AK_Marker = 0x0002,
    AK_Duration = 0x0004,
    AK_AudioSourceChange = 0x0008,
    AK_UserCue = 0x0010,
    AK_MidiEvent = 0x0020,
}

public enum AkCurveInterpolation
{
    Linear = 0,
    Logarithmic = 1,
    Exp = 2,
    LinearInv = 3,
    ExpInv = 4,
    Sine = 5,
    Sqrt = 6,
    Log = 7,
    SCurve = 8,
}

public static class AkCallbackManager
{
    public delegate void EventCallback(object cookie, AkCallbackType type, object info);
}

public class AkAuxSendArray
{
    int _count;
    public void Add(GameObject go, uint envId, float level) { _count++; }
    public int Count() { return _count; }
    public IntPtr GetBuffer() { return IntPtr.Zero; }
}

public static class AkSoundEngine
{
    // FNV-1a32 (UTF-16 pass): a pure managed hash — AudioHub computes it
    // with the same method, so ids always match.
    public static uint GetIDFromString(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        uint h = 0x811c9dc5;
        foreach (char c in s)
        {
            h ^= (byte)(c & 0xFF);
            h *= 0x01000193;
            h ^= (byte)(c >> 8);
            h *= 0x01000193;
        }
        return h;
    }

    public static ulong GetAkGameObjectID(GameObject go)
    {
        return go != null ? (ulong)(long)go.GetInstanceID() : 0;
    }

    // ---------------- PostEvent -> bridge -> AudioHub ----------------
    public static uint PostEvent(string eventName, GameObject go)
    {
        uint r = AkHellionBridge.TryPost(0, eventName, go, null, null, 0);
        return r != 0 ? r : GetIDFromString(eventName);
    }

    public static uint PostEvent(string eventName, GameObject go, uint flags,
                                 AkCallbackManager.EventCallback cb, object cookie)
    {
        uint r = AkHellionBridge.TryPost(0, eventName, go, cb, cookie, flags);
        return r != 0 ? r : GetIDFromString(eventName);
    }

    public static uint PostEvent(uint eventId, GameObject go)
    {
        uint r = AkHellionBridge.TryPost(eventId, null, go, null, null, 0);
        return r != 0 ? r : eventId;
    }

    public static uint PostEvent(uint eventId, GameObject go, uint flags,
                                 AkCallbackManager.EventCallback cb, object cookie)
    {
        uint r = AkHellionBridge.TryPost(eventId, null, go, cb, cookie, flags);
        return r != 0 ? r : eventId;
    }

    // ---------------- other API: routed or silent no-op ----------------
    public static AKRESULT StopAll(GameObject go)
    {
        AkHellionBridge.TryStopAll(go);
        return AKRESULT.AK_Success;
    }

    public static AKRESULT SetSwitch(string group, string state, GameObject go)
    {
        AkHellionBridge.TrySwitch(group, state);
        return AKRESULT.AK_Success;
    }

    public static AKRESULT SetSwitch(uint group, uint state, GameObject go)
    {
        return AKRESULT.AK_Success;
    }

    // game code calls SetRTPCValue(SoundManager.HelmetOn, value) — two-argument form
    public static AKRESULT SetRTPCValue(string name, float value)
    {
        AkHellionBridge.TryRtpc(name, value);
        return AKRESULT.AK_Success;
    }

    public static AKRESULT SetRTPCValue(uint id, float value)
    {
        return AKRESULT.AK_Success;
    }

    public static AKRESULT SetRTPCValue(string name, float value, GameObject go)
    {
        AkHellionBridge.TryRtpc(name, value);
        return AKRESULT.AK_Success;
    }

    public static AKRESULT SetRTPCValue(string name, float value, GameObject go, int duration)
    {
        return SetRTPCValue(name, value, go);
    }

    public static AKRESULT SetRTPCValue(string name, float value, GameObject go, int duration,
                                        AkCurveInterpolation curve)
    {
        return SetRTPCValue(name, value, go);
    }

    public static AKRESULT SetRTPCValue(string name, float value, GameObject go, int duration,
                                        AkCurveInterpolation curve, bool bypass)
    {
        return SetRTPCValue(name, value, go);
    }

    public static AKRESULT SetRTPCValue(uint id, float value, GameObject go)
    {
        return AKRESULT.AK_Success;
    }

    public static AKRESULT SetRTPCValue(uint id, float value, GameObject go, int duration)
    {
        return AKRESULT.AK_Success;
    }

    public static AKRESULT SetRTPCValue(uint id, float value, GameObject go, int duration,
                                        AkCurveInterpolation curve)
    {
        return AKRESULT.AK_Success;
    }

    public static AKRESULT SetRTPCValue(uint id, float value, GameObject go, int duration,
                                        AkCurveInterpolation curve, bool bypass)
    {
        return AKRESULT.AK_Success;
    }

    public static AKRESULT SetGameObjectAuxSendValues(GameObject go, AkAuxSendArray arr, uint num)
    {
        // environment (Room*) arrives via AkHellionBridge.NotifyEnvironment
        return AKRESULT.AK_Success;
    }

    public static AKRESULT SetListeners(GameObject emitter, ulong[] listeners, uint num)
    {
        return AKRESULT.AK_Success;
    }

    public static AKRESULT SetListeners(GameObject emitter, GameObject listener)
    {
        return AKRESULT.AK_Success;
    }
}
