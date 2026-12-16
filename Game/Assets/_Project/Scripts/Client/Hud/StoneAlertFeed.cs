using System.Collections.Generic;
using UnityEngine;

namespace WaterWar.Client.Hud
{
    // Pure timed list of "stone destroyed" alerts. Newest entry first. Inputs may be null, NaN or hostile; output is always safe for rich text.
    public class StoneAlertFeed
    {
        public const string DefaultFormat = "{0} takımının taşı yok edildi";
        public const string UnknownTeamName = "?";
        public const int MaxNameLength = 24;
        public const int DefaultMaxEntries = 5;
        public const float DefaultVisibleSeconds = 4f;
        public const float DefaultFadeSeconds = 0.5f;

        public readonly struct Entry
        {
            public readonly string TeamName;
            public readonly Color Color;
            public readonly float StartTime;

            public Entry(string teamName, Color color, float startTime)
            {
                TeamName = teamName;
                Color = color;
                StartTime = startTime;
            }
        }

        readonly List<Entry> entries = new List<Entry>();
        readonly float visibleSeconds;
        readonly float fadeSeconds;
        readonly int maxEntries;

        public StoneAlertFeed(float visibleSeconds = DefaultVisibleSeconds, float fadeSeconds = DefaultFadeSeconds, int maxEntries = DefaultMaxEntries)
        {
            this.visibleSeconds = float.IsNaN(visibleSeconds) || visibleSeconds <= 0f ? DefaultVisibleSeconds : visibleSeconds;
            this.fadeSeconds = float.IsNaN(fadeSeconds) ? 0f : Mathf.Clamp(fadeSeconds, 0f, this.visibleSeconds);
            this.maxEntries = Mathf.Max(1, maxEntries);
        }

        public IReadOnlyList<Entry> Entries => entries;
        public int Count => entries.Count;

        // Return false and ignore the alert when the time is not finite.
        public bool Add(string teamName, Color color, float now)
        {
            if (!IsFinite(now))
                return false;
            entries.Insert(0, new Entry(SanitizeName(teamName), color, now));
            if (entries.Count > maxEntries)
                entries.RemoveAt(entries.Count - 1);
            return true;
        }

        public void Prune(float now)
        {
            if (!IsFinite(now))
                return;
            for (int i = entries.Count - 1; i >= 0; i--)
                if (now - entries[i].StartTime >= visibleSeconds)
                    entries.RemoveAt(i);
        }

        public float Alpha(Entry entry, float now)
        {
            if (!IsFinite(now))
                return 1f;
            float remaining = visibleSeconds - (now - entry.StartTime);
            if (remaining <= 0f)
                return 0f;
            if (fadeSeconds <= 0f || remaining >= fadeSeconds)
                return 1f;
            return remaining / fadeSeconds;
        }

        public static string SanitizeName(string teamName)
        {
            if (string.IsNullOrWhiteSpace(teamName))
                return UnknownTeamName;
            var cleaned = new System.Text.StringBuilder(teamName.Length);
            foreach (char c in teamName)
            {
                if (c == '<' || c == '>')
                    continue;
                cleaned.Append(char.IsControl(c) ? ' ' : c);
            }
            string result = cleaned.ToString().Trim();
            if (result.Length == 0)
                return UnknownTeamName;
            return result.Length > MaxNameLength ? result.Substring(0, MaxNameLength).TrimEnd() : result;
        }

        // Alpha is not part of the string; apply it on the Text.
        public static string FormatLine(string format, string teamName, Color color)
        {
            string coloured = "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + SanitizeName(teamName) + "</color>";
            if (string.IsNullOrEmpty(format))
                format = DefaultFormat;
            try
            {
                return string.Format(format, coloured);
            }
            catch (System.FormatException)
            {
                return string.Format(DefaultFormat, coloured);
            }
        }

        static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
