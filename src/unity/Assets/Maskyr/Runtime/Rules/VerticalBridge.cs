using System;
using System.IO;
using System.Collections.Generic;
namespace Maskyr.Rules
{
    public readonly struct VerticalCommand
    {
        public readonly int Slot;
        public readonly bool Detach;
        public readonly VerticalIntent Intent;
        public VerticalCommand(int slot,VerticalIntent intent){Slot=slot;Intent=intent;Detach=false;}
        public VerticalCommand(int slot){Slot=slot;Intent=default;Detach=true;}
    }
    // Private protocol distinct from planar scene packets. One command per slot per tick.
    public static class VerticalBridge
    {
        public const int Magic=0x32564D,Version=1;
        public static byte[] Encode(VerticalCommand[] commands)
        {
            using var stream=new MemoryStream();using var w=new BinaryWriter(stream);
            if(commands.Length>4)throw new InvalidDataException("Too many commands.");
            w.Write(Magic);w.Write(Version);w.Write(commands.Length);
            int seen=0;
            foreach(var c in commands)
            {
                if(c.Slot<1||c.Slot>4||(seen&(1<<c.Slot))!=0||(!c.Detach&&!c.Intent.Valid))throw new InvalidDataException("Invalid command.");
                seen|=1<<c.Slot;w.Write(c.Slot);w.Write((byte)(c.Detach?1:0));
                if(c.Detach)continue;
                var i=c.Intent;w.Write(i.Sequence);w.Write(i.X);w.Write(i.Z);w.Write((byte)(i.Run?1:0));w.Write((int)i.Action);w.Write(i.Target);w.Write(i.Link);
            }
            return stream.ToArray();
        }
        public static VerticalCommand[] Decode(byte[] packet)
        {
            if(packet.Length>132)throw new InvalidDataException("Oversized vertical command.");
            try
            {
                using var stream=new MemoryStream(packet,false);using var r=new BinaryReader(stream);
                if(r.ReadInt32()!=Magic||r.ReadInt32()!=Version)throw new InvalidDataException("Wrong vertical protocol.");
                int count=r.ReadInt32(),seen=0;
                if(count<0||count>4)throw new InvalidDataException("Invalid count.");
                var result=new VerticalCommand[count];
                for(int n=0;n<count;n++)
                {
                    int slot=r.ReadInt32();byte kind=r.ReadByte();
                    if(slot<1||slot>4||(seen&(1<<slot))!=0||kind>1)throw new InvalidDataException("Invalid slot.");
                    seen|=1<<slot;
                    if(kind==1){result[n]=new VerticalCommand(slot);continue;}
                    int seq=r.ReadInt32();float x=r.ReadSingle(),z=r.ReadSingle();byte run=r.ReadByte();
                    var intent=new VerticalIntent(seq,x,z,run==1,(VerticalAction)r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
                    if(run>1||!intent.Valid)throw new InvalidDataException("Invalid intent.");
                    result[n]=new VerticalCommand(slot,intent);
                }
                if(stream.Position!=stream.Length)throw new InvalidDataException("Trailing command bytes.");
                return result;
            }
            catch(EndOfStreamException e){throw new InvalidDataException("Truncated command.",e);}
        }
    }
    // Single owner, one outstanding exchange. Detached slots cannot rejoin this study.
    public sealed class VerticalMailbox
    {
        private readonly VerticalIntent?[] pending=new VerticalIntent?[4];
        private readonly int[] ack=new int[4],sent=new int[4];
        private readonly bool[] detached=new bool[4],notice=new bool[4];
        public bool Offer(int slot,VerticalIntent intent)
        {
            if(slot<1||slot>4||!intent.Valid)return false;
            int n=slot-1;
            if(detached[n]||intent.Sequence<=Math.Max(sent[n],pending[n]?.Sequence??0)||(long)intent.Sequence-ack[n]>1024)return false;
            if(pending[n] is VerticalIntent old&&old.Action!=VerticalAction.None&&intent.Action!=VerticalAction.Parry)
                intent=new VerticalIntent(intent.Sequence,intent.X,intent.Z,intent.Run,old.Action,old.Target,old.Link);
            pending[n]=intent;return true;
        }
        public void Detach(int slot)
        {
            if(slot<1||slot>4)throw new ArgumentOutOfRangeException(nameof(slot));
            int n=slot-1;if(detached[n])return;
            detached[n]=notice[n]=true;pending[n]=null;
        }
        public VerticalCommand[] Take()
        {
            var batch=new List<VerticalCommand>();
            for(int n=0;n<4;n++)
            {
                if(notice[n]){batch.Add(new VerticalCommand(n+1));notice[n]=false;}
                else if(pending[n] is VerticalIntent i){batch.Add(new VerticalCommand(n+1,i));sent[n]=i.Sequence;pending[n]=null;}
            }
            return batch.ToArray();
        }
        public void Observe(int[] values)
        {
            if(values.Length!=4)throw new InvalidDataException("Invalid ack roster.");
            for(int n=0;n<4;n++)if(values[n]<ack[n]||values[n]>sent[n])throw new InvalidDataException("Invalid ack.");
            Array.Copy(values,ack,4);
        }
    }
}
