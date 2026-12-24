using System;

namespace Maskyr.Rules
{
    // Optional targeting strategy. Existing score-only rule registrations retain ring semantics.
    public interface IContractRules
    {
        int TargetOffset(int rosterSize,long elapsedMs);
        bool AdvanceOnHit {get;}
        long RemainingMs(long elapsedMs);
    }
    // One target and one pursuer each; a kill or a mistake hands out a new target.
    public interface IPursuitRules:IModeRules {}
    public sealed class ContractRules:IPursuitRules
    {
        private readonly DeathmatchRules scoring=new();
        public string Id=>PracticeModeCatalog.Contract;
        public long RespawnMs=>3000;
        public long StrikeCooldownMs=>1000;
        public int Score(StrikeResult result,bool blended)=>scoring.Score(result,blended);
    }
    public sealed class WantedRules:IModeRules,IContractRules
    {
        private readonly DeathmatchRules scoring=new();
        public string Id=>PracticeModeCatalog.Wanted;
        public long RespawnMs=>3000;
        public long StrikeCooldownMs=>1000;
        public bool AdvanceOnHit=>false;
        public int Score(StrikeResult result,bool blended)=>scoring.Score(result,blended);
        public int TargetOffset(int rosterSize,long elapsedMs)=>1+(int)((elapsedMs/30000)%(rosterSize-1));
        public long RemainingMs(long elapsedMs)=>30000-elapsedMs%30000;
    }
    public sealed class AssassinateRules:IModeRules,IContractRules
    {
        private readonly DeathmatchRules scoring=new();
        public string Id=>PracticeModeCatalog.Assassinate;
        public long RespawnMs=>3000;
        public long StrikeCooldownMs=>1000;
        public bool AdvanceOnHit=>false;
        public int Score(StrikeResult result,bool blended)=>scoring.Score(result,blended);
        public int TargetOffset(int rosterSize,long elapsedMs)=>0;
        public long RemainingMs(long elapsedMs)=>0;
    }
    public static class PracticeModeCatalog
    {
        public const string Deathmatch="deathmatch",Wanted="wanted",Assassinate="assassinate",Manhunt="manhunt",Contract="contract";
        public static bool Supports(string id)=>id==Deathmatch||id==Wanted||id==Assassinate||id==Manhunt||id==Contract;
        public static IModeRules Create(string id)
        {
            var registry=new ModeRegistry();
            registry.Register(new DeathmatchRules());
            registry.Register(new WantedRules());
            registry.Register(new AssassinateRules());
            registry.Register(new ManhuntRules());
            registry.Register(new ContractRules());
            if(!Supports(id))throw new ArgumentException("Unsupported practice mode.",nameof(id));
            return registry.Get(id);
        }
    }
}
