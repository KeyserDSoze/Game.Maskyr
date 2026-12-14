using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    public enum StrikeResult { Rejected, Hit, WrongTarget, Civilian }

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
            public int Score, TargetIndex;
            public long RespawnAt, ReadyAt;
        }

        private readonly IModeRules rules;
        #nullable enable
        private readonly IContractRules? contracts;
#nullable restore
        private readonly Dictionary<int,int> indices=new();
        private readonly int[] ring;
        private readonly Dictionary<int, Participant> players = new();
        private readonly long duration;
        public long NowMs { get; private set; }
        public bool Finished => NowMs >= duration;
        public long RemainingMs => Math.Max(0, duration - NowMs);

        public MatchSession(IModeRules rules, IEnumerable<int> roster, long durationMs, int seed)
        {
            if (rules == null || rules.RespawnMs <= 0 || rules.StrikeCooldownMs <= 0)
                throw new ArgumentException("Invalid rules.");
            if (durationMs <= 0 || durationMs > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(durationMs));
            this.rules = rules;
            contracts=rules as IContractRules;
            duration = durationMs;
            ring = roster.OrderBy(id => id).ToArray();
            if (ring.Length < 2 || ring.Any(id => id <= 0) || ring.Distinct().Count() != ring.Length)
                throw new ArgumentException("Roster must contain at least two unique positive IDs.");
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
            if(contracts==null)return ring[players[actor].TargetIndex];
            int offset=contracts.TargetOffset(ring.Length,NowMs);
            if(offset<0||offset>=ring.Length)throw new InvalidOperationException("Invalid contract offset.");
            return offset==0?0:ring[(indices[actor]+offset)%ring.Length];
        }
        public long ContractRemainingMs=>Finished?0:Math.Min(RemainingMs,contracts?.RemainingMs(NowMs)??0);
        public int ScoreOf(int actor) => players[actor].Score;
        public bool IsAlive(int actor) => players.TryGetValue(actor, out var p) && NowMs >= p.RespawnAt;

        public void AdvanceTo(long timeMs)
        {
            if (timeMs < NowMs) throw new ArgumentOutOfRangeException(nameof(timeMs));
            NowMs = timeMs;
        }

        // geometryValid and blended must be derived by the authoritative simulation, not by the client.
        public StrikeResult Strike(int actor, int victim, bool geometryValid, bool blended)
        {
            if (Finished || !geometryValid || actor == victim ||
                !players.TryGetValue(actor, out var attacker) || !IsAlive(actor) || NowMs < attacker.ReadyAt ||
                (victim != 0 && !IsAlive(victim)))
                return StrikeResult.Rejected;

            var result = victim == 0 ? StrikeResult.Civilian :
                (TargetOf(actor)==0 || victim == TargetOf(actor)) ? StrikeResult.Hit : StrikeResult.WrongTarget;
            int score = checked(attacker.Score + rules.Score(result, blended));
            long ready = checked(NowMs + rules.StrikeCooldownMs);
            long respawn = result == StrikeResult.Hit ? checked(NowMs + rules.RespawnMs) : 0;
            attacker.Score = score;
            attacker.ReadyAt = ready;
            if (result == StrikeResult.Hit)
            {
                players[victim].RespawnAt = respawn;
                if(contracts==null||contracts.AdvanceOnHit)
                {
                    do { attacker.TargetIndex = (attacker.TargetIndex + 1) % ring.Length; }
                    while (ring[attacker.TargetIndex] == actor);
                }
            }
            return result;
        }

        // All tied leaders are returned; the future match authority decides draw/XP semantics.
        public int[] Winners()
        {
            if (!Finished) throw new InvalidOperationException("Match is not finished.");
            var max = players.Values.Max(p => p.Score);
            return players.Where(p => p.Value.Score == max).Select(p => p.Key).OrderBy(id => id).ToArray();
        }
    }
}
