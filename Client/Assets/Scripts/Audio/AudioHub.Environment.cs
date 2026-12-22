using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Hellion.Audio
{
    // Environment: listener bootstrap, reverb zones from scene AkRoom
    // components, and natural end-of-sound detection.
    public partial class AudioHub
    {
        // The listener is taken from the upstream structure (AkAudioListener
        // marker on the player) — polled, because FirstPersonCharacter spawns late.
        // The same tick infers HelmetOn for fixed-visor suits (see below).
        IEnumerator EnsureListenerRoutine()
        {
            while (true)
            {
                EnsureAudioListener();
                UpdateHelmetInference();
                yield return new WaitForSeconds(1f);
            }
        }

        float _helmetInferred = -1f;   // value this hub last pushed for fixed-visor suits

        // Suits with a fixed visor (e.g. Proteus) never run the LowerVisor
        // animation, so the game never sends HelmetOn — yet the visor is
        // physically closed and the helmet must muffle the world and brighten
        // breathing, exactly like a closed togglable visor. While such a
        // helmet is worn we push HelmetOn=1 ourselves (read-only game state);
        // togglable visors stay fully game-driven (GlassPostEffect), and
        // unequip is covered by the game's own Raise() -> HelmetOn=0.
        void UpdateHelmetInference()
        {
            var mp = ZeroGravity.Objects.MyPlayer.Instance;
            bool fixedVisor = mp != null && mp.CurrentHelmet != null
                             && !mp.CurrentHelmet.IsVisorToggable;
            float want = fixedVisor ? 1f : 0f;
            if (Mathf.Approximately(want, _helmetInferred)) return;
            _helmetInferred = want;
            SetParam("HelmetOn", want);
        }

        // Paced AK_Marker cadence for posters that asked (flags bit4): the
        // dialogue typewriter pauses at '|' and waits for voice markers
        // (TextTypeEffect.OnVoiceMarkerReached -> OnMarkerEvent) — without
        // markers the cutscene window hangs mid-text. Cadence approximates
        // the real marker times (they live in the original banks only).
        const float MarkerInterval = 1.5f;

        // Natural end of a sound: finished voices leave the pool — otherwise
        // they would linger forever and the one-source/one-sound guard would
        // keep suppressing new posts (including UI clicks).
        IEnumerator ReleaseFinishedRoutine()
        {
            var wait = new WaitForSeconds(0.2f);
            while (true)
            {
                yield return wait;
                foreach (Playing pl in Snapshot())
                {
                    // The posting GameObject was destroyed (module scene
                    // unload) — Wwise stops such voices too. Releasing fires
                    // EndOfEvent, so the game can post again once its objects
                    // exist in the new scene (heartbeat/breathing on 'HealthSounds').
                    if (!pl.followListener && pl.go == null) { Release(pl); continue; }
                    if (pl.fadeCo != null) continue;   // a fade finishes (and releases) by itself
                    if (pl.paused) continue;           // paused is not ended
                    // Paced AK_Marker: unblocks '|' pauses of the dialogue
                    // typewriter while the voice is still playing.
                    if (pl.cb != null && (pl.cbFlags & 4) != 0 && pl.src != null
                        && pl.src.isPlaying && Time.time >= pl.nextMarkerAt)
                    {
                        pl.nextMarkerAt = Time.time + MarkerInterval;
                        try { pl.cb(pl.cookie, AkCallbackType.AK_Marker, null); }
                        catch (System.Exception e)
                        {
                            Debug.LogWarning("[AudioHub] AK_Marker callback failed: " + e.Message);
                        }
                    }
                    if (pl.src == null) { Release(pl); continue; }
                    if (pl.src.loop) continue;         // loops never end on their own
                    if (!pl.src.isPlaying) Release(pl);
                }
                // A SetSwitch-deferred voice has finished (or was stopped):
                // re-post now — the trigger is re-evaluated against the
                // CURRENT switch values (walk>run starts after the breath ends).
                if (_switchRepost.Count > 0)
                {
                    bool pendingAlive = false;
                    foreach (Playing p in _playing)
                        if (p.switchPending) { pendingAlive = true; break; }
                    if (!pendingAlive)
                    {
                        var evs = new List<string>(_switchRepost);
                        _switchRepost.Clear();
                        foreach (string ev in evs)
                        {
                            LogRouted("[AudioHub] routed -> " + ev + " (switch deferred)");
                            try { Post(ev); }
                            catch (System.Exception e)
                            {
                                Debug.LogWarning("[AudioHub] deferred switch re-post '" + ev + "' failed: " + e.Message);
                            }
                        }
                    }
                }
                // Revive always-alive voices lost to a pool steal (GetFree)
                // and the breath-chain revival queued by Release — bounded per
                // tick: a resurrect itself may steal again while pool is full.
                for (int g = 0; g < 4 && _resurrectPending.Count > 0; g++)
                {
                    string rev = _resurrectPending[0];
                    _resurrectPending.RemoveAt(0);
                    Resurrect(rev);
                }
            }
        }

        // WorldScene ships without a UnityEngine.AudioListener (only the
        // AkAudioListener marker on FirstPersonCharacter) — attach one to the
        // marker object automatically, never by hand in the scene.
        void EnsureAudioListener()
        {
            var existing = FindFirstObjectByType<AudioListener>();
            if (existing != null)
            {
                _listenerTf = existing.transform;   // already there — leave it, cache the transform
                return;
            }
            var aal = FindFirstObjectByType<AkAudioListener>();
            if (aal == null) return;                                      // player not spawned yet
            Camera cam = aal.GetComponent<Camera>();
            if (cam == null) cam = aal.GetComponentInParent<Camera>();
            GameObject target = cam != null ? cam.gameObject : aal.gameObject;
            target.AddComponent<AudioListener>();
            _listenerTf = target.transform;
            Log("[AudioHub] AudioListener added on '" + target.name + "' (from AkAudioListener)");
        }

        // Every frame, 3D sources track their posting object (Wwise follows the
        // GameObject transform per frame — a one-time copy at spawn freezes the
        // sound while the emitter drifts away, e.g. DebrisEffect on the station).
        // Sources posted without a GameObject ride the listener instead; if the
        // emitter was destroyed the source keeps its last position.
        public void UpdateFollowPositions()
        {
            for (int i = 0; i < _playing.Count; i++)
            {
                Playing p = _playing[i];
                if (p.src == null || p.src.spatialBlend <= 0f) continue;   // 2D — position irrelevant
                if (p.go != null)
                {
                    p.src.transform.position = p.go.transform.position;
                }
                else if (p.followListener && _listenerTf != null)
                {
                    p.src.transform.position = _listenerTf.position;
                }
            }
        }

        string ListenerName()
        {
            var al = FindFirstObjectByType<AudioListener>();
            if (al != null) return al.gameObject.name;
            var aal = FindFirstObjectByType<AkAudioListener>();
            return aal != null ? aal.gameObject.name + " (AkAudioListener)" : "NONE";
        }

        // Reverb zones: scene AkRoom objects (Wwise integration) -> Unity
        // AudioReverbZone — counterparts of the RoomSmall/Medium/Large/Huge
        // auxiliary buses (RoomVerb) from the original Init.bnk.
        void EnsureReverbZones()
        {
            int rooms = 0, made = 0;
            foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || mb.GetType().Name != "AkRoom") continue;
                rooms++;
                if (mb.GetComponent<AudioReverbZone>() != null) continue;

                var zone = mb.gameObject.AddComponent<AudioReverbZone>();
                var col = mb.GetComponent<Collider>();
                float r = col != null ? Mathf.Max(1.5f, col.bounds.extents.magnitude) : 6f;
                zone.minDistance = r * 0.9f;   // inside the room — full preset
                zone.maxDistance = r * 1.3f;   // past the walls — fade out
                zone.reverbPreset = RoomPreset(mb, col);
                made++;
            }
            Log(rooms > 0
                ? "[AudioHub] reverb zones: AkRoom=" + rooms + ", zones added=" + made
                : "[AudioHub] reverb zones: no AkRoom in scene (skipped)");
        }

        AudioReverbPreset RoomPreset(MonoBehaviour mb, Collider col)
        {
            // 1) More precise — aux bus name from the reverbAuxBus field
            //    (reflection: the AkRoom type comes from the game project).
            string aux = null;
            try
            {
                var f = mb.GetType().GetField("reverbAuxBus");
                var auxObj = f != null ? f.GetValue(mb) : null;
                if (auxObj != null)
                {
                    var pr = auxObj.GetType().GetProperty("Name")
                          ?? auxObj.GetType().GetProperty("name");
                    if (pr != null) aux = pr.GetValue(auxObj) as string;
                }
            }
            catch (System.Exception) { }
            if (aux == "RoomSmall") return AudioReverbPreset.Room;
            if (aux == "RoomMedium") return AudioReverbPreset.Concerthall;
            if (aux == "RoomLarge") return AudioReverbPreset.Auditorium;
            if (aux == "RoomHuge") return AudioReverbPreset.Cave;

            // 2) Fallback — by room volume (preset mapping of the original RoomVerb).
            float vol = col != null
                ? col.bounds.size.x * col.bounds.size.y * col.bounds.size.z
                : 1000f;
            if (vol < 600f) return AudioReverbPreset.Room;
            if (vol < 6000f) return AudioReverbPreset.Concerthall;
            if (vol < 60000f) return AudioReverbPreset.Auditorium;
            return AudioReverbPreset.Cave;
        }
    }
}
