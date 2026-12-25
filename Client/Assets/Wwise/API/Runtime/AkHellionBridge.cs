// Full bridge: OpenHellion -> Hellion AudioHub.
//
// Game code keeps calling AkSoundEngine.* as usual (PostEvent, SetSwitch,
// SetRTPCValue, StopAll) — these calls are intercepted BEFORE the native
// Wwise engine and routed to Hellion.Audio.AudioHub, which plays WAVs from
// the registry. The project ships no banks, so the native path would log
// "Event ID not found" — the bridge suppresses that.
//
// The file lives in Assets/Wwise/API/Runtime/ so it compiles into the same
// assembly as AkSoundEngine.cs (which contains the AkHellionBridge.* calls).

using System;
using UnityEngine;

public static class AkHellionBridge
{
	/// PostEvent: (in_eventID, in_eventName, GameObject) -> id to return from PostEvent; 0 = fall through to native.
	public static Func<uint, string, UnityEngine.GameObject, AkCallbackManager.EventCallback, object, uint, uint> PostHook;

	/// SetSwitch(string): group, value.
	public static Action<string, string> SwitchHook;

	/// SetRTPCValue(string): parameter name, value.
	public static Action<string, float> RtpcHook;

	/// StopAll(GameObject): stop everything playing through the hub.
	public static Action<GameObject> StopAllHook;

	/// SetEnvironment from game code: (GameObject, environment "RoomSmall"...).
	public static Action<UnityEngine.GameObject, string> EnvHook;

	public static void NotifyEnvironment(UnityEngine.GameObject go, string env)
	{
		var hook = EnvHook;
		if (hook == null)
			return;
		try
		{
			hook(go, env);
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogWarning("[AkHellionBridge] EnvHook: " + e.Message);
		}
	}

	public static uint TryPost(uint eventId, string eventName, UnityEngine.GameObject go, AkCallbackManager.EventCallback callback, object cookie, uint flags)
	{
		var hook = PostHook;
		if (hook == null)
			return 0;

		uint id;
		try
		{
			// The callback travels into the hub: EndOfEvent fires at the REAL
			// end of the sound (an immediate signal would make the game
			// re-post every frame). Flags travel too — bit4 (AK_Marker in the
			// original Wwise numbering) means the poster wants voice markers
			// (dialogue typewriter waits on them at '|').
			id = hook(eventId, eventName, go, callback, cookie, flags);
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogWarning("[AkHellionBridge] PostHook: " + e.Message);
			FireEnd(callback, cookie);
			return 0;
		}

		return id;
	}

	static void FireEnd(AkCallbackManager.EventCallback callback, object cookie)
	{
		if (callback == null)
			return;
		try
		{
			callback(cookie, AkCallbackType.AK_EndOfEvent, null);
		}
		catch (Exception)
		{
		}
	}

	public static bool TrySwitch(string group, string state)
	{
		var hook = SwitchHook;
		if (hook == null)
			return false;
		try
		{
			hook(group, state);
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogWarning("[AkHellionBridge] SwitchHook: " + e.Message);
		}
		return true; // suppress the native call: without banks it would not work anyway
	}

	public static bool TryRtpc(string name, float value)
	{
		var hook = RtpcHook;
		if (hook == null)
			return false;
		try
		{
			hook(name, value);
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogWarning("[AkHellionBridge] RtpcHook: " + e.Message);
		}
		return true;
	}

	public static bool TryStopAll(GameObject go)
	{
		var hook = StopAllHook;
		if (hook == null)
			return false;
		try
		{
			hook(go);
		}
		catch (Exception e)
		{
			UnityEngine.Debug.LogWarning("[AkHellionBridge] StopAllHook: " + e.Message);
		}
		return true;
	}
}
