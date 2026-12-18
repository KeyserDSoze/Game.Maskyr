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
        public static bool IsEligible(StrikeCandidate candidate,float range,float minimumAlignment)=>
            candidate.Visible&&candidate.Distance>=0&&candidate.Distance<=range&&
            candidate.Alignment>=minimumAlignment&&candidate.Alignment<=1;

        public static bool IsBetter(StrikeCandidate candidate,StrikeCandidate? best)=>
            !best.HasValue||candidate.Alignment>best.Value.Alignment||
            (candidate.Alignment==best.Value.Alignment&&(candidate.Distance<best.Value.Distance||
            (candidate.Distance==best.Value.Distance&&candidate.Key<best.Value.Key)));

        public static int? Choose(IEnumerable<StrikeCandidate> candidates, float range, float minimumAlignment)
        {
            if (!(range > 0) || float.IsInfinity(range)) throw new ArgumentOutOfRangeException(nameof(range));
            if (!(minimumAlignment >= -1 && minimumAlignment <= 1))
                throw new ArgumentOutOfRangeException(nameof(minimumAlignment));
            StrikeCandidate? best = null;
            foreach (var c in candidates)
            {
                if(IsEligible(c,range,minimumAlignment)&&IsBetter(c,best))best=c;
            }
            return best.HasValue ? best.Value.Key : (int?)null;
        }
    }
}
