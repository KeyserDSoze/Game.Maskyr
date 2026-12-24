using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Server-owned, deterministic initiative. Every slot starts exactly once
    // per roster-sized cycle; a match seed offsets the first cycle.
    public static class ArenaInitiative
    {
        public static int FirstIndex(int seed,int tick,int count)
        {
            if(tick<1||count<2||count>8)throw new ArgumentOutOfRangeException(nameof(tick));
            return (int)((unchecked((uint)seed)%(uint)count+(uint)(tick-1)%(uint)count)%(uint)count);
        }
    }

    public enum StrikeResult { Rejected, Hit, WrongTarget, Civilian }

    // Targets eliminated, wrong strikes and times eliminated.
    public readonly struct MatchTally
    {
        public readonly int Targets,Mistakes,Falls;
        public MatchTally(int targets,int mistakes,int falls){Targets=targets;Mistakes=mistakes;Falls=falls;}
    }

    public interface IModeRules
    {
        string Id { get; }
        int Score(StrikeResult result, bool blended);
        long RespawnMs { get; }
        long StrikeCooldownMs { get; }
    }

    public sealed class DeathmatchRules : IModeRules
    {
        public string Id => "deathmatch";
        public long RespawnMs => 3000;
        public long StrikeCooldownMs => 1000;
        public int Score(StrikeResult result, bool blended)
        {
            switch (result)
            {
                case StrikeResult.Hit: return blended ? 150 : 100;
                case StrikeResult.WrongTarget: return -50;
                case StrikeResult.Civilian: return -100;
                default: return 0;
            }
        }
    }

    public sealed class ModeRegistry
    {
        private readonly Dictionary<string, IModeRules> modes = new(StringComparer.Ordinal);
        public void Register(IModeRules rules)
        {
            if (rules == null || string.IsNullOrWhiteSpace(rules.Id) || rules.RespawnMs <= 0 ||
                rules.StrikeCooldownMs <= 0 || modes.ContainsKey(rules.Id))
                throw new ArgumentException("Invalid or duplicate mode.");
            modes.Add(rules.Id, rules);
        }
        public IModeRules Get(string id) => modes[id];
    }

    // Single-owner simulation state. All inputs are internal observations, never raw network claims.
    // 0 is a civilian classification supplied by the future authoritative scene adapter, not an actor ID.
    public sealed class MatchSession
    {
        private sealed class Participant
        {
            public int Score, TargetIndex, Targets, Mistakes, Falls;
            public long RespawnAt, ReadyAt;
            public bool AwaitingPlacement;
        }

        private readonly IModeRules rules;
        #nullable enable
        private readonly IContractRules? contracts;
        private readonly ITeamModeRules? teams;
        private readonly bool pursuit;
#nullable restore
        private readonly Dictionary<int,int> indices=new();
        private readonly int[] ring;
        private readonly Dictionary<int, Participant> players = new();
        private readonly long duration;
        private readonly bool requireRespawnConfirmation;
        public long NowMs { get; private set; }
        public bool Finished => NowMs >= duration;
        public long RemainingMs => Math.Max(0, duration - NowMs);

        public MatchSession(IModeRules rules, IEnumerable<int> roster, long durationMs, int seed,bool requireRespawnConfirmation=false)
        {
            if (rules == null || rules.RespawnMs <= 0 || rules.StrikeCooldownMs <= 0)
                throw new ArgumentException("Invalid rules.");
            if (durationMs <= 0 || durationMs > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(durationMs));
            this.rules = rules;
            this.requireRespawnConfirmation=requireRespawnConfirmation;
            contracts=rules as IContractRules;
            teams=rules as ITeamModeRules;
            pursuit=rules is IPursuitRules;
            duration = durationMs;
            ring = roster.OrderBy(id => id).ToArray();
            if (ring.Length < 2 || ring.Any(id => id <= 0) || ring.Distinct().Count() != ring.Length)
                throw new ArgumentException("Roster must contain at least two unique positive IDs.");
            if(teams!=null&&(!ring.SequenceEqual(new[]{1,2,3,4})||durationMs<30000||durationMs>1800000||durationMs%30000!=0))
                throw new ArgumentException("Team mode requires four slots and equal 15-second checkpoint rounds.");
            var random = new Random(seed);
            for (int i = ring.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (ring[i], ring[j]) = (ring[j], ring[i]);
            }
            for (int i = 0; i < ring.Length; i++)
            {
                indices.Add(ring[i],i);
                players.Add(ring[i], new Participant { TargetIndex = (i + 1) % ring.Length });
            }
        }

        public int TargetOf(int actor)
        {
            if(teams!=null)return 0;
            if(contracts==null)return ring[players[actor].TargetIndex];
            int offset=contracts.TargetOffset(ring.Length,NowMs);
            if(offset<0||offset>=ring.Length)throw new InvalidOperationException("Invalid contract offset.");
            return offset==0?0:ring[(indices[actor]+offset)%ring.Length];
        }
        public long ContractRemainingMs=>Finished?0:Math.Min(RemainingMs,contracts?.RemainingMs(NowMs)??0);
        public int TeamOf(int actor)=>teams?.TeamOf(actor)??0;
        public int Round=>teams?.RoundOf(NowMs,duration)??0;
        public long RoundRemainingMs=>teams?.RoundRemainingMs(NowMs,duration)??0;
        public bool IsHunter(int actor)=>teams?.IsHunter(actor,NowMs,duration)??false;
        public int TeamScoreOf(int actor)=>teams==null?0:players.Where(p=>TeamOf(p.Key)==TeamOf(actor)).Sum(p=>p.Value.Score);
        public bool CanStrike(int actor)=>teams==null||IsHunter(actor);
        public bool IsOpponent(int actor,int victim)=>actor!=victim&&players.ContainsKey(victim)&&
            (teams==null?(TargetOf(actor)==0||TargetOf(actor)==victim):TeamOf(actor)!=TeamOf(victim));
        public int ScoreOf(int actor) => players[actor].Score;
        public MatchTally TallyOf(int actor)
        {var p=players[actor];return new MatchTally(p.Targets,p.Mistakes,p.Falls);}
        public bool IsAlive(int actor) => players.TryGetValue(actor, out var p) && !p.AwaitingPlacement && NowMs >= p.RespawnAt;

        // Explicit-placement adapters own successful positioning. The domain
        // cannot restore life before both the delay and that confirmation.
        public bool CanRespawn(int actor)=>!Finished&&players.TryGetValue(actor,out var p)&&
            p.AwaitingPlacement&&NowMs>=p.RespawnAt;
        public bool ConfirmRespawn(int actor)
        {
            if(!CanRespawn(actor))return false;
            var p=players[actor];
            p.AwaitingPlacement=false;
            p.RespawnAt=NowMs;
            return true;
        }

        public void AdvanceTo(long timeMs)
        {
            if (timeMs < NowMs) throw new ArgumentOutOfRangeException(nameof(timeMs));
            if(teams!=null)
            {
                long interval=teams.SurvivalIntervalMs;
                for(long at=(NowMs/interval+1)*interval;at<=Math.Min(timeMs,duration);at+=interval)
                    foreach(var player in players)
                        // A completed interval must be uninterrupted logical life; a respawn
                        // inside the interval cannot earn its survival reward.
                        if(!teams.IsHunter(player.Key,at-1,duration)&&!player.Value.AwaitingPlacement&&player.Value.RespawnAt<=at-interval)
                            player.Value.Score=checked(player.Value.Score+teams.SurvivalScore);
            }
            NowMs = timeMs;
        }

        // geometryValid and blended must be derived by the authoritative simulation, not by the client.
        public StrikeResult Strike(int actor, int victim, bool geometryValid, bool blended)
        {
            if (Finished || !geometryValid || actor == victim ||
                !players.TryGetValue(actor, out var attacker) || !CanStrike(actor) || !IsAlive(actor) || NowMs < attacker.ReadyAt ||
                (victim != 0 && !IsAlive(victim)))
                return StrikeResult.Rejected;

            var result = victim == 0 ? StrikeResult.Civilian :
                IsOpponent(actor,victim) ? StrikeResult.Hit : StrikeResult.WrongTarget;
            int score = checked(attacker.Score + rules.Score(result, blended));
            long ready = checked(NowMs + rules.StrikeCooldownMs);
            long respawn = result == StrikeResult.Hit ? checked(NowMs + rules.RespawnMs) : 0;
            attacker.Score = score;
            attacker.ReadyAt = ready;
            if (result == StrikeResult.Hit){attacker.Targets++;players[victim].Falls++;}
            else attacker.Mistakes++;
            if (result == StrikeResult.Hit)
            {
                players[victim].RespawnAt = respawn;
                players[victim].AwaitingPlacement=requireRespawnConfirmation;
                if(teams==null&&!pursuit&&(contracts==null||contracts.AdvanceOnHit))
                {
                    do { attacker.TargetIndex = (attacker.TargetIndex + 1) % ring.Length; }
                    while (ring[attacker.TargetIndex] == actor);
                }
            }
            if(pursuit)ChangeTarget(actor);
            return result;
        }

        // Everybody keeps exactly one target and one pursuer: the actor trades
        // targets with whoever was hunting the person it takes on next.
        private void ChangeTarget(int actor)
        {
            var me=players[actor];
            for(int step=1;step<ring.Length;step++)
            {
                int next=(me.TargetIndex+step)%ring.Length;
                var hunter=players.First(p=>p.Value.TargetIndex==next);
                if(ring[next]==actor||hunter.Key==ring[me.TargetIndex])continue;
                (hunter.Value.TargetIndex,me.TargetIndex)=(me.TargetIndex,next);
                return;
            }
            // Three players only form a circle; turn it the other way round.
            if(ring.Length!=3)return;
            var hunters=players.ToDictionary(p=>Array.IndexOf(ring,p.Key),p=>p.Value.TargetIndex);
            foreach(var pair in hunters)players[ring[pair.Value]].TargetIndex=pair.Key;
        }

        // All tied leaders are returned; the future match authority decides draw/XP semantics.
        public int[] Winners()
        {
            if (!Finished) throw new InvalidOperationException("Match is not finished.");
            if(teams!=null)
            {
                int best=players.Keys.Max(TeamScoreOf);
                return players.Keys.Where(id=>TeamScoreOf(id)==best).OrderBy(id=>id).ToArray();
            }
            var max = players.Values.Max(p => p.Score);
            return players.Where(p => p.Value.Score == max).Select(p => p.Key).OrderBy(id => id).ToArray();
        }
    }
}
