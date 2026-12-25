using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace Hellion.Audio
{
    // AudioHub — native Unity replacement for the Wwise sound engine.
    //
    // Usage:
    //   AudioHub.I.Post("PlayIntro");              // instead of AkSoundEngine.PostEvent
    //   AudioHub.I.Stop("StopIntro");
    //   AudioHub.I.SetSwitch("Ambience", "Outpost_ambience");
    //   AudioHub.I.SetParam("MasterVolume", 80f);  // 0..100, same as Wwise
    //
    // The full bridge is installed before any Awake runs: game code keeps
    // calling AkSoundEngine.* as usual and every call is routed here.
    // All logic lives in this class family (partial files):
    //   AudioHub.cs            — lifecycle, bridge routing, public API
    //   AudioHub.Playback.cs   — event spawn, play/stop/fade, voice pool
    //   AudioHub.Mixer.cs      — buses, RTPC curves, volume factors, filters
    //   AudioHub.Environment.cs— listener bootstrap, reverb zones, end-detection
    public partial class AudioHub : MonoBehaviour
    {
        public static AudioHub I { get; private set; }

        // ---- static bridge state (persists across hub instances) ----
        static readonly Dictionary<string, int> _evStatic = new Dictionary<string, int>();
        static readonly Dictionary<uint, string> _evByIdStatic = new Dictionary<uint, string>();
        static readonly List<string> _earlyPosts = new List<string>();
        static readonly Dictionary<string, string> _earlySwitches = new Dictionary<string, string>();
        static readonly Dictionary<string, float> _earlyParams = new Dictionary<string, float>();
        static readonly Dictionary<int, string> _envByGo = new Dictionary<int, string>();
        static string _envNow;                       // reverb environment of the current post
        static GameObject _goNow;                    // source GameObject of the current post
        static bool _mapsReady;
        static bool _idMapRetried;
        static readonly HashSet<int> _warnedUnknown = new HashSet<int>();      // one warning per unknown id
        // RoutePost throttle: last accepted post per (GameObject, event).
        static readonly Dictionary<(int, string), float> _lastPostAt = new Dictionary<(int, string), float>();
        static readonly HashSet<(int, string)> _throttleLogged = new HashSet<(int, string)>();
        static AkCallbackManager.EventCallback _cbNow;   // EndOfEvent callback of the current post
        static object _cookieNow;                        // cookie of the current post
        static uint _cbFlagsNow;                         // PostEvent flags; bit4 = poster wants AK_Marker
        static string _eventNameNow;                     // event of the current Post (instance tagging)
        static readonly List<string> _chainSwitchGroups = new List<string>(); // switch groups of the current chain

        string _lastScene;                           // last logged scene name
        Transform _listenerTf;                       // cached AudioListener for follow updates

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void InstallBridge()
        {
            EnsureStaticMaps();
            AkHellionBridge.PostHook = RoutePost;
            AkHellionBridge.SwitchHook = RouteSwitch;
            AkHellionBridge.RtpcHook = RouteRtpc;
            AkHellionBridge.StopAllHook = RouteStopAll;
            AkHellionBridge.EnvHook = RouteEnv;
        }

        // SoundEffect.SetEnvironment(Room*) — remember which GameObject asked
        // for which environment so reverb follows the posting object.
        static void RouteEnv(GameObject go, string env)
        {
            if (go != null) _envByGo[go.GetInstanceID()] = env;
        }

        static void EnsureStaticMaps()
        {
            if (_mapsReady) return;
            _mapsReady = true;
            for (int i = 0; i < AudioRegistry.Events.Length; i++)
            {
                string n = AudioRegistry.Events[i].name;
                _evStatic[n] = i;
                _evByIdStatic[AkSoundEngine.GetIDFromString(n)] = n;
            }
        }

        static void FireEndImmediate(AkCallbackManager.EventCallback cb, object cookie)
        {
            if (cb == null) return;
            try { cb(cookie, AkCallbackType.AK_EndOfEvent, null); }
            catch (System.Exception) { }
        }

        // A live instance of the same event on the same GameObject fires its
        // own EndOfEvent at the real end — a throttled duplicate may be dropped
        // without signaling: the caller hears from the instance already up.
        bool HasLive(GameObject go, string eventName)
        {
            for (int i = 0; i < _playing.Count; i++)
                if (_playing[i].go == go && _playing[i].eventName == eventName) return true;
            return false;
        }

        // PostEvent from game code: known events are played (or queued until
        // the hub wakes up); unknown events are suppressed with one warning so
        // no "Event ID not found" noise appears.
        // The callback travels into Playing and EndOfEvent fires at the REAL
        // end of the sound (Release) — an immediate signal would make the game
        // consider the event finished at once and re-post every frame.
        static uint RoutePost(uint eventId, string eventName, GameObject go,
                              AkCallbackManager.EventCallback cb, object cookie,
                              uint flags)
        {
            EnsureStaticMaps();
            string name = null;
            if (eventId != 0) _evByIdStatic.TryGetValue(eventId, out name);
            else name = eventName;

            if (eventId != 0 && name == null && !_idMapRetried)
            {
                // Hashes may have been computed before the sound engine was
                // ready — rebuild once and retry.
                _idMapRetried = true;
                _evByIdStatic.Clear();
                for (int i = 0; i < AudioRegistry.Events.Length; i++)
                {
                    string n = AudioRegistry.Events[i].name;
                    _evByIdStatic[AkSoundEngine.GetIDFromString(n)] = n;
                }
                _evByIdStatic.TryGetValue(eventId, out name);
            }

            if (string.IsNullOrEmpty(name) || !_evStatic.ContainsKey(name))
            {
                int key = eventId != 0 ? (int)eventId : (name != null ? name.GetHashCode() : 0);
                if (_warnedUnknown.Add(key))
                    Debug.LogWarning("[AudioHub] bridge: unknown event id=" + eventId
                        + (string.IsNullOrEmpty(name) ? "" : " ('" + name + "')")
                        + (go != null ? " (GameObject: " + go.name + ")" : "")
                        + " — suppressed without Wwise error");
                FireEndImmediate(cb, cookie);
                return eventId != 0 ? eventId : 1u;
            }

            // Time-based re-post throttle: per-frame callers (jetpack, RCS,
            // turret beep) post the same event from Update and churn the voice
            // pool — repeats sooner than minRepostInterval are dropped here,
            // before any registry work. A live instance keeps its own
            // EndOfEvent (the same callback fires at the real end); when
            // nothing plays the caller gets an immediate end so no chain
            // waits forever.
            if (I != null && go != null && I.minRepostInterval > 0f)
            {
                var tkey = (go.GetInstanceID(), name);
                float lastAt;
                if (_lastPostAt.TryGetValue(tkey, out lastAt)
                    && Time.unscaledTime - lastAt < I.minRepostInterval)
                {
                    if (LogConfig.Throttles && _throttleLogged.Add(tkey))
                        Log("[AudioHub] throttle '" + name + "' on '" + go.name
                            + "' — capped to " + I.minRepostInterval.ToString("0.00") + "s re-posts");
                    if (!I.HasLive(go, name)) FireEndImmediate(cb, cookie);
                    return eventId != 0 ? eventId : AkSoundEngine.GetIDFromString(name);
                }
                _lastPostAt[tkey] = Time.unscaledTime;
            }

            _envNow = null;
            _goNow = go;
            if (go != null)
            {
                string ev;
                if (_envByGo.TryGetValue(go.GetInstanceID(), out ev)) _envNow = ev;
            }

            if (I != null)
            {
                // Logged on every post (repeats included) for diagnosis.
                LogRouted("[AudioHub] routed -> " + name);
                _cbNow = cb;
                _cookieNow = cookie;
                _cbFlagsNow = flags;
                try { I.Post(name); }
                catch (System.Exception e) { Debug.LogWarning("[AudioHub] bridge: Post('" + name + "') failed: " + e.Message); }
                finally { _cbNow = null; _cookieNow = null; _cbFlagsNow = 0; }
            }
            else
            {
                _earlyPosts.Add(name);
                FireEndImmediate(cb, cookie);
            }

            _envNow = null;
            _goNow = null;
            return eventId != 0 ? eventId : AkSoundEngine.GetIDFromString(name);
        }

        static void RouteSwitch(string group, string state)
        {
            if (I != null) I.SetSwitch(group, state);
            else _earlySwitches[group] = state;
        }

        static void RouteRtpc(string name, float value)
        {
            if (I != null) I.SetParam(name, value);
            else _earlyParams[name] = value;
        }

        static void RouteStopAll(GameObject go)
        {
            if (I != null) I.StopAllOn(go);
        }

        // Replay everything that arrived while the hub did not exist yet.
        void FlushEarlyRoutes()
        {
            foreach (var kv in _earlySwitches) SetSwitch(kv.Key, kv.Value);
            _earlySwitches.Clear();
            foreach (var kv in _earlyParams) SetParam(kv.Key, kv.Value);
            _earlyParams.Clear();
            foreach (string n in _earlyPosts)
            {
                LogRouted("[AudioHub] routed -> " + n + " (early)");
                Post(n);
            }
            _earlyPosts.Clear();
        }

        [Tooltip("Assets/Audio/Hellion.mixer (optional: without it audio bypasses groups)")]
        public AudioMixer mixer;

        [Tooltip("How many sources may sound at the same time")]
        public int poolSize = 64;

        [Tooltip("Min seconds between re-posts of the same event from the same GameObject — per-frame callers (jetpack, RCS, turret beep) are rate-limited to this")]
        public float minRepostInterval = 0.1f;

        [Tooltip("Mission recordings (VoiceMixer bus) ignore StopAll/StopAllOn — leaving mid-message keeps the voice playing; they end on their own EndOfEvent or a targeted Stop")]
        public bool protectVoiceRecordings = true;

        public const string WavRoot = "Audio/SFX/";

        // ---- runtime state (shared by all partial files) ----
        readonly List<Playing> _playing = new List<Playing>();
        readonly HashSet<string> _switchRepost = new HashSet<string>();  // deferred switch re-posts (finite voices finishing)
        readonly Dictionary<string, int> _soundById = new Dictionary<string, int>();
        readonly Dictionary<string, int> _contById = new Dictionary<string, int>();
        readonly Dictionary<string, int> _eventByName = new Dictionary<string, int>();
        readonly Dictionary<string, AudioMixerGroup> _busByPath = new Dictionary<string, AudioMixerGroup>();
        readonly Dictionary<string, float> _params = new Dictionary<string, float>();
        readonly Dictionary<string, string> _switches = new Dictionary<string, string>();
        readonly Dictionary<string, float> _busBind = new Dictionary<string, float>();
        readonly Dictionary<string, float> _busDb = new Dictionary<string, float>();      // bus RTPC curves, dB
        readonly Dictionary<string, float> _soundBind = new Dictionary<string, float>();
        readonly Dictionary<string, float> _soundLowpass = new Dictionary<string, float>();
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly HashSet<string> _retriggerLogged = new HashSet<string>();                // one retrigger-suppress log per sound/source pair
        readonly Dictionary<string, List<string>> _seqBags = new Dictionary<string, List<string>>();  // shuffle bags per RandomSequence container
        readonly Dictionary<string, int> _seqPos = new Dictionary<string, int>();                     // current position inside the bag
        readonly HashSet<string> _stopLogged = new HashSet<string>();                                // one log per Stop event name
        readonly HashSet<string> _busMuteLogged = new HashSet<string>();                             // one log per bus+param extreme attenuation
        readonly Dictionary<string, int> _stopAllLogged = new Dictionary<string, int>();             // bounded StopAllOn logging per GameObject
        AudioSource[] _pool;
        AudioHubRunner _runner;
        bool _hostOffLogged;

        // ---------------------------------------------------------------- lifecycle
        void Awake()
        {
            if (I != null && I != this)
            {
                // Duplicate from another scene — the live persistent instance wins.
                Destroy(gameObject);
                return;
            }
            I = this;
            GlobalsSoundFix.Preserve();

            // The hub lives for the whole game session (menu -> WorldScene -> ...).
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;

            for (int i = 0; i < AudioRegistry.Sounds.Length; i++)
                _soundById[AudioRegistry.Sounds[i].id] = i;
            for (int i = 0; i < AudioRegistry.Containers.Length; i++)
                _contById[AudioRegistry.Containers[i].id] = i;
            for (int i = 0; i < AudioRegistry.Events.Length; i++)
                _eventByName[AudioRegistry.Events[i].name] = i;

            if (mixer != null)
            {
                for (int bi = 0; bi < AudioRegistry.BusPaths.Length; bi++)
                {
                    string p = AudioRegistry.BusPaths[bi];
                    AudioMixerGroup[] g = mixer.FindMatchingGroups(p);
                    // The root group ("Master Audio Bus") is not always found by
                    // name — fall back to the empty path for index 0.
                    if ((g == null || g.Length == 0 || g[0] == null) && bi == 0)
                        g = mixer.FindMatchingGroups("");
                    if (g != null && g.Length > 0 && g[0] != null)
                        _busByPath[p] = g[0];
                }
            }

            foreach (ParamDef pd in AudioRegistry.Params)
                _params[pd.name] = pd.def;

            // Pool and coroutines live on their own persistent object so audio
            // keeps playing even if the game disables the AudioHub GameObject.
            var runnerGo = new GameObject("AudioHub.Runner");
            DontDestroyOnLoad(runnerGo);
            _runner = runnerGo.AddComponent<AudioHubRunner>();
            _runner.Owner = this;

            var root = new GameObject("AudioHub.Pool").transform;
            root.SetParent(_runner.transform, false);
            _pool = new AudioSource[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject("src" + i);
                go.transform.SetParent(root, false);
                AudioSource s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.dopplerLevel = 0f;
                s.spatialBlend = 0f;
                var low = go.AddComponent<AudioLowPassFilter>();
                low.cutoffFrequency = 22050f;
                var rev = go.AddComponent<AudioReverbFilter>();
                rev.reverbPreset = AudioReverbPreset.Off;
                _pool[i] = s;
            }

            FlushEarlyRoutes();

            // Listener is picked up from the upstream structure (AkAudioListener
            // marker on the player camera) — polled, because the player spawns late.
            _runner.StartCoroutine(EnsureListenerRoutine());
            _runner.StartCoroutine(ReleaseFinishedRoutine());

            // Health log runs even for a disabled component, so the line always
            // appears and shows GO/checkbox state at a glance.
            var al = FindFirstObjectByType<AudioListener>();
            if (al != null) _listenerTf = al.transform;
#if UNITY_EDITOR
            string mixerPath = mixer != null ? UnityEditor.AssetDatabase.GetAssetPath(mixer) : "—";
#else
            string mixerPath = "—";
#endif
            Log("[AudioHub] health: enabled=" + enabled
                      + ", GO active=" + gameObject.activeInHierarchy
                      + ", mixer=" + (mixer != null ? mixer.name : "NOT ASSIGNED")
                      + " [" + mixerPath + "]"
                      + ", buses=" + _busByPath.Count + "/" + AudioRegistry.BusPaths.Length
                      + ", listener=" + (al != null ? al.gameObject.name : "NONE")
                      + ", listenerVol=" + AudioListener.volume
                      + ", listenerPause=" + AudioListener.pause
                      + ", timeScale=" + Time.timeScale
                      + ", pool=" + _pool.Length);
        }

        void Start()
        {
            // Proves the Start phase ran (if missing: component disabled or
            // GameObject inactive — Awake runs for disabled components, Start does not).
            Log("[AudioHub] Start OK (enabled=" + enabled
                      + ", GO active=" + gameObject.activeInHierarchy + ")");
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureAudioListener();
            EnsureReverbZones();
            if (scene.name != _lastScene)
            {
                _lastScene = scene.name;
                Log("[AudioHub] scene '" + scene.name + "', listener=" + ListenerName());
            }
        }

        // ---------------------------------------------------------------- public API

        /// Run all actions of an event (AkSoundEngine.PostEvent equivalent).
        public void Post(string eventName, float fadeOverride = -1f)
        {
            int ei;
            if (!_eventByName.TryGetValue(eventName, out ei))
            {
                Debug.LogWarning("[AudioHub] no event '" + eventName + "'");
                return;
            }
            _eventNameNow = eventName;
            _chainSwitchGroups.Clear();
            try
            {
                foreach (ActionDef a in AudioRegistry.Events[ei].actions)
                    DoAction(a, fadeOverride);
            }
            finally
            {
                _eventNameNow = null;
                _chainSwitchGroups.Clear();
            }
        }

        /// Same as Post, short alias for Play events.
        public void Play(string eventName, float fadeOverride = -1f)
        {
            Post(eventName, fadeOverride);
        }

        /// Stop everything this event started (Stop-type actions).
        public void Stop(string eventName, float fadeOverride = -1f)
        {
            int ei;
            if (!_eventByName.TryGetValue(eventName, out ei))
            {
                Debug.LogWarning("[AudioHub] no event '" + eventName + "'");
                return;
            }
            if (_stopLogged.Add(eventName))
                LogStop("[AudioHub] stop '" + eventName + "'");
            foreach (ActionDef a in AudioRegistry.Events[ei].actions)
            {
                float fade = fadeOverride >= 0f ? fadeOverride : a.fade;
                if (a.targetId == null) StopAll(fade);
                else StopTarget(a.targetId, fade);
            }
        }

        /// Mission recordings ride the VoiceMixer bus: broad StopAll calls
        /// never cut them — a message keeps playing while the player walks
        /// out to EVA; it ends on its own EndOfEvent (or a targeted Stop).
        bool IsProtected(Playing p)
        {
            return protectVoiceRecordings && p.bus != null && p.bus.Contains("VoiceMixer");
        }

        public void StopAll(float fade = 0f)
        {
            foreach (Playing p in Snapshot())
            {
                if (IsProtected(p)) continue;
                if (fade <= 0f) Release(p);
                else StartFade(p, 0f, fade, true);
            }
        }

        /// Stop only sounds posted on this GameObject — Wwise StopAll(go)
        /// equivalent; sounds of other objects are left alone.
        public void StopAllOn(GameObject go)
        {
            if (go == null) { StopAll(0f); return; }
            int n;
            _stopAllLogged.TryGetValue(go.name, out n);
            if (n < 3)
            {
                _stopAllLogged[go.name] = n + 1;
                LogStop("[AudioHub] StopAllOn '" + go.name + "' (" + (n + 1) + ")");
            }
            foreach (Playing p in Snapshot())
            {
                if (p.go == go && !IsProtected(p)) Release(p);
            }
        }

        /// Switch-group value (Ambience, WalkRun, ImpactVelocity, Health).
        public void SetSwitch(string group, string value)
        {
            string old;
            bool had = _switches.TryGetValue(group, out old);
            _switches[group] = value;
            if (had && old == value) return;
            LogParam("[AudioHub] switch '" + group + "' = '" + value + "'"
                + (had ? " (changed)" : " (first set)"));

            // Wwise switches LIVE: voices whose spawn chain passed this switch
            // group re-spawn under the new child (ambience loops follow rooms).
            var evs = new List<string>();
            var kill = new List<Playing>();
            foreach (Playing p in _playing)
            {
                if (p.switchGroups == null) continue;
                bool hit = false;
                for (int i = 0; i < p.switchGroups.Length; i++)
                    if (p.switchGroups[i] == group) { hit = true; break; }
                if (!hit) continue;
                kill.Add(p);
                if (p.eventName != null && !evs.Contains(p.eventName)) evs.Add(p.eventName);
            }
            // Finite sounds (breath steps, one-shots) are NOT cut mid-sound:
            // the current clip finishes, then its event re-posts under the new
            // switch value — walk>run no longer chops the breath. Loops
            // (ambience) still swap at once — they never end on their own.
            foreach (Playing p in kill)
            {
                bool finite = !p.chainLoop && (p.src == null || !p.src.loop);
                if (finite)
                {
                    p.switchPending = true;
                    if (p.eventName != null) _switchRepost.Add(p.eventName);
                    continue;
                }
                Release(p);
            }
            for (int i = evs.Count - 1; i >= 0; i--)
                if (_switchRepost.Contains(evs[i])) evs.RemoveAt(i);   // deferred: waits for the marked voice
            foreach (string ev in evs)
            {
                LogRouted("[AudioHub] routed -> " + ev + " (switch '" + group + "')");
                try { Post(ev); }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[AudioHub] re-post after switch '" + group + "' failed: " + e.Message);
                }
            }
        }

        /// Game parameter0..100 (as in Wwise): drives sound and bus RTPC curves.
        public void SetParam(string name, float value)
        {
            float old;
            bool had = _params.TryGetValue(name, out old);
            _params[name] = value;
            // RepairPointIntensity churns per frame (thousands of changes per
            // session) — first set only, the rest is game noise. Pressure
            // jitters continuously too: log only steps of0.05+.
            bool logChange = name != "RepairPointIntensity";
            if (!had || (logChange && Mathf.Abs(old - value) > 0.05f))
                LogParam("[AudioHub] param '" + name + "' = " + value + (had ? " (changed)" : " (first set)"));
            ApplyBindings(name, value);

            // Bus RTPC: the curve result (dB) is stored in _busDb and applied
            // at volume-calculation time. mixer.SetFloat is not an option —
            // the mixer has no exposed parameters — and all audio already goes
            // through the hub pool, so bus gain is applied here.
            foreach (BusRtpcDef b in AudioRegistry.BusRtpcs)
            {
                if (b.control == name)
                {
                    // Settings sliders (1..100): their Wwise curve from the
                    // manifest is linear in dB (0 -> -200 dB), which makes the
                    // middle of the slider inaudible. Slider buses use a proper
                    // log scale instead: 100 -> 0 dB, 50 -> -6 dB, 10 -> -20 dB.
                    // The rest (InGameVolume 0..1, VoiceDuck in dB) keep their curves.
                    if (b.control == "MasterVolume" || b.control == "AmbienceVolume")
                        _busDb[b.busPath] = value <= 0f ? -200f : 20f * Mathf.Log10(value / 100f);
                    else
                        _busDb[b.busPath] = EvalCurve(b.pts, value);
                    // Catch extreme bus attenuation (e.g. InGameVolume=0 ->
                    // -200dB on WorldMixer = whole world silent).
                    if (_busDb[b.busPath] <= -90f && _busMuteLogged.Add(b.busPath + "|" + name))
                        Log("[AudioHub] bus '" + b.busPath + "' muted by '" + name + "'=" + value);
                }
            }

            foreach (Playing p in Snapshot())
                Recalc(p);
        }

        public float GetParam(string name, float fallback = 100f)
        {
            float v;
            return _params.TryGetValue(name, out v) ? v : fallback;
        }
    }
}
