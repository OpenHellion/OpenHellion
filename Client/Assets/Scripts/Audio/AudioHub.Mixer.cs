using System.Collections.Generic;
using UnityEngine;

namespace Hellion.Audio
{
    // Mixing: bus gain factors, RTPC curves, bindings, spatial setup.
    public partial class AudioHub
    {
        // One-shot polyphony per (object, sound): how many simultaneous
        // instances a non-looping sound may keep before the oldest is evicted.
        const int PolyphonyCap = 3;

        // 2D: ambience (surrounds the listener), voice/radio (in-ear),
        // player body sounds on the Character buses (heartbeat, breathing —
        // always at the ears), UI at root. Jetpack/thrust nozzle whooshes are
        // excluded — they must stay 3D positional (sound comes from nozzles).
        static bool Is2DBus(string busPath, string soundName)
        {
            if (soundName != null &&
                (soundName.Contains("Jetpack") || soundName.Contains("Thrust")))
                return false;
            if (string.IsNullOrEmpty(busPath)) return true;
            return busPath == "Master Audio Bus"
                || busPath.Contains("Ambience")
                || busPath.Contains("Voice")
                || busPath.Contains("Character");
        }

        // Helmet and pressure — counterparts of HelmetEQ / LowPressureEQ from
        // the original Init.bnk: a closed visor and falling pressure muffle
        // world audio through a low-pass filter.
        float MuffleCutoff(string busPath)
        {
            if (string.IsNullOrEmpty(busPath)) return 22050f;
            float cutoff = 22050f;
            if (busPath.Contains("/Pressure")) // LowPressureEQ sits on the Pressure bus
            {
                float pr = Mathf.Clamp01(GetParam("Pressure", 1f));    // 0..1, init 1
                cutoff = Mathf.Min(cutoff, Mathf.Lerp(22050f, 3500f, 1f - pr));
            }
            if (busPath.Contains("/EffectsVolume")) // HelmetEQ sits on EffectsVolume
            {
                float hel = Mathf.Clamp01(GetParam("HelmetOn", 0f));   // 0..1, init 0
                cutoff = Mathf.Min(cutoff, Mathf.Lerp(22050f, 6500f, hel));
            }
            return cutoff;
        }

        public static float DbToLinear(float db)
        {
            return Mathf.Pow(10f, db / 20f);
        }

        /// Linear interpolation along curve points; values outside the range
        /// clamp to the first/last point.
        public static float EvalCurve(Point[] pts, float x)
        {
            if (pts == null || pts.Length == 0) return x;
            if (x <= pts[0].x) return pts[0].y;
            for (int i = 1; i < pts.Length; i++)
            {
                if (x <= pts[i].x)
                {
                    Point a = pts[i - 1];
                    Point b = pts[i];
                    float t = Mathf.InverseLerp(a.x, b.x, x);
                    return Mathf.Lerp(a.y, b.y, t);
                }
            }
            return pts[pts.Length - 1].y;
        }

        // ---- RTPC bindings -> gain (ducking and friends) ----
        // VoiceDuck ducks the WorldMixer bus, HealthDuck the Breathing/Heartbeat
        // sounds, MasterVolume the Master Audio Bus, etc. mixer.SetFloat is not
        // available (no exposed parameters), so the multiplier is applied on
        // the hub side. Lowpass/Pitch bindings are handled elsewhere.

        void ApplyBindings(string control, float value)
        {
            foreach (BindingDef b in AudioRegistry.Bindings)
            {
                if (b.control != control) continue;
                if (b.prop == "Volume")
                {
                    float factor = DbToLinear(EvalCurve(b.pts, value));
                    if (IsBusTarget(b.target)) _busBind[b.target] = factor;
                    else _soundBind[b.target] = factor;
                }
                else if (b.prop == "Lowpass")
                {
                    // Wwise Lowpass: small value = muffled; 0/1 = fully open.
                    float hz = EvalCurve(b.pts, value);
                    _soundLowpass[b.target] = hz <= 1f ? 22050f : Mathf.Clamp(hz, 10f, 22050f);
                }
                // "Pitch" / "BypassEffect0" — not implemented yet.
            }
        }

        static bool IsBusTarget(string target)
        {
            for (int i = 0; i < AudioRegistry.BusPaths.Length; i++)
            {
                string p = AudioRegistry.BusPaths[i];
                if (p == target || p.EndsWith("/" + target)) return true;
            }
            return false;
        }

        float BusFactor(string busPath)
        {
            if (string.IsNullOrEmpty(busPath)) return 1f;
            float f = 1f;
            foreach (var kv in _busBind)
                if (busPath == kv.Key || busPath.EndsWith("/" + kv.Key)) f *= kv.Value;
            return f;
        }

        // Gain from bus RTPCs (MasterVolume, AmbienceVolume, ...): the curve
        // result lives in _busDb and applies hierarchically — master affects
        // the whole subtree, leaf buses only their own.
        float BusDbFactor(string busPath)
        {
            if (string.IsNullOrEmpty(busPath) || _busDb.Count == 0) return 1f;
            float f = 1f;
            foreach (var kv in _busDb)
                if (busPath == kv.Key || busPath.StartsWith(kv.Key + "/"))
                    f *= DbToLinear(kv.Value);
            return f;
        }

        float SoundFactor(string soundName, string targetId = null)
        {
            // ==========================================================
            // [PATCHED] MUTE — DEFAULT WAS: bank volume_db = -11 dB
            // IMPACT_Metal_Scrap_Deep_Pipe_stereo under the Spark
            // container (welder breakdown "hammer", short_id=59592137)
            // plays at -11 dB in the ORIGINAL bank. PATCHED HERE: 0
            // (silent) — only this Spark instance; the other Deep_Pipe
            // copies (DamageImpact/Breach/Creak) keep the default -11 dB.
            // DELETE the return-0f line below to restore the default.
            // ==========================================================
            if (soundName == "IMPACT_Metal_Scrap_Deep_Pipe_stereo"
                && targetId == "{BD0A603A-E970-530F-BA44-6EF9128937FF}")
                return 0f;
            float f;
            return soundName != null && _soundBind.TryGetValue(soundName, out f) ? f : 1f;
        }

        /// Game environment (Room*) -> Unity reverb presets.
        static AudioReverbPreset EnvPreset(string env)
        {
            switch (env)
            {
                case "RoomSmall": return AudioReverbPreset.Room;
                case "RoomMedium": return AudioReverbPreset.Concerthall; // Unity6: Hall renamed to Concerthall
                case "RoomLarge": return AudioReverbPreset.Auditorium;
                case "RoomHuge": return AudioReverbPreset.Cave;
                default: return AudioReverbPreset.Off;
            }
        }

        /// Precise attenuation: Wwise curve (m -> dB) from the registry mapped
        /// to a Unity CustomRolloff. Keys are densified because Unity
        /// interpolates linearly in gain while Wwise interpolates in dB —
        /// without densification the falloff would be too gentle.
        static void ApplyAtten(AudioSource src, string name)
        {
            Point[] curve = null;
            for (int i = 0; i < AudioRegistry.Attenuations.Length; i++)
            {
                if (AudioRegistry.Attenuations[i].name == name)
                {
                    curve = AudioRegistry.Attenuations[i].pts;
                    break;
                }
            }

            if (curve == null || curve.Length < 2)
            {
                // Fallback: linear min/max parsed from "Attenuation_NNm".
                float m = ParseMeters(name);
                src.spatialBlend = 1f;
                src.minDistance = Mathf.Min(1f, m * 0.25f);
                src.maxDistance = m;
                src.rolloffMode = AudioRolloffMode.Linear;
                return;
            }

            const int STEPS = 8; // keys per curve segment
            var keys = new List<Keyframe>((curve.Length - 1) * STEPS + 1);
            for (int i = 0; i < curve.Length - 1; i++)
            {
                float x0 = curve[i].x, y0 = curve[i].y;
                float x1 = curve[i + 1].x, y1 = curve[i + 1].y;
                for (int k = 0; k < STEPS; k++)
                {
                    float t = k / (float)STEPS;
                    keys.Add(new Keyframe(Mathf.Lerp(x0, x1, t),
                                          DbToLinear(Mathf.Lerp(y0, y1, t))));
                }
            }
            Point last = curve[curve.Length - 1];
            keys.Add(new Keyframe(last.x, DbToLinear(last.y)));

            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff,
                               new AnimationCurve(keys.ToArray()));
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Custom;
            src.minDistance = Mathf.Max(0.01f, curve[0].x);
            src.maxDistance = last.x;
        }

        /// "Attenuation_20m" -> 20
        static float ParseMeters(string atten)
        {
            var m = System.Text.RegularExpressions.Regex.Match(atten, @"\d+(?:\.\d+)?");
            float v;
            if (m.Success &&
                float.TryParse(m.Value, System.Globalization.NumberStyles.Float,
                               System.Globalization.CultureInfo.InvariantCulture, out v) &&
                v > 0f)
                return v;
            return 50f;
        }
    }
}
