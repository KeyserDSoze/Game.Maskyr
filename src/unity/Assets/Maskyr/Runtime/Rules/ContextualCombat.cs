using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    public enum ContextAction {Assassinate,Stun}
    // Server-owned context. No target role or proposed action is taken from client input.
    public static class ContextualActionPolicy
    {
        public static ContextAction ForMode(string mode,bool hunter)
        {
            if(!PracticeModeCatalog.Supports(mode))throw new ArgumentException("Unknown mode.");
            return mode==PracticeModeCatalog.Manhunt&&!hunter?ContextAction.Stun:ContextAction.Assassinate;
        }
    }
    public interface IContextualCombatWorld
    {
        // Active physical body, including NPCs; not a public role classifier.
        bool CanAct(int entity);
        // Select a visible body by authoritative range, orientation, occlusion and lock intent.
        bool TrySelect(int actor,ContextAction action,out int target);
        // Recheck actual geometry/life/context at resolution; never reselect a different victim.
        bool CanResolve(int actor,int victim,ContextAction action);
        // Apply existing match rules/scoring or stun effect. False means no committed effect.
        bool Resolve(int actor,int victim,ContextAction action);
        // Whether the victim can see this attacker coming.
        bool Notices(int victim,int actor);
    }
    // Tick-owned reference combat timeline, separate from the instantaneous v1 strike.
    public sealed class ContextualCombat
    {
        public const int WindupTicks=9,EscapeStunTicks=150,ParryStaggerTicks=12,RecoveryTicks=30,ProtectionTicks=60;
        // A drop attack strikes this long after the attacker lands.
        public const int PlungeStrikeTicks=4;
        private readonly struct Attack
        {
            public readonly int Actor,Victim,Start,Due;
            public readonly ContextAction Action;
            // An attack dropping from above: the attacker is not yet within reach.
            public readonly bool Aerial;
            // The victim saw it start; only then can it be answered.
            public readonly bool Seen;
            public Attack(int actor,int victim,int tick,ContextAction action,bool seen,int delay=WindupTicks,bool aerial=false)
            {Actor=actor;Victim=victim;Start=tick;Due=checked(tick+delay);Action=action;Seen=seen;Aerial=aerial;}
        }
        private readonly IContextualCombatWorld world;
        private readonly Dictionary<int,Attack> pending=new();
        private readonly Dictionary<int,int> stunnedUntil=new(),readyAt=new(),protectedUntil=new();
        public int Tick {get;private set;}
        public ContextualCombat(IContextualCombatWorld world){this.world=world??throw new ArgumentNullException(nameof(world));}
        public bool IsStunned(int entity)=>StunnedUntil(entity)>Tick;
        public int StunnedUntil(int entity)=>stunnedUntil.TryGetValue(entity,out var until)&&Tick<until?until:0;
        public int ProtectedUntil(int entity)=>protectedUntil.TryGetValue(entity,out var until)&&Tick<until?until:0;
        public bool IsProtected(int entity)=>ProtectedUntil(entity)>0;
        public bool IsWindingUp(int entity)=>pending.ContainsKey(entity);
        public int IncomingUntil(int entity)
        {
            int due=0;
            foreach(var attack in pending.Values)
                // The defender is warned for the same length of time however the attack arrives.
                if(attack.Seen&&attack.Victim==entity&&attack.Due-WindupTicks<=Tick&&(due==0||attack.Due<due))due=attack.Due;
            return due;
        }
        // Only authenticated player intent reaches this method, with server-owned mode/role.
        public bool TryBegin(int actor,string mode,bool hunter)
        {
            if(actor<=0||pending.Count>=8||pending.ContainsKey(actor)||IsStunned(actor)||!world.CanAct(actor)||
               (readyAt.TryGetValue(actor,out var ready)&&Tick<ready))return false;
            var action=ContextualActionPolicy.ForMode(mode,hunter);
            if(!world.TrySelect(actor,action,out int victim)||victim<=0||victim==actor||!world.CanAct(victim)||
               (action==ContextAction.Assassinate&&IsProtected(victim))||!world.CanResolve(actor,victim,action))return false;
            pending.Add(actor,new Attack(actor,victim,Tick,action,world.Notices(victim,actor)));
            readyAt[actor]=checked(Tick+WindupTicks+RecoveryTicks);
            return true;
        }
        // The server has already chosen a target below from public geometry. The movement
        // starts only if the attack may begin, and nothing is recorded if it cannot.
        public bool TryBeginAerial(int actor,int victim,string mode,bool hunter,int flightTicks,Func<bool> startMovement)
        {
            if(actor<=0||victim<=0||victim==actor||flightTicks<1||flightTicks>60||startMovement==null||pending.Count>=8||
               pending.ContainsKey(actor)||IsStunned(actor)||(readyAt.TryGetValue(actor,out var ready)&&Tick<ready)||
               ContextualActionPolicy.ForMode(mode,hunter)!=ContextAction.Assassinate||!world.CanAct(victim)||
               IsProtected(victim))return false;
            bool seen=world.Notices(victim,actor);
            if(!startMovement())return false;
            int delay=flightTicks+PlungeStrikeTicks;
            pending.Add(actor,new Attack(actor,victim,Tick,ContextAction.Assassinate,seen,delay,true));
            readyAt[actor]=checked(Tick+delay+RecoveryTicks);
            return true;
        }
        // Reactive input only, no held-button/prebuffer, no client timestamp or target ID.
        public bool TryParry(int defender)=>TryParry(defender,out _);
        public bool TryParry(int defender,out int attacker)
        {
            attacker=0;
            if(defender<=0||IsStunned(defender)||!world.CanAct(defender))return false;
            var attack=pending.Values.Where(a=>a.Seen&&a.Victim==defender&&a.Due-WindupTicks<Tick&&Tick<a.Due)
                .OrderBy(a=>a.Due).ThenBy(a=>a.Actor).FirstOrDefault();
            if(attack.Actor==0||!attack.Aerial&&!world.CanResolve(attack.Actor,defender,attack.Action))return false;
            pending.Remove(attack.Actor);
            // Cancel own windup, permit a new contextual counter or movement; no auto-kill.
            pending.Remove(defender);readyAt.Remove(defender);
            Stagger(attack.Actor,ParryStaggerTicks);
            attacker=attack.Actor;return true;
        }
        private void Stagger(int entity,int ticks)
        {
            int until=checked(Tick+ticks);
            if(stunnedUntil.TryGetValue(entity,out var existing))until=Math.Max(until,existing);
            stunnedUntil[entity]=until;pending.Remove(entity);
        }
        public void Step()
        {
            Tick=checked(Tick+1);
            foreach(var id in stunnedUntil.Where(p=>p.Value<=Tick).Select(p=>p.Key).ToArray())stunnedUntil.Remove(id);
            foreach(var id in protectedUntil.Where(p=>p.Value<=Tick).Select(p=>p.Key).ToArray())protectedUntil.Remove(id);
            foreach(var id in readyAt.Where(p=>p.Value<=Tick).Select(p=>p.Key).ToArray())readyAt.Remove(id);
            var due=pending.Values.Where(a=>a.Due<=Tick).OrderBy(a=>a.Actor).ToArray();
            if(due.Length==0)return;
            // Rotate simultaneous completion priority; recheck after each committed effect.
            int first=Tick%due.Length;
            for(int i=0;i<due.Length;i++)
            {
                var attack=due[(first+i)%due.Length];
                if(!pending.Remove(attack.Actor)||IsStunned(attack.Actor)||!world.CanAct(attack.Actor)||
                   !world.CanAct(attack.Victim)||(attack.Action==ContextAction.Assassinate&&IsProtected(attack.Victim))||
                   !world.CanResolve(attack.Actor,attack.Victim,attack.Action))continue;
                if(!world.Resolve(attack.Actor,attack.Victim,attack.Action))continue;
                if(attack.Action==ContextAction.Stun)Stagger(attack.Victim,EscapeStunTicks);
                else if(!world.CanAct(attack.Victim))
                {
                    pending.Remove(attack.Victim);
                    protectedUntil[attack.Actor]=checked(Tick+ProtectionTicks);
                }
            }
        }
        // Detach cancels outgoing intent but cannot grant immunity to incoming attacks.
        public void Detach(int actor)=>pending.Remove(actor);
        public void RemoveBody(int entity)
        {
            pending.Remove(entity);stunnedUntil.Remove(entity);readyAt.Remove(entity);protectedUntil.Remove(entity);
            foreach(var attacker in pending.Values.Where(a=>a.Victim==entity).Select(a=>a.Actor).ToArray())pending.Remove(attacker);
        }
        public void ResetRound(){pending.Clear();readyAt.Clear();stunnedUntil.Clear();protectedUntil.Clear();}
    }
}
