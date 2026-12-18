using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    public enum ActivationResult { Applied, NotEquipped, Cooldown, Rejected }

    public sealed class AbilityDefinition
    {
        public string Id { get; }
        public long CooldownMs { get; }
        public long DurationMs { get; }
        public AbilityDefinition(string id, long cooldownMs, long durationMs)
        {
            if (string.IsNullOrWhiteSpace(id) || cooldownMs <= 0 || durationMs <= 0 || durationMs > cooldownMs)
                throw new ArgumentException("Invalid ability definition.");
            Id = id;
            CooldownMs = cooldownMs;
            DurationMs = durationMs;
        }
    }

    // A pure eligibility hook; actual spatial/visual effects are future adapters.
    public interface IAbilityEffect { bool CanActivate(int actor); }
    public sealed class TimedEffect : IAbilityEffect { public bool CanActivate(int actor) => actor > 0; }

    public sealed class AbilityRuntime
    {
        private readonly Dictionary<string, (AbilityDefinition Definition, IAbilityEffect Effect)> catalog = new(StringComparer.Ordinal);
        private readonly Dictionary<int, HashSet<string>> loadouts = new();
        private readonly Dictionary<(int Actor, string Ability), (long Ready, long Start, long End)> windows = new();
        private long lastActivationTime;

        public void Register(AbilityDefinition definition, IAbilityEffect effect)
        {
            if (definition == null || effect == null || catalog.ContainsKey(definition.Id))
                throw new ArgumentException("Invalid or duplicate ability.");
            catalog.Add(definition.Id, (definition, effect));
        }

        public void Equip(int actor, IEnumerable<string> selected, IEnumerable<string> unlocked, int slots)
        {
            if (actor <= 0 || slots <= 0) throw new ArgumentException("Invalid actor or slot count.");
            var chosen = selected.ToArray();
            var allowed = new HashSet<string>(unlocked, StringComparer.Ordinal);
            if (chosen.Length > slots || chosen.Distinct(StringComparer.Ordinal).Count() != chosen.Length ||
                chosen.Any(id => string.IsNullOrEmpty(id) || !catalog.ContainsKey(id) || !allowed.Contains(id)))
                throw new ArgumentException("Unknown, locked, duplicate or excess ability.");
            loadouts[actor] = new HashSet<string>(chosen, StringComparer.Ordinal);
        }

        public ActivationResult Activate(int actor, string id, long timeMs)
        {
            if (timeMs < lastActivationTime) throw new ArgumentOutOfRangeException(nameof(timeMs));
            lastActivationTime = timeMs;
            if (string.IsNullOrEmpty(id) || !loadouts.TryGetValue(actor, out var equipped) || !equipped.Contains(id))
                return ActivationResult.NotEquipped;
            if (RemainingCooldown(actor, id, timeMs) > 0) return ActivationResult.Cooldown;
            var entry = catalog[id];
            if (!entry.Effect.CanActivate(actor)) return ActivationResult.Rejected;
            var ready = checked(timeMs + entry.Definition.CooldownMs);
            var end = checked(timeMs + entry.Definition.DurationMs);
            windows[(actor, id)] = (ready, timeMs, end);
            return ActivationResult.Applied;
        }

        public long RemainingCooldown(int actor, string id, long timeMs)
        {
            if (timeMs < 0) throw new ArgumentOutOfRangeException(nameof(timeMs));
            return windows.TryGetValue((actor, id), out var window) ? Math.Max(0, window.Ready - timeMs) : 0;
        }

        public bool IsActive(int actor, string id, long timeMs)
        {
            if (timeMs < 0) throw new ArgumentOutOfRangeException(nameof(timeMs));
            return windows.TryGetValue((actor, id), out var window) &&
                timeMs >= window.Start && timeMs < window.End;
        }

        // Discard active effects at a lifecycle boundary, never refund the
        // original ready time. This is live state, not an historical ledger.
        public void CancelActive(int actor,long timeMs)
        {
            if(actor<=0)throw new ArgumentOutOfRangeException(nameof(actor));
            if(timeMs<lastActivationTime)throw new ArgumentOutOfRangeException(nameof(timeMs));
            lastActivationTime=timeMs;
            foreach(var id in catalog.Keys)
                if(windows.TryGetValue((actor,id),out var window)&&window.End>timeMs)
                    windows[(actor,id)]=(window.Ready,window.Start,window.Start);
        }

        public void CancelActive(int actor,string id,long timeMs)
        {
            if(actor<=0)throw new ArgumentOutOfRangeException(nameof(actor));
            if(!catalog.ContainsKey(id))throw new ArgumentException("Unknown ability.",nameof(id));
            if(timeMs<lastActivationTime)throw new ArgumentOutOfRangeException(nameof(timeMs));
            lastActivationTime=timeMs;
            if(windows.TryGetValue((actor,id),out var window)&&window.End>timeMs)
                windows[(actor,id)]=(window.Ready,window.Start,window.Start);
        }

        public static AbilityRuntime CreateAlpha()
        {
            var runtime = new AbilityRuntime();
            runtime.Register(new AbilityDefinition("smoke", 10000, 3000), new TimedEffect());
            runtime.Register(new AbilityDefinition("disguise", 15000, 5000), new TimedEffect());
            return runtime;
        }
    }
}
