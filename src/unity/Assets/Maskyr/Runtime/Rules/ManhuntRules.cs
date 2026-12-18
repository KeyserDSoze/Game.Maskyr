using System;

namespace Maskyr.Rules
{
    // Team assignment is derived from the server-allocated slots, never an input claim.
    public interface ITeamModeRules
    {
        int TeamOf(int slot);
        int RoundOf(long elapsed,long duration);
        bool IsHunter(int slot,long elapsed,long duration);
        long RoundRemainingMs(long elapsed,long duration);
        long SurvivalIntervalMs {get;}
        int SurvivalScore {get;}
    }

    public sealed class ManhuntRules:IModeRules,ITeamModeRules
    {
        private readonly DeathmatchRules scoring=new();
        public string Id=>PracticeModeCatalog.Manhunt;
        public long RespawnMs=>3000;
        public long StrikeCooldownMs=>1000;
        public long SurvivalIntervalMs=>15000;
        public int SurvivalScore=>50;
        public int Score(StrikeResult result,bool blended)=>scoring.Score(result,blended);
        public int TeamOf(int slot)=>slot>=1&&slot<=2?1:slot>=3&&slot<=4?2:throw new ArgumentOutOfRangeException(nameof(slot));
        public int RoundOf(long elapsed,long duration)=>elapsed<duration/2?1:2;
        public bool IsHunter(int slot,long elapsed,long duration)=>TeamOf(slot)==RoundOf(elapsed,duration);
        public long RoundRemainingMs(long elapsed,long duration)=>Math.Max(0,(RoundOf(elapsed,duration)==1?duration/2:duration)-elapsed);
    }
}
