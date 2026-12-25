using System.Collections.Generic;
using UnityEngine;

namespace Hellion.Audio
{
    // Console output switches for [AudioHub]. Edit these flags to trim the
    // Unity console without rebuilding the log pipeline:
    //   Enabled         — master switch (false silences every AudioHub line);
    //   Routed/Plays/Seq/Params/Stops/Throttles — per-category lines;
    //   MutedSubstrings — drops any line that contains one of these strings
    //                     (e.g. the per-frame MyJetpackThrustStop spam).
    public partial class AudioHub
    {
        public static class LogConfig
        {
            public static bool Enabled = true;
            public static bool Routed = true;
            public static bool Plays = true;
            public static bool Seq = true;
            public static bool Params = true;
            public static bool Stops = true;
            public static bool Throttles = true;    // one line per throttled (GameObject, event) pair

            // Lines containing any of these substrings are never printed.
            public static readonly HashSet<string> MutedSubstrings =
                new HashSet<string> { "MyJetpackThrustStop" };
        }

        static void Log(string msg)
        {
            if (!LogConfig.Enabled) return;
            foreach (string s in LogConfig.MutedSubstrings)
                if (msg.Contains(s)) return;
            Debug.Log(msg);
        }

        static void LogRouted(string msg)
        {
            if (LogConfig.Routed) Log(msg);
        }

        static void LogPlay(string msg)
        {
            if (LogConfig.Plays) Log(msg);
        }

        static void LogSeq(string msg)
        {
            if (LogConfig.Seq) Log(msg);
        }

        static void LogParam(string msg)
        {
            if (LogConfig.Params) Log(msg);
        }

        static void LogStop(string msg)
        {
            if (LogConfig.Stops) Log(msg);
        }
    }
}
