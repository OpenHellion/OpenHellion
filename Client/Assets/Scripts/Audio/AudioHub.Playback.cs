using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Hellion.Audio
{
    // Event execution: container resolution, voice start/stop, fades, recalc.
    public partial class AudioHub
    {
        class Playing
        {
            public AudioSource src;
            public GameObject go;         // posting GameObject (StopAll(go) scope)
            public AkCallbackManager.EventCallback cb;  // EndOfEvent, fired at the real end
            public uint cbFlags;          // PostEvent flags; bit4 = wants AK_Marker
            public float nextMarkerAt;    // next paced AK_Marker fire (Time.time)
            public object cookie;         // post cookie (groups instances of one post)
            public bool paused;           // paused voices are not "finished"
            public string targetId;       // action target — Stop/Pause match by it
            public string soundId;        // leaf sound id (RTPC recalc)
            public bool followListener;   // posted without a GameObject — rides the listener
            public bool stopping;         // currently fading out to zero
            public RtpcDef[] ctrlRtpcs;   // container-level RTPC curves of the spawn chain
            public string bus;            // effective bus (container override applied)
            public float chainDb;         // accumulated container gain
            public float chainPitch;
            public bool chainLoop;
            public string eventName;       // event that spawned it (switch re-post)
            public bool switchPending;      // finite voice marked by SetSwitch — waits for natural end
            public string[] switchGroups;  // switch groups of the chain (live switch)
            public float fadeTargetVol;
            public Coroutine fadeCo;
        }

        void DoAction(ActionDef a, float fadeOverride)
        {
            float fade = fadeOverride >= 0f ? fadeOverride : a.fade;
            switch (a.type)
            {
                case "Play":
                    Spawn(a.targetId, fade, 0f, 0f, false, a.targetId, null, null);
                    break;
                case "Stop":
                    if (a.targetId == null) StopAll(fade);
                    else StopTarget(a.targetId, fade);
                    break;
                case "Pause":
                    SetPaused(a.targetId, true);
                    break;
                case "Resume":
                    SetPaused(a.targetId, false);
                    break;
                default:
                    Debug.LogWarning("[AudioHub] unknown action type '" + a.type + "' (" + a.target + ")");
                    break;
            }
        }

        // Recursive resolve: Sound -> play it; Random -> random child;
        // Switch -> child by current switch; Blend/ActorMixer -> all children.
        // Container RTPCs (Heartbeat: Pressure/Health -> volume, Breathing:
        // HelmetOn -> volume) travel down the chain and apply per post/recalc.
        void Spawn(string id, float fade, float chainDb, float chainPitch, bool chainLoop,
                   string rootTargetId, string chainBus, List<RtpcDef> chainRtpcs)
        {
            if (string.IsNullOrEmpty(id)) return;

            int si;
            if (_soundById.TryGetValue(id, out si))
            {
                PlaySound(si, fade, chainDb, chainPitch, chainLoop, rootTargetId, chainBus, chainRtpcs);
                return;
            }

            int ci;
            if (!_contById.TryGetValue(id, out ci))
            {
                Debug.LogWarning("[AudioHub] object not found: " + id);
                return;
            }

            ContainerDef c = AudioRegistry.Containers[ci];
            float db = chainDb + c.volDb;
            float pt = chainPitch + c.pitchCents;
            bool lp = chainLoop || c.loop;
            // Bus: the container closest to the sound overrides the parent bus.
            string bus = string.IsNullOrEmpty(c.bus) ? chainBus : c.bus;
            // Copy-on-write: sibling branches must not see each other's curves.
            if (c.rtpcs != null && c.rtpcs.Length > 0)
            {
                var list = chainRtpcs != null ? new List<RtpcDef>(chainRtpcs) : new List<RtpcDef>();
                list.AddRange(c.rtpcs);
                chainRtpcs = list;
            }

            if (c.type == "RandomSequenceContainer")
            {
                string[] pl = (c.playlist != null && c.playlist.Length > 0) ? c.playlist : c.children;
                if (pl != null && pl.Length > 0)
                    Spawn(NextInSequence(c, pl), fade, db, pt, lp, rootTargetId, bus, chainRtpcs);
            }
            else if (c.type == "SwitchContainer")
            {
                string sw = c.swDefault;
                string cur;
                if (!string.IsNullOrEmpty(c.swGroup) && _switches.TryGetValue(c.swGroup, out cur))
                    sw = cur;

                if (!string.IsNullOrEmpty(c.swGroup) && !_chainSwitchGroups.Contains(c.swGroup))
                    _chainSwitchGroups.Add(c.swGroup);

                string child = PairChild(c, sw);
                if (child == null && sw != c.swDefault)
                {
                    // Unknown value (bank maps4 of5 Ambience states — no Corridor):
                    // Wwise falls back to the default switch; log once per pair.
                    string ukey = c.id + "@" + sw;
                    if (_retriggerLogged.Add(ukey))
                        LogParam("[AudioHub] switch value '" + sw + "' unmapped on '" + c.name
                            + "' -> default '" + c.swDefault + "'");
                    child = PairChild(c, c.swDefault);
                }
                if (child == null && c.children != null && c.children.Length > 0)
                    child = c.children[0];
                Spawn(child, fade, db, pt, lp, rootTargetId, bus, chainRtpcs);
            }
            else
            {
                // BlendContainer / ActorMixer / anything else — play all children at once.
                if (c.children != null)
                {
                    foreach (string ch in c.children)
                        Spawn(ch, fade, db, pt, lp, rootTargetId, bus, chainRtpcs);
                }
            }
        }

        // Switch pair "value|childId" lookup for a SwitchContainer.
        static string PairChild(ContainerDef c, string sw)
        {
            if (c.swPairs == null || string.IsNullOrEmpty(sw)) return null;
            foreach (string pr in c.swPairs)
            {
                int bar = pr.IndexOf('|');
                if (bar > 0 && pr.Substring(0, bar) == sw) return pr.Substring(bar + 1);
            }
            return null;
        }

        void PlaySound(int si, float fade, float chainDb, float chainPitch, bool chainLoop,
                       string rootTargetId, string chainBus, List<RtpcDef> chainRtpcs)
        {
            if (!_hostOffLogged && !gameObject.activeInHierarchy)
            {
                _hostOffLogged = true;
                Debug.LogWarning("[AudioHub] host '" + gameObject.name
                    + "' is disabled — audio keeps running via AudioHub.Runner");
            }
            SoundDef s = AudioRegistry.Sounds[si];

            // [FAMILY] Body-sound exclusivity — the Suffocating rule extended
            // to the whole family: at any moment ONE breath state sounds (and
            // one Heartbeat loop). Priorities by clip name:
            //   Suffocating(4) > BadHealth(3) > Damage(2) > Run(1) > Normal(0).
            // A heavier incoming breath cuts the lighter voices (their own
            // always-alive resurrect re-posts, but stands down while
            // _familyPending names another state — no twin spawns) and takes
            // the chain over; lighter/equal posts are dropped while the family
            // already sounds. Heartbeat: a Health switch change replaces the
            // old loop variant instead of stacking a second one.
            string famTok = null;
            int famPrio = BreathPriority(s.name);
            bool famHeart = s.name.StartsWith("Loop_Heartbeat");
            if (famHeart) famTok = "HB";
            else if (famPrio >= 0) famTok = "B" + famPrio;
            if (famTok != null)
            {
                bool blocked = _familyPending != null && _familyPending != famTok;
                var famCut = new List<Playing>();
                foreach (Playing e2 in Snapshot())
                {
                    string en = ObjectName(e2.soundId);
                    if (famHeart)
                    {
                        if (!en.StartsWith("Loop_Heartbeat")) continue;
                        if (e2.soundId == s.id)
                        {
                            // Same loop already up: a fading instance is
                            // resurrected by the re-post path below, a live
                            // one blocks the duplicate.
                            if (e2.fadeCo != null && e2.stopping) continue;
                            blocked = true;
                        }
                        else famCut.Add(e2);   // Health switch moved — replace
                    }
                    else
                    {
                        int ep = BreathPriority(en);
                        if (ep < 0) continue;
                        if (ep > famPrio) blocked = true;         // heavier sounds
                        else if (ep < famPrio) famCut.Add(e2);    // incoming replaces
                        else blocked = true;                      // equal — no doubles
                    }
                }
                if (blocked)
                {
                    LogPlay("[AudioHub] play '" + s.name
                          + "' suppressed — body-sound family already active");
                    return;
                }
                if (famCut.Count > 0)
                {
                    _familyPending = famTok;
                    try { foreach (Playing e2 in famCut) Release(e2); }
                    finally { _familyPending = null; }
                    // A nested resurrect may have continued the chain already —
                    // do not stack a twin on top of it.
                    foreach (Playing e2 in Snapshot())
                    {
                        string en = ObjectName(e2.soundId);
                        if (famHeart)
                        {
                            if (!en.StartsWith("Loop_Heartbeat")) continue;
                        }
                        else
                        {
                            int ep = BreathPriority(en);
                            if (ep < 0 || ep < famPrio) continue;
                        }
                        LogPlay("[AudioHub] play '" + s.name
                              + "' suppressed — chain already continued");
                        return;
                    }
                }
            }

            // Re-post policy (matches original Wwise behavior):
            //  - looping sounds keep ONE instance per (object, sound): a re-post
            //    while it is fading out RESURRECTS it (jetpack posts Play every
            //    frame and Stop every frame — the original kept a wall of voices
            //    alive, a hard guard turned that into one blip and silence);
            //  - one-shots allow limited polyphony (machine gun fires faster
            //    than one shot lasts) — beyond the cap the oldest instance is
            //    evicted, so per-frame particle spam stays pool-safe.
            if (_goNow != null)
            {
                bool soundLoops = s.loop || chainLoop;
                Playing leafOldest = null;
                Playing groupOldest = null;
                int count = 0;          // instances of THIS leaf (loop logic)
                int groupCount = 0;     // instances of the whole event (polyphony cap)
                bool resurrected = false;
                foreach (Playing existing in _playing)
                {
                    if (existing.go != _goNow) continue;
                    if (existing.targetId == rootTargetId)
                    {
                        groupCount++;
                        if (groupOldest == null) groupOldest = existing;
                    }
                    if (existing.soundId != s.id) continue;
                    count++;
                    if (leafOldest == null) leafOldest = existing;
                    if (soundLoops && existing.fadeCo != null && existing.stopping)
                    {
                        // Fading out — bring it back instead of spawning a twin.
                        _runner.StopCoroutine(existing.fadeCo);
                        existing.fadeCo = null;
                        existing.stopping = false;
                        Recalc(existing);
                        resurrected = true;
                    }
                }

                if (soundLoops)
                {
                    if (count > 0 && !resurrected)
                    {
                        string key = s.id + "@" + _goNow.GetInstanceID();
                        if (_retriggerLogged.Add(key))
                            Log("[AudioHub] retrigger of '" + s.name + "' from '"
                                + _goNow.name + "' suppressed — loop already playing");
                        return;
                    }
                    if (resurrected) return;   // existing instance is alive again
                }
                else
                {
                    // Voice limit per event like Wwise MaxInstances: rapid
                    // re-posts keep at most `cap` overlapping instances and
                    // evict the oldest (EndOfEvent fires). Suffocation breaths
                    // are strictly sequential (one at a time) by design.
                    // Suffocating = {545C64F3-...} (registry EventDef): breaths
                    // are strictly sequential — a new post is dropped while the
                    // current one is still playing (never interrupted halfway).
                    const string suffocatingId = "{545C64F3-1B91-5D6A-9F6E-4604CA1BCCCF}";
                    if (rootTargetId == suffocatingId)
                    {
                        if (groupCount >= 1)
                        {
                            LogPlay("[AudioHub] play 'Suffocating' suppressed — previous breath still playing");
                            return;
                        }
                    }
                    else if (groupCount >= PolyphonyCap && groupOldest != null)
                    {
                        Release(groupOldest);   // evict the oldest twin (EndOfEvent fires)
                    }
                }
            }

            string busPath = string.IsNullOrEmpty(chainBus) ? s.bus : chainBus;
            AudioClip clip = GetClip(s.wav);
            if (clip == null) return;

            AudioSource src = GetFree();
            Playing busy = FindPlaying(src);
            if (busy != null)
            {
                if (busy.fadeCo != null) _runner.StopCoroutine(busy.fadeCo);
                _playing.Remove(busy);
                FireEndIfLast(busy);   // evicted instance also counts as ended
            }

            // Sound RTPCs: the curve yields an absolute value for the property.
            float ownDb = s.volDb;
            float ownPitch = s.pitchCents;
            if (s.rtpcs != null)
            {
                foreach (RtpcDef r in s.rtpcs)
                {
                    float x;
                    if (!_params.TryGetValue(r.control, out x)) x = 100f;
                    float y = EvalCurve(r.pts, x);
                    if (r.prop == "Volume") ownDb = y;
                    else if (r.prop == "Pitch") ownPitch = y;
                }
            }

            // Container-level RTPCs collected along the spawn chain (Heartbeat
            // volume vs Pressure/Health, Breathing vs HelmetOn, ...).
            float ctrlDb, ctrlPt;
            EvalContainerRtpcs(chainRtpcs, out ctrlDb, out ctrlPt);

            var p = new Playing
            {
                src = src,
                go = _goNow,
                followListener = _goNow == null,   // no emitter object — the sound rides the listener
                cb = _cbNow,
                cbFlags = _cbFlagsNow,
                cookie = _cookieNow,
                targetId = rootTargetId,
                soundId = s.id,
                ctrlRtpcs = chainRtpcs != null ? chainRtpcs.ToArray() : null,
                bus = busPath,
                chainDb = chainDb,
                chainPitch = chainPitch,
                chainLoop = chainLoop,
                eventName = _eventNameNow,
                switchGroups = _chainSwitchGroups.Count > 0 ? _chainSwitchGroups.ToArray() : null,
            };
            float vol = DbToLinear(chainDb + ctrlDb + ownDb) * BusFactor(busPath) * BusDbFactor(busPath) * SoundFactor(s.name, rootTargetId);
            p.fadeTargetVol = vol;

            src.clip = clip;
            src.pitch = Mathf.Pow(2f, (chainPitch + ctrlPt + ownPitch) / 1200f);
            src.loop = s.loop || chainLoop;

            AudioMixerGroup grp;
            if (!string.IsNullOrEmpty(busPath) && _busByPath.TryGetValue(busPath, out grp))
                src.outputAudioMixerGroup = grp;

            if (!string.IsNullOrEmpty(s.atten))
            {
                ApplyAtten(src, s.atten);
                // Place the source on the posting GameObject: distance to the
                // listener is real and Wwise attenuation curves apply as-is.
                if (_goNow != null) src.transform.position = _goNow.transform.position;
                else
                {
                    var listener = FindFirstObjectByType<AudioListener>();
                    if (listener != null) src.transform.position = listener.transform.position;
                }
            }
            else if (Is2DBus(busPath, s.name))
            {
                src.spatialBlend = 0f;
            }
            else
            {
                // World sound without a Wwise curve — default distance model
                // (the original relied on the SoundSource system for close/far).
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.minDistance = 2f;
                src.maxDistance = 35f;
                if (_goNow != null) src.transform.position = _goNow.transform.position;
                else
                {
                    var listener = FindFirstObjectByType<AudioListener>();
                    if (listener != null) src.transform.position = listener.transform.position;
                }
            }

            // Filters: per-environment reverb (Room*) and RTPC lowpass bindings.
            var rv = src.GetComponent<AudioReverbFilter>();
            if (rv != null) rv.reverbPreset = EnvPreset(_envNow);
            var lw = src.GetComponent<AudioLowPassFilter>();
            if (lw != null)
            {
                float lhz;
                if (!_soundLowpass.TryGetValue(s.name, out lhz)) lhz = 22050f;
                lw.cutoffFrequency = Mathf.Min(lhz, MuffleCutoff(busPath));
            }

            _playing.Add(p);

            if (fade > 0f)
            {
                src.volume = 0f;
                src.Play();
                p.fadeCo = _runner.StartCoroutine(FadeCo(p, vol, fade, false));
            }
            else
            {
                src.volume = vol;
                src.Play();
            }

            // Logged on every play (repeats included) so a log excerpt shows
            // exactly which sample fired each time and from which object.
            LogPlay("[AudioHub] play '" + s.name + "' clip=" + clip.name
                  + " from='" + (_goNow != null ? _goNow.name : "-") + "'"
                  + " targetVol=" + vol.ToString("0.###") + " (" + (chainDb + ctrlDb + ownDb).ToString("0.#") + "dB)"
                  + " fade=" + fade.ToString("0.##") + "s"
                  + " bus=" + (string.IsNullOrEmpty(busPath) ? "-" : busPath)
                  + " spatial=" + src.spatialBlend.ToString("0.##")
                  + " playing=" + src.isPlaying
                  + " samples=" + clip.samples
                  + " len=" + clip.length.ToString("0.0") + "s"
                  + " load=" + clip.loadState);
        }

        // ---------------------------------------------------------------- stop / pause / fades

        void StopTarget(string id, float fade)
        {
            foreach (Playing p in Snapshot())
            {
                if (p.targetId != id) continue;
                if (fade <= 0f) Release(p);
                else StartFade(p, 0f, fade, true);
            }
        }

        void SetPaused(string id, bool pause)
        {
            foreach (Playing p in Snapshot())
            {
                if (id != null && p.targetId != id) continue;
                p.paused = pause;
                if (pause) p.src.Pause();
                else p.src.UnPause();
            }
        }

        void StartFade(Playing p, float toVol, float dur, bool stopAtEnd)
        {
            if (p.fadeCo != null) _runner.StopCoroutine(p.fadeCo);
            p.stopping = stopAtEnd && toVol <= 0f;
            p.fadeCo = _runner.StartCoroutine(FadeCo(p, toVol, dur, stopAtEnd));
        }

        IEnumerator FadeCo(Playing p, float toVol, float dur, bool stopAtEnd)
        {
            float from = p.src.volume;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                p.src.volume = Mathf.Lerp(from, toVol, Mathf.Clamp01(t / dur));
                yield return null;
            }
            p.src.volume = toVol;
            p.fadeCo = null;
            if (stopAtEnd) Release(p);
        }

        // [ALWAYS-ALIVE] Breathing/Heartbeat: the game posts them once via
        // PlayOnAwake (FirstPersonCharacter) and never re-posts after a
        // StopAll. The hub re-posts them on every end so they always play;
        // audibility is shaped only by the mixer/RTPC (HelmetOn/Pressure/
        // Health), as in the original design.
        static readonly System.Collections.Generic.HashSet<string> _alwaysAlive =
            new System.Collections.Generic.HashSet<string> { "Breathing", "Heartbeat" };

        // [FAMILY] Token of the body state currently replacing lighter voices
        // (family block in PlaySound): nested resurrect posts raised during the
        // swap see it and stand down instead of re-spawning the state that is
        // being cut away.
        static string _familyPending;

        // Always-alive events whose voice was stolen from the pool (GetFree)
        // or whose breath chain needs a revival (Release) — drained by the
        // release routine, never inline (a resurrect inside a steal recurses).
        static readonly System.Collections.Generic.List<string> _resurrectPending =
            new System.Collections.Generic.List<string>();

        // Breath priority by clip name: Suffocating > BadHealth > Damage >
        // Run > Normal; -1 = not a breath (Loop_Heartbeat is its own family).
        static int BreathPriority(string name)
        {
            if (name == null || !name.StartsWith("Breathing_")) return -1;
            if (name.Contains("Suffocating")) return 4;
            if (name.Contains("BadHealth")) return 3;
            if (name.Contains("Damage")) return 2;
            if (name.Contains("Run")) return 1;
            return 0;
        }

        void Release(Playing p)
        {
            if (p.fadeCo != null)
            {
                _runner.StopCoroutine(p.fadeCo);
                p.fadeCo = null;
            }
            p.src.Stop();
            p.src.volume = 0f;
            _playing.Remove(p);
            FireEndIfLast(p);
            if (p.eventName != null && _alwaysAlive.Contains(p.eventName))
                Resurrect(p.eventName);
            else if (p.eventName != null && BreathPriority(ObjectName(p.soundId)) >= 0)
            {
                // A heavier carrier breath (Suffocating/Damage — events that
                // are not always-alive themselves) has ended: revive the
                // always-alive 'Breathing' chain. While another heavier voice
                // still sounds, the family rule keeps this revival suppressed.
                if (!_resurrectPending.Contains("Breathing"))
                    _resurrectPending.Add("Breathing");
            }
        }

        static int _resurrectN;

        void Resurrect(string ev)
        {
            try
            {
                // Unique per call (counter) — a collapsed Unity console keeps
                // every line instead of merging identical resurrect messages.
                LogStop("[AudioHub] resurrect '" + ev + "' (always-alive) #" + ++_resurrectN);
                // Fresh post without a source GO — the body sounds ride the
                // listener (2D Character bus), same as the follow path.
                _goNow = null; _cbNow = null; _cookieNow = null; _cbFlagsNow = 0; _envNow = null;
                Post(ev);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[AudioHub] resurrect '" + ev + "' failed: " + e.Message);
            }
        }

        // EndOfEvent fires when ALL instances of one post (same cookie) ended.
        void FireEndIfLast(Playing p)
        {
            if (p.cb == null) return;
            bool anyLeft = false;
            if (p.cookie != null)
            {
                foreach (Playing q in _playing)
                {
                    if (ReferenceEquals(q.cookie, p.cookie)) { anyLeft = true; break; }
                }
            }
            if (anyLeft) return;
            // Loop ends are rare and diagnose the "breathing/heartbeat died"
            // case: one line proves EndOfEvent reached the game.
            if (p.src != null && p.src.loop)
                LogStop("[AudioHub] EndOfEvent(loop) -> '" + ObjectName(p.soundId) + "'");
            else if (p.cb != null)
                // One-shot with a registered callback (cutscene dialogue waits
                // on it): one line proves the game was told the voice ended.
                LogStop("[AudioHub] EndOfEvent -> '" + ObjectName(p.soundId) + "' (callback)");
            try { p.cb(p.cookie, AkCallbackType.AK_EndOfEvent, null); }
            catch (System.Exception e)
            {
                Debug.LogWarning("[AudioHub] EndOfEvent callback failed: " + e.Message);
            }
        }

        void Recalc(Playing p)
        {
            int si;
            if (!_soundById.TryGetValue(p.soundId, out si)) return;
            SoundDef s = AudioRegistry.Sounds[si];

            float ownDb = s.volDb;
            float ownPitch = s.pitchCents;
            if (s.rtpcs != null)
            {
                foreach (RtpcDef r in s.rtpcs)
                {
                    float x;
                    if (!_params.TryGetValue(r.control, out x)) x = 100f;
                    float y = EvalCurve(r.pts, x);
                    if (r.prop == "Volume") ownDb = y;
                    else if (r.prop == "Pitch") ownPitch = y;
                }
            }

            // Container RTPCs re-evaluated on every param change (Heartbeat
            // ducks when Pressure/Health rise, breathing follows HelmetOn...).
            float ctrlDb, ctrlPt;
            EvalContainerRtpcs(p.ctrlRtpcs, out ctrlDb, out ctrlPt);

            float target = DbToLinear(p.chainDb + ctrlDb + ownDb)
                           * BusFactor(string.IsNullOrEmpty(p.bus) ? s.bus : p.bus)
                           * BusDbFactor(string.IsNullOrEmpty(p.bus) ? s.bus : p.bus)
                           * SoundFactor(s.name, p.targetId);
            if (p.fadeCo != null) p.fadeTargetVol = target;
            else p.src.volume = target;
            p.src.pitch = Mathf.Pow(2f, (p.chainPitch + ctrlPt + ownPitch) / 1200f);
            var lw = p.src.GetComponent<AudioLowPassFilter>();
            if (lw != null)
            {
                float lhz;
                if (!_soundLowpass.TryGetValue(s.name, out lhz)) lhz = 22050f;
                lhz = Mathf.Min(lhz, MuffleCutoff(string.IsNullOrEmpty(p.bus) ? s.bus : p.bus));
                lw.cutoffFrequency = lhz;
            }
        }

        // ---------------------------------------------------------------- helpers

        // Sum Volume/Pitch contributions of container-level RTPC curves
        // (BypassEffect0 and friends are skipped — no per-container effects).
        void EvalContainerRtpcs(IList<RtpcDef> rs, out float db, out float pt)
        {
            db = 0f;
            pt = 0f;
            if (rs == null) return;
            for (int i = 0; i < rs.Count; i++)
            {
                RtpcDef r = rs[i];
                if (r.prop != "Volume" && r.prop != "Pitch") continue;
                float x;
                if (!_params.TryGetValue(r.control, out x)) x = 100f;
                float y = EvalCurve(r.pts, x);
                if (r.prop == "Volume") db += y;
                else pt += y;
            }
        }

        // Wwise RandomSequenceContainer semantics: the playlist plays in a
        // shuffled order without repeats until the cycle ends (shuffle bag) —
        // uniform-per-post picking repeats variants too often by comparison.
        string NextInSequence(ContainerDef c, string[] pl)
        {
            List<string> bag;
            if (!_seqBags.TryGetValue(c.id, out bag) || bag.Count != pl.Length)
            {
                bag = new List<string>(pl);
                for (int i = bag.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    string tmp = bag[i]; bag[i] = bag[j]; bag[j] = tmp;
                }
                _seqBags[c.id] = bag;
                _seqPos[c.id] = 0;
            }

            int pos;
            _seqPos.TryGetValue(c.id, out pos);
            if (pos >= bag.Count)
            {
                // Cycle finished — reshuffle for the next round.
                for (int i = bag.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    string tmp = bag[i]; bag[i] = bag[j]; bag[j] = tmp;
                }
                pos = 0;
            }
            _seqPos[c.id] = pos + 1;

            string pick = bag[pos];
            // Logged on every pick so a log excerpt shows the exact sequence.
            LogSeq("[AudioHub] seq '" + c.name + "' pick " + (pos + 1) + "/" + bag.Count
                      + " -> " + ObjectName(pick));
            return pick;
        }

        string ObjectName(string id)
        {
            int i;
            if (_soundById.TryGetValue(id, out i)) return AudioRegistry.Sounds[i].name;
            if (_contById.TryGetValue(id, out i)) return AudioRegistry.Containers[i].name;
            return id;
        }

        Playing FindPlaying(AudioSource s)
        {
            for (int i = 0; i < _playing.Count; i++)
                if (_playing[i].src == s) return _playing[i];
            return null;
        }

        AudioSource GetFree()
        {
            for (int i = 0; i < _pool.Length; i++)
                if (FindPlaying(_pool[i]) == null && !_pool[i].isPlaying)
                    return _pool[i];

            // Pool exhausted — steal a random source. The stolen voice still
            // ENDED: fire its EndOfEvent (cutscene dialogue waits on it — a
            // lost callback freezes the conversation) and queue the always-
            // alive body sounds for revival (drained by the release routine).
            AudioSource s = _pool[Random.Range(0, _pool.Length)];
            Playing p = FindPlaying(s);
            if (p != null)
            {
                if (p.fadeCo != null) _runner.StopCoroutine(p.fadeCo);
                _playing.Remove(p);
                s.Stop();
                FireEndIfLast(p);
                if (p.eventName != null && _alwaysAlive.Contains(p.eventName)
                    && !_resurrectPending.Contains(p.eventName))
                    _resurrectPending.Add(p.eventName);
            }
            else s.Stop();
            return s;
        }

        List<Playing> Snapshot()
        {
            return new List<Playing>(_playing);
        }

        AudioClip GetClip(string wav)
        {
            if (string.IsNullOrEmpty(wav)) return null;
            AudioClip c;
            if (_clips.TryGetValue(wav, out c)) return c;
            c = Resources.Load<AudioClip>(WavRoot + wav);
            if (c == null)
                Debug.LogWarning("[AudioHub] clip not found: " + WavRoot + wav);
            _clips[wav] = c;
            return c;
        }
    }
}
