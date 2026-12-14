using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    public readonly struct StrikeCandidate
    {
        public readonly int Key;
        public readonly float Distance, Alignment;
        public readonly bool Visible;
        public StrikeCandidate(int key, float distance, float alignment, bool visible)
        {
            Key = key; Distance = distance; Alignment = alignment; Visible = visible;
        }
    }

    // Selection is independent of the candidate's role or assigned-target status.
    public static class StrikeSelection
    {
        public static int? Choose(IEnumerable<StrikeCandidate> candidates, float range, float minimumAlignment)
        {
            if (!(range > 0) || float.IsInfinity(range)) throw new ArgumentOutOfRangeException(nameof(range));
            if (!(minimumAlignment >= -1 && minimumAlignment <= 1))
                throw new ArgumentOutOfRangeException(nameof(minimumAlignment));
            StrikeCandidate? best = null;
            foreach (var c in candidates)
            {
                if (!c.Visible || !(c.Distance >= 0 && c.Distance <= range) ||
                    !(c.Alignment >= minimumAlignment && c.Alignment <= 1)) continue;
                if (!best.HasValue || c.Alignment > best.Value.Alignment ||
                    (c.Alignment == best.Value.Alignment && (c.Distance < best.Value.Distance ||
                    (c.Distance == best.Value.Distance && c.Key < best.Value.Key))))
                    best = c;
            }
            return best.HasValue ? best.Value.Key : (int?)null;
        }
    }
}
