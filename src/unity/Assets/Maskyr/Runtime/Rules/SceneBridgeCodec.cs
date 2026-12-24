using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Maskyr.Rules
{
    public readonly struct SceneInput
    {
        public readonly int Slot;
        public readonly ArenaInput Input;
        public SceneInput(int slot,ArenaInput input){Slot=slot;Input=input;}
    }

    public sealed class SceneBridgeFrame
    {
        public readonly int Tick;
        public readonly long RemainingMs;
        public readonly ArenaEntity[] Entities;
        public readonly ArenaPrivate[] Private;
        public readonly ArenaSmoke[] Smoke;
        public readonly int[] Winners;
        public SceneBridgeFrame(int tick,long remainingMs,ArenaEntity[] entities,ArenaPrivate[] own,ArenaSmoke[] smoke,int[] winners)
        {Tick=tick;RemainingMs=remainingMs;Entities=entities;Private=own;Smoke=smoke;Winners=winners;}
        public static SceneBridgeFrame Capture(AuthoritativeArena arena)=>new SceneBridgeFrame(arena.Tick,arena.RemainingMs,
            arena.PublicSnapshot(),new[]{arena.PrivateFor(1),arena.PrivateFor(2),arena.PrivateFor(3),arena.PrivateFor(4)},
            arena.PublicSmoke(),arena.Finished?arena.Winners():Array.Empty<int>());
    }

    // Stateful validation at the trusted gateway: a structurally valid packet
    // must also extend the previous accepted observation.
    public static class SceneFrameContinuity
    {
        public static void Validate(SceneBridgeFrame previous,SceneBridgeFrame next,int[] highestSent,long durationMs)
        {
            if(durationMs<=0||durationMs>1800000||previous.Tick<0||previous.RemainingMs<=0||
                next.Tick!=(long)previous.Tick+1||next.Tick<1||highestSent.Length!=4||
                previous.Private.Length!=4||next.Private.Length!=4)
                throw new InvalidDataException("Worker frame sequence mismatch.");
            long previousRemaining=Math.Max(0,durationMs-(long)previous.Tick*1000/AuthoritativeArena.TickRate);
            long remaining=Math.Max(0,durationMs-(long)next.Tick*1000/AuthoritativeArena.TickRate);
            if(previous.RemainingMs!=previousRemaining||next.RemainingMs!=remaining)
                throw new InvalidDataException("Worker frame clock mismatch.");
            for(int i=0;i<4;i++)
            {
                var old=previous.Private[i];var current=next.Private[i];
                if(old.EntityId!=current.EntityId||old.EquippedMask!=current.EquippedMask||
                    current.AcknowledgedSequence<old.AcknowledgedSequence||current.AcknowledgedSequence>highestSent[i])
                    throw new InvalidDataException("Worker private slot continuity mismatch.");
                if(remaining==0&&(current.Skills.Poisoned||current.Skills.Silenced||current.Skills.RevealedEntityId!=0))
                    throw new InvalidDataException("Worker terminal effects not frozen.");
            }
            if(remaining==0)
                foreach(var entity in next.Entities)
                    if(entity.Speed!=0)throw new InvalidDataException("Worker terminal motion not frozen.");
        }
    }

    // Private loopback worker wire. Distinct from the public WebSocket protocol.
    // Little-endian, length-prefixed binary; bounded before allocation.
    public static class SceneBridgeCodec
    {
        public const int Version=5,MaxPacket=262144,MaxCrowd=300;
        private static byte[] Encode(Action<BinaryWriter> write)
        {
            using var memory=new MemoryStream();
            using(var writer=new BinaryWriter(memory,System.Text.Encoding.UTF8,true))write(writer);
            if(memory.Length>MaxPacket)throw new InvalidDataException("Worker packet too large.");
            return memory.ToArray();
        }
        private static T Decode<T>(byte[] data,Func<BinaryReader,T> read)
        {
            if(data.Length>MaxPacket)throw new InvalidDataException("Worker packet too large.");
            using var memory=new MemoryStream(data,false);
            using var reader=new BinaryReader(memory);
            try
            {
                var value=read(reader);
                if(memory.Position!=memory.Length)throw new InvalidDataException("Trailing worker data.");
                return value;
            }
            catch(EndOfStreamException e){throw new InvalidDataException("Truncated worker payload.",e);}
        }
        private static int Count(BinaryReader r,int max)
        {
            int n=r.ReadInt32();
            if(n<0||n>max)throw new InvalidDataException("Invalid worker count.");
            return n;
        }
        private static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        private static void InputValid(SceneInput value)
        {
            var i=value.Input;
            if(value.Slot<1||value.Slot>4||i.Sequence<=0||!(i.X>=-1&&i.X<=1)||
                !(i.Z>=-1&&i.Z<=1)||!ArenaSkillCatalog.IsValid(i.Ability))
                throw new InvalidDataException("Invalid worker input.");
        }

        public static byte[] EncodeInputs(SceneInput[] values)=>Encode(w=>
        {
            if(values.Length>4)throw new InvalidDataException("Too many inputs.");
            w.Write(values.Length);
            int seen=0;
            foreach(var value in values)
            {
                InputValid(value);
                if((seen&(1<<value.Slot))!=0)throw new InvalidDataException("Duplicate slot.");
                seen|=1<<value.Slot;
                var i=value.Input;
                w.Write(value.Slot);w.Write(i.Sequence);w.Write(i.X);w.Write(i.Z);w.Write(i.Strike);w.Write(i.Ability);
            }
        });
        public static SceneInput[] DecodeInputs(byte[] data)=>Decode(data,r=>
        {
            var values=new SceneInput[Count(r,4)];
            int seen=0;
            for(int i=0;i<values.Length;i++)
            {
                int slot=r.ReadInt32();
                var input=new SceneInput(slot,new ArenaInput(r.ReadInt32(),r.ReadSingle(),r.ReadSingle(),r.ReadBoolean(),r.ReadInt32()));
                InputValid(input);
                if((seen&(1<<slot))!=0)throw new InvalidDataException("Duplicate slot.");
                seen|=1<<slot;values[i]=input;
            }
            return values;
        });

#nullable enable
        public static byte[] EncodeStart(int seed,int crowd,int seconds,string mode=PracticeModeCatalog.Deathmatch,ArenaLoadout[]? loadouts=null)=>Encode(w=>
        {
            if(crowd<0||crowd>MaxCrowd||seconds<1||seconds>1800||!PracticeModeCatalog.Supports(mode))throw new InvalidDataException("Invalid worker start.");
            ArenaLoadout[] pins;
            try{pins=ArenaLoadout.Validate(loadouts??Array.Empty<ArenaLoadout>(),mode);}
            catch(ArgumentException e){throw new InvalidDataException("Invalid worker loadouts.",e);}
            w.Write(Version);w.Write(seed);w.Write(crowd);w.Write(seconds);
            w.Write(mode==PracticeModeCatalog.Wanted?1:mode==PracticeModeCatalog.Assassinate?2:mode==PracticeModeCatalog.Manhunt?3:mode==PracticeModeCatalog.Contract?4:0);
            w.Write(pins.Length);
            foreach(var pin in pins){w.Write(pin.Slot);w.Write(pin.Appearance);w.Write(pin.EquippedMask);}
        });
#nullable restore
        public static (int Seed,int Crowd,int Seconds,string Mode,ArenaLoadout[] Loadouts) DecodeStart(byte[] data)=>Decode(data,r=>
        {
            if(r.ReadInt32()!=Version)throw new InvalidDataException("Worker version mismatch.");
            int seed=r.ReadInt32(),crowd=r.ReadInt32(),seconds=r.ReadInt32();
            if(crowd<0||crowd>MaxCrowd||seconds<1||seconds>1800)throw new InvalidDataException("Invalid worker start.");
            int code=r.ReadInt32();
            string mode=code==0?PracticeModeCatalog.Deathmatch:code==1?PracticeModeCatalog.Wanted:code==2?PracticeModeCatalog.Assassinate:code==3?PracticeModeCatalog.Manhunt:code==4?PracticeModeCatalog.Contract:throw new InvalidDataException("Unknown practice mode.");
            var pins=new ArenaLoadout[Count(r,4)];
            for(int i=0;i<pins.Length;i++)pins[i]=new ArenaLoadout(r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
            try{return (seed,crowd,seconds,mode,ArenaLoadout.Validate(pins,mode));}
            catch(ArgumentException e){throw new InvalidDataException("Invalid worker loadouts.",e);}
        });

        public static byte[] EncodeSnapshot(SceneBridgeFrame f)=>Encode(w=>
        {
            w.Write(f.Tick);w.Write(f.RemainingMs);w.Write(f.Entities.Length);
            foreach(var e in f.Entities)
            {
                w.Write(e.EntityId);w.Write(e.Appearance);w.Write(e.X);w.Write(e.Z);
                w.Write(e.FacingX);w.Write(e.FacingZ);w.Write(e.Speed);w.Write(e.Visible);
            }
            w.Write(f.Private.Length);
            foreach(var p in f.Private)
            {
                w.Write(p.EntityId);w.Write(p.TargetAppearance);w.Write(p.Score);w.Write(p.AcknowledgedSequence);
                w.Write(p.X);w.Write(p.Z);w.Write(p.Alive);w.Write(p.DisguiseCooldownMs);w.Write(p.SmokeCooldownMs);
                var s=p.Skills;
                w.Write(s.DecoyCooldownMs);w.Write(s.MorphCooldownMs);w.Write(s.RevealCooldownMs);
                w.Write(s.PoisonCooldownMs);w.Write(s.SilenceCooldownMs);w.Write(s.BlinkCooldownMs);
                w.Write(s.RevealedEntityId);w.Write(s.Silenced);w.Write(s.Poisoned);w.Write(p.ContractRemainingMs);w.Write(p.Team);w.Write(p.Round);w.Write(p.Hunter);w.Write(p.TeamScore);w.Write(p.RoundRemainingMs);w.Write(p.EquippedMask);
            }
            w.Write(f.Smoke.Length);
            foreach(var s in f.Smoke){w.Write(s.EffectId);w.Write(s.X);w.Write(s.Z);w.Write(s.Radius);w.Write(s.EndsAtMs);}
            w.Write(f.Winners.Length);foreach(int i in f.Winners)w.Write(i);
        });
        public static SceneBridgeFrame DecodeSnapshot(byte[] data)=>Decode(data,r=>
        {
            int tick=r.ReadInt32();long remaining=r.ReadInt64();
            if(tick<0||tick>1800*AuthoritativeArena.TickRate||remaining<0||remaining>1800000)
                throw new InvalidDataException("Invalid tick.");
            var entities=new ArenaEntity[Count(r,MaxCrowd+8)];
            var ids=new System.Collections.Generic.Dictionary<int,ArenaEntity>();
            foreach(int i in System.Linq.Enumerable.Range(0,entities.Length))
            {
                var e=new ArenaEntity(r.ReadInt32(),r.ReadInt32(),r.ReadSingle(),r.ReadSingle(),
                    r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadBoolean());
                if(e.EntityId<=0||ids.ContainsKey(e.EntityId)||e.Appearance<0||e.Appearance>=AvatarCatalog.Count||
                    !Finite(e.X)||!Finite(e.Z)||Math.Abs(e.X)>12.01f||Math.Abs(e.Z)>10.01f||
                    !Finite(e.FacingX)||!Finite(e.FacingZ)||!(e.Speed>=0&&e.Speed<=10))
                    throw new InvalidDataException("Invalid scene entity.");
                entities[i]=e;ids.Add(e.EntityId,e);
            }
            var own=new ArenaPrivate[Count(r,4)];
            if(own.Length!=4)throw new InvalidDataException("Invalid private roster.");
            var ownIds=new System.Collections.Generic.HashSet<int>();
            for(int i=0;i<own.Length;i++)
            {
                var p=new ArenaPrivate(r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadSingle(),r.ReadSingle(),
                    r.ReadBoolean(),r.ReadInt64(),r.ReadInt64(),new ArenaSkillView(r.ReadInt64(),r.ReadInt64(),r.ReadInt64(),
                        r.ReadInt64(),r.ReadInt64(),r.ReadInt64(),r.ReadInt32(),r.ReadBoolean(),r.ReadBoolean()),r.ReadInt64(),r.ReadInt32(),r.ReadInt32(),r.ReadBoolean(),r.ReadInt32(),r.ReadInt64(),r.ReadInt32());
                if(!ids.TryGetValue(p.EntityId,out var body)||!ownIds.Add(p.EntityId)||
                    p.X!=body.X||p.Z!=body.Z||p.Alive!=body.Visible||
                    p.TargetAppearance< -1||p.ContractRemainingMs<0||p.ContractRemainingMs>30000||
                    p.TargetAppearance>=AvatarCatalog.Count||p.AcknowledgedSequence<0||!Finite(p.X)||!Finite(p.Z)||
                    p.DisguiseCooldownMs<0||p.SmokeCooldownMs<0||p.Skills.DecoyCooldownMs<0||p.Skills.MorphCooldownMs<0||
                    p.Skills.RevealCooldownMs<0||p.Skills.PoisonCooldownMs<0||p.Skills.SilenceCooldownMs<0||p.Skills.BlinkCooldownMs<0||
                    (p.Skills.RevealedEntityId!=0&&(!p.Alive||p.Skills.RevealedEntityId==p.EntityId||
                    !ids.TryGetValue(p.Skills.RevealedEntityId,out var revealed)||!revealed.Visible)))
                    throw new InvalidDataException("Invalid private state.");
                if(!ArenaLoadout.ValidPrivateMask(p.EquippedMask)||p.Team<0||p.Team>2||p.Round<0||p.Round>2||p.RoundRemainingMs<0||p.RoundRemainingMs>900000||
                    (p.Team==0&&(p.Round!=0||p.Hunter||p.TeamScore!=0||p.RoundRemainingMs!=0))||
                    (p.Team!=0&&(p.Round==0||p.Hunter!=(p.Team==p.Round)||p.TargetAppearance!=-1)))
                    throw new InvalidDataException("Invalid team state.");
                own[i]=p;
            }
            var smoke=new ArenaSmoke[Count(r,4)];
            var effects=new System.Collections.Generic.HashSet<int>();
            long elapsed=(long)tick*1000/AuthoritativeArena.TickRate;
            for(int i=0;i<smoke.Length;i++)
            {
                var s=new ArenaSmoke(r.ReadInt32(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadInt64());
                if(s.EffectId<=0||!effects.Add(s.EffectId)||!Finite(s.X)||!Finite(s.Z)||
                    Math.Abs(s.X)>12.01f||Math.Abs(s.Z)>10.01f||s.Radius!=3||s.EndsAtMs<=elapsed||s.EndsAtMs>elapsed+3000)
                    throw new InvalidDataException("Invalid scene smoke.");
                smoke[i]=s;
            }
            var winners=new int[Count(r,4)];int mask=0;
            for(int i=0;i<winners.Length;i++)
            {
                int slot=r.ReadInt32();
                if(slot<1||slot>4||(mask&(1<<slot))!=0)throw new InvalidDataException("Invalid winner.");
                mask|=1<<slot;winners[i]=slot;
            }
            if((remaining==0)!=(winners.Length>0))throw new InvalidDataException("Invalid terminal frame.");
            return new SceneBridgeFrame(tick,remaining,entities,own,smoke,winners);
        });

        public static async Task WritePacketAsync(Stream stream,byte[] payload,CancellationToken ct)
        {
            if(payload.Length<1||payload.Length>MaxPacket)throw new InvalidDataException("Invalid packet size.");
            int n=payload.Length;
            byte[] header={(byte)n,(byte)(n>>8),(byte)(n>>16),(byte)(n>>24)};
            await stream.WriteAsync(header,0,4,ct).ConfigureAwait(false);
            await stream.WriteAsync(payload,0,n,ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
        }
        public static async Task<byte[]> ReadPacketAsync(Stream stream,CancellationToken ct)
        {
            var header=new byte[4];
            await Fill(stream,header,ct).ConfigureAwait(false);
            int n=header[0]|header[1]<<8|header[2]<<16|header[3]<<24;
            if(n<1||n>MaxPacket)throw new InvalidDataException("Invalid packet size.");
            var data=new byte[n];
            await Fill(stream,data,ct).ConfigureAwait(false);
            return data;
        }
        private static async Task Fill(Stream stream,byte[] data,CancellationToken ct)
        {
            int used=0;
            while(used<data.Length)
            {
                int n=await stream.ReadAsync(data,used,data.Length-used,ct).ConfigureAwait(false);
                if(n==0)throw new EndOfStreamException();
                used+=n;
            }
        }
    }
}
