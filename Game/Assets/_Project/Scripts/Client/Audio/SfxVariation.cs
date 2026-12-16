using System;
using System.Collections.Generic;

namespace WaterWar.Client.Audio
{
    // Limit simultaneous voices per sound key. Time and duration are injected so the logic stays testable.
    public class VoiceLimiter
    {
        readonly Dictionary<string, List<float>> endTimes = new Dictionary<string, List<float>>();

        public bool TryAcquire(string key, int limit, float now, float duration)
        {
            if (limit <= 0)
                return false;

            if (!endTimes.TryGetValue(key, out var ends))
            {
                ends = new List<float>();
                endTimes[key] = ends;
            }

            ends.RemoveAll(end => end <= now);
            if (ends.Count >= limit)
                return false;

            ends.Add(now + Math.Max(0f, duration));
            return true;
        }

        public int ActiveCount(string key, float now)
        {
            if (!endTimes.TryGetValue(key, out var ends))
                return 0;
            int count = 0;
            foreach (float end in ends)
            {
                if (end > now)
                    count++;
            }
            return count;
        }

        public void Clear() => endTimes.Clear();
    }

    // Pick clip index, pitch and volume with an injectable random source (returns [0,1]).
    public class SfxVariation
    {
        readonly Func<float> random01;
        readonly Dictionary<string, int> lastIndexByKey = new Dictionary<string, int>();

        public SfxVariation(Func<float> random01)
        {
            this.random01 = random01 ?? throw new ArgumentNullException(nameof(random01));
        }

        // Return -1 when there is nothing to pick. Avoid repeating the previous index of the same key.
        public int PickIndex(string key, int count)
        {
            if (count <= 0)
            {
                lastIndexByKey.Remove(key);
                return -1;
            }
            if (count == 1)
            {
                lastIndexByKey[key] = 0;
                return 0;
            }

            int index = Math.Min((int)(random01() * (count - 1)), count - 2);
            if (lastIndexByKey.TryGetValue(key, out int last) && last >= 0 && last < count && index >= last)
                index++;
            lastIndexByKey[key] = index;
            return index;
        }

        public void Clear() => lastIndexByKey.Clear();

        public float Range(float min, float max)
        {
            if (max < min)
                (min, max) = (max, min);
            return min + (max - min) * Math.Min(Math.Max(random01(), 0f), 1f);
        }
    }
}
