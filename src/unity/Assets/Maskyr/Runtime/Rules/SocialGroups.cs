using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Public physical availability only. Membership never depends on a role or appearance.
    public readonly struct SocialPresence
    {
        public readonly int Id,Surface;
        public readonly SpatialPoint Position;
        public readonly bool Available;
        public SocialPresence(int id,SpatialPoint position,int surface,bool available)
        {Id=id;Position=position;Surface=surface;Available=available;}
    }

    public enum SocialPhase {Gathering,Walking,Talking,Browsing}

    #nullable enable
    public sealed class SocialGroups
    {
        public const float InteractionRange=2.4f;
        public const int StallTicks=90,MaximumSize=5;
        private sealed class Group
        {
            public int Id,Surface,Cycle,Until;
            public readonly List<int> Members=new();
            public SpatialPoint Anchor;
            public SpatialPoint[] Slots=Array.Empty<SpatialPoint>(),EndSlots=Array.Empty<SpatialPoint>();
            public int[] WalkOrder=Array.Empty<int>();
            public SocialPhase Phase,AfterGather;
            public SocialJourney? Journey;
            public float Distance,Step;
            public SpatialPoint Focus,Exit;
            public bool NeedsExit,Advancing;
        }
        private readonly List<Group> groups=new();
        private readonly Dictionary<int,int> readyAt=new(),blockedSince=new(),separatedSince=new();
        private readonly Dictionary<int,(int group,int displaced)> borrowed=new();
        private readonly int seed;
        private readonly VerticalDistrict? district;
        private int next=1;
        public SocialGroups(int seed=0,VerticalDistrict? district=null){this.seed=seed;this.district=district;}
        private static bool Usable(int id,SocialPresence p)=>id>0&&p.Id==id&&p.Available&&p.Surface>0&&p.Position.Finite;
        private Group? Find(int id)=>groups.FirstOrDefault(g=>g.Members.Contains(id));
        public bool Contains(int id)=>id>0&&Find(id)!=null;
        // A displaced resident stays available for their original seat while
        // the visitor remains in that group. Reservations are bounded by membership.
        private bool Reserved(int id)=>borrowed.Values.Any(seat=>seat.displaced==id);
        public bool TryDescribe(int id,out int group,out int size,out SocialPhase phase)
        {
            var g=Find(id);
            if(g==null){group=size=0;phase=default;return false;}
            group=g.Id;size=g.Members.Count;phase=g.Phase;return true;
        }
        private uint Hash(int id,int cycle)
        {
            uint h=unchecked((uint)seed*2246822519u+(uint)id*2654435761u+(uint)cycle*3266489917u);
            h^=h>>16;h=unchecked(h*2246822519u);return h^(h>>13);
        }
        private bool Clear(SpatialPoint p,int surface)
        {
            if(!p.Finite)return false;
            if(district==null)return true;
            if(!district.Map.Contains(surface,p))return false;
            foreach(var box in district.Boxes)
                if(SpatialBlockoutWorld.Segment(p,p,box,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height))return false;
            return true;
        }
        private SpatialPoint[] Slots(SpatialPoint center,int count,int surface,int id)
        {
            // Search rotations and radii at phase changes. Slots remain fixed during a conversation.
            for(int ring=0;ring<4;ring++)
            for(int turn=0;turn<12;turn++)
            {
                float radius=1.05f+ring*.35f;
                double angle=(Hash(id,0)%360+turn*30)*Math.PI/180;
                var result=new SpatialPoint[count];bool valid=true;
                for(int i=0;i<count;i++)
                {
                    // Preserve personal space without arranging everyone on a perfect circle.
                    uint variation=Hash(id,i+1);
                    double a=angle+2*Math.PI*i/count+((variation%101)/100.0-.5)*.30;
                    float r=radius*(.94f+((variation>>8)%101)*.0012f);
                    result[i]=new SpatialPoint(center.X+r*(float)Math.Cos(a),center.Z+r*(float)Math.Sin(a),center.Height);
                    if(!Clear(result[i],surface)){valid=false;break;}
                }
                if(valid)return result;
            }
            return Array.Empty<SpatialPoint>();
        }
        // Match slots to nearby people at phase changes to avoid crossing the circle.
        private static int[] MatchSlots(SpatialPoint[] slots,SpatialPoint[] reference)
        {
            var order=Enumerable.Range(0,slots.Length).ToArray();
            if(slots.Length!=reference.Length||slots.Length>MaximumSize)return order;
            var candidate=new int[slots.Length];var used=new bool[slots.Length];float least=float.MaxValue;
            void Search(int index,float cost)
            {
                if(cost>=least)return;
                if(index==slots.Length){least=cost;Array.Copy(candidate,order,slots.Length);return;}
                for(int i=0;i<slots.Length;i++)
                {
                    if(used[i])continue;
                    float d=reference[index].Distance(slots[i]);
                    used[i]=true;candidate[index]=i;Search(index+1,cost+d*d);used[i]=false;
                }
            }
            Search(0,0);return order;
        }
        private static SpatialPoint[] Align(SpatialPoint[] slots,SpatialPoint[] reference)=>
            MatchSlots(slots,reference).Select(i=>slots[i]).ToArray();
        private static SpatialPoint[] Positions(IEnumerable<int> members,IReadOnlyDictionary<int,SocialPresence> bodies,SpatialPoint fallback)=>
            members.Select(id=>bodies.TryGetValue(id,out var p)?p.Position:fallback).ToArray();
        private void Gather(Group g,SpatialPoint center,int tick,SpatialPoint[]? reference=null,SocialPhase after=SocialPhase.Talking)
        {
            var slots=Slots(center,g.Members.Count,g.Surface,g.Id);
            if(slots.Length==0)
            {
                // A reduced group can reuse its previous safe positions.
                slots=g.Slots.Take(g.Members.Count).ToArray();
                if(slots.Length!=g.Members.Count)return;
                center=new SpatialPoint(slots.Average(p=>p.X),slots.Average(p=>p.Z),center.Height);
            }
            if(reference!=null)slots=Align(slots,reference);
            g.Anchor=center;g.Slots=slots;g.Journey=null;g.Distance=0;g.Advancing=false;
            g.Phase=SocialPhase.Gathering;g.AfterGather=after;g.Until=tick+60;
        }
        public bool Create(int[] members,SpatialPoint center,int surface,bool walking,int tick=0,
            IReadOnlyDictionary<int,SocialPresence>? bodies=null)
        {
            if(groups.Count>=128||members==null||members.Length<2||members.Length>MaximumSize||!center.Finite||surface<=0||
               members.Any(id=>id<=0||Contains(id)||Reserved(id))||members.Distinct().Count()!=members.Length)return false;
            var slots=Slots(center,members.Length,surface,next);
            if(slots.Length==0)return false;
            if(bodies!=null)slots=Align(slots,Positions(members,bodies,center));
            var g=new Group{Id=next++,Surface=surface,Anchor=center,Slots=slots};
            g.Members.AddRange(members);
            g.Phase=walking?SocialPhase.Gathering:SocialPhase.Talking;
            g.AfterGather=SocialPhase.Talking;
            g.Until=tick+(walking?60:120+(int)(Hash(g.Id,0)%121));
            groups.Add(g);return true;
        }
        private SpatialPoint Center(IEnumerable<int> members,IReadOnlyDictionary<int,SocialPresence> bodies,SpatialPoint fallback)
        {
            var points=members.Where(bodies.ContainsKey).Select(id=>bodies[id].Position).ToArray();
            return points.Length==0?fallback:new SpatialPoint(points.Average(p=>p.X),points.Average(p=>p.Z),fallback.Height);
        }
        private Group? Split(Group g,IReadOnlyDictionary<int,SocialPresence> bodies,int tick)
        {
            if(g.Members.Count<4||groups.Count>=128)return null;
            int cut=g.Members.Count/2;
            var second=g.Members.Skip(cut).ToArray();
            var center=Center(second,bodies,g.Anchor);
            var slots=Slots(center,second.Length,g.Surface,next);
            if(slots.Length==0)return null;
            var child=new Group{Id=next++,Surface=g.Surface,Anchor=center,Slots=slots};
            child.Members.AddRange(second);child.Cycle=g.Cycle;
            g.Members.RemoveRange(cut,second.Length);
            Gather(g,Center(g.Members,bodies,g.Anchor),tick,Positions(g.Members,bodies,g.Anchor));
            Gather(child,center,tick,Positions(child.Members,bodies,center));
            groups.Add(child);
            foreach(int id in second)
                if(borrowed.TryGetValue(id,out var seat)&&seat.group==g.Id)
                    borrowed[id]=(child.Id,seat.displaced);
            return child;
        }
        private void RemoveMember(Group g,int id,int tick)
        {
            var reference=Enumerable.Range(0,g.Members.Count).Where(i=>g.Members[i]!=id).Select(i=>Goal(g,i)).ToArray();
            g.Members.Remove(id);borrowed.Remove(id);blockedSince.Remove(id);separatedSince.Remove(id);
            if(g.Members.Count<2)
            {
                groups.Remove(g);
                foreach(int visitor in borrowed.Where(p=>p.Value.group==g.Id).Select(p=>p.Key).ToArray())
                    borrowed.Remove(visitor);
                return;
            }
            Gather(g,g.Anchor,tick,reference);
        }
        public bool Toggle(int actor,int target,IReadOnlyDictionary<int,SocialPresence> bodies,Func<int,int,bool> clear,int tick)
        {
            if(!bodies.TryGetValue(actor,out var a)||!Usable(actor,a))return false;
            if(Contains(actor)){Disengage(actor,tick,bodies);return true;}
            if(Reserved(actor)||(readyAt.TryGetValue(actor,out int ready)&&tick<ready))return false;
            if(actor==target||target<=0||!bodies.TryGetValue(target,out var b)||!Usable(target,b)||
               a.Surface!=b.Surface||a.Position.Distance(b.Position)>InteractionRange||!clear(actor,target)||Reserved(target)||
               (readyAt.TryGetValue(target,out int targetReady)&&tick<targetReady))return false;
            var g=Find(target);
            if(g==null)return Create(new[]{actor,target},a.Position.Toward(b.Position,.5f),a.Surface,false,tick,bodies);
            if(g.Members.Count==MaximumSize)
            {
                if(Split(g,bodies,tick)==null)return false;
                g=Find(target);
                if(g==null)return false;
            }
            var center=Center(g.Members.Append(actor),bodies,g.Anchor);
            var slots=Slots(center,g.Members.Count+1,g.Surface,g.Id);
            if(slots.Length==0)return false;
            g.Members.Add(actor);g.Anchor=center;g.Slots=slots;
            Gather(g,center,tick,Positions(g.Members,bodies,center));return true;
        }
        // A visitor can take an occupied seat. The displaced resident resumes
        // their own route and can reclaim the seat if still nearby on return.
        public bool TrySubstitute(int actor,int target,IReadOnlyDictionary<int,SocialPresence> bodies,Func<int,int,bool> clear,int tick)
        {
            if(actor==target||Contains(actor)||Reserved(actor)||borrowed.ContainsKey(target)||
               (readyAt.TryGetValue(actor,out int ready)&&tick<ready)||
               !bodies.TryGetValue(actor,out var a)||!Usable(actor,a)||
               !bodies.TryGetValue(target,out var b)||!Usable(target,b)||
               a.Surface!=b.Surface||a.Position.Distance(b.Position)>InteractionRange||!clear(actor,target))return false;
            var g=Find(target);
            if(g==null)return false;
            int index=g.Members.IndexOf(target);
            g.Members[index]=actor;
            borrowed[actor]=(g.Id,target);
            blockedSince.Remove(target);separatedSince.Remove(target);
            Gather(g,g.Anchor,tick,Positions(g.Members,bodies,g.Anchor));
            return true;
        }
        public void Disengage(int id,int tick,IReadOnlyDictionary<int,SocialPresence>? bodies=null)
        {
            var g=Find(id);
            if(borrowed.TryGetValue(id,out var seat))
            {
                borrowed.Remove(id);
                if(g!=null&&g.Id==seat.group&&bodies!=null&&!Contains(seat.displaced)&&
                   bodies.TryGetValue(seat.displaced,out var original)&&Usable(seat.displaced,original)&&
                   original.Surface==g.Surface&&original.Position.Distance(g.Anchor)<=InteractionRange+1.6f)
                {
                    g.Members[g.Members.IndexOf(id)]=seat.displaced;
                    Gather(g,g.Anchor,tick,Positions(g.Members,bodies,g.Anchor));
                    readyAt[id]=tick+60;
                    return;
                }
            }
            if(g!=null)RemoveMember(g,id,tick);
            if(id>0)readyAt[id]=tick+60;
        }
        public void Remove(int id,int tick)
        {
            borrowed.Remove(id);
            var g=Find(id);if(g!=null)RemoveMember(g,id,tick);
            blockedSince.Remove(id);separatedSince.Remove(id);
        }
        public void ReportSteering(int id,int tick,bool blocked)
        {
            var g=Find(id);
            if(g==null||!blocked){blockedSince.Remove(id);return;}
            if(!blockedSince.TryGetValue(id,out int since)){blockedSince[id]=tick;return;}
            if((long)tick-since>=StallTicks)Disengage(id,tick);
        }
        private void Walk(Group g,int tick)
        {
            if(g.Surface!=1){g.Phase=SocialPhase.Talking;g.Until=tick+150;return;}
            uint hash=Hash(g.Id,++g.Cycle);
            SpatialPoint destination=default,focus=default;
            bool browse=false;SocialJourney? journey=null;SpatialPoint[] slots=Array.Empty<SpatialPoint>();
            // Leave through the same doorway after browsing.
            if(g.NeedsExit)
            {
                destination=g.Exit;
                slots=Slots(destination,g.Members.Count,1,g.Id);
                if(slots.Length>0)journey=SocialJourney.TryCreate(district,g.Anchor,destination);
                if(journey!=null)g.NeedsExit=false;
            }
            // Every third outing prefers a shop. Other outings choose a short local walk,
            // a longer stroll where there is a whole quarter to cross.
            if(journey==null&&district!=null&&district.Rooms.Count>0&&g.Cycle%3==1)
            {
                var rooms=district.Rooms.Where(r=>
                {
                    float d=g.Anchor.Distance(new SpatialPoint(r.DoorX,r.DoorZ,0));
                    return d>=3&&d<=22;
                }).OrderBy(r=>r.Block).ToArray();
                for(int i=0;i<rooms.Length;i++)
                {
                    var r=rooms[(int)((hash+(uint)i)%(uint)rooms.Length)];
                    destination=new SpatialPoint(r.DoorX-r.NormalX*2.7f,r.DoorZ-r.NormalZ*2.7f,0);
                    slots=Slots(destination,g.Members.Count,1,g.Id);
                    if(slots.Length==0)continue;
                    journey=SocialJourney.TryCreate(district,g.Anchor,destination);
                    if(journey==null)continue;
                    focus=new SpatialPoint(r.DoorX-r.NormalX*6.8f,r.DoorZ-r.NormalZ*6.8f,1);
                    g.Exit=new SpatialPoint(r.DoorX+r.NormalX*3.5f,r.DoorZ+r.NormalZ*3.5f,0);
                    browse=true;break;
                }
            }
            for(int i=0;journey==null&&i<12;i++)
            {
                double a=(hash%360+i*30)*Math.PI/180;
                float length=district?.Piazza!=null?6+(int)((hash>>9)%9):3+(int)((hash>>9)%5);
                destination=new SpatialPoint(g.Anchor.X+length*(float)Math.Cos(a),g.Anchor.Z+length*(float)Math.Sin(a),g.Anchor.Height);
                slots=Slots(destination,g.Members.Count,g.Surface,g.Id);
                if(slots.Length>0)journey=SocialJourney.TryCreate(district,g.Anchor,destination);
            }
            if(journey==null){g.Phase=SocialPhase.Talking;g.Until=tick+120;return;}
            var route=journey;g.Journey=route;g.Advancing=false;
            var probes=Enumerable.Range(0,g.Members.Count)
                .Select(i=>route.FormationAt(Math.Min(2,route.Length),i,g.Members.Count)).ToArray();
            g.WalkOrder=MatchSlots(probes,g.Slots);
            var arrival=g.WalkOrder.Select(i=>route.FormationAt(route.Length,i,g.Members.Count)).ToArray();
            g.EndSlots=Align(slots,arrival);g.Distance=0;
            g.Phase=SocialPhase.Walking;g.AfterGather=browse?SocialPhase.Browsing:SocialPhase.Talking;
            g.Focus=focus;
        }
        private SpatialPoint Goal(Group g,int index)=>GoalAt(g,index,g.Distance);
        private SpatialPoint GoalAt(Group g,int index,float distance)
        {
            if(g.Phase!=SocialPhase.Walking||g.Journey==null)return g.Slots[index];
            int slot=g.WalkOrder[index];
            var target=g.Journey.FormationAt(distance,slot,g.Members.Count,g.Members[index]);
            // Ease out of the conversation circle over the first metre.
            float blend=Math.Min(1,distance/1.1f);
            var candidate=g.Slots[index].Toward(target,blend);
            return Clear(candidate,g.Surface)?candidate:g.Slots[index];
        }
        public void Advance(int tick,IReadOnlyDictionary<int,SocialPresence> bodies)
        {
            foreach(var key in borrowed.Where(p=>Find(p.Key)?.Id!=p.Value.group).Select(p=>p.Key).ToArray())
                borrowed.Remove(key);
            foreach(var g in groups.ToArray())
            {
                if(!groups.Contains(g))continue;
                foreach(int id in g.Members.ToArray())
                {
                    if(!bodies.TryGetValue(id,out var p)||!Usable(id,p)||p.Surface!=g.Surface)
                    {RemoveMember(g,id,tick);if(!groups.Contains(g))break;continue;}
                    int index=g.Members.IndexOf(id);
                    // A waiting walker must eventually release a member who stopped following.
                    float tolerance=g.Phase==SocialPhase.Walking?2.5f:4f;
                    if(p.Position.Distance(Goal(g,index))<=tolerance){separatedSince.Remove(id);continue;}
                    if(!separatedSince.TryGetValue(id,out int since))separatedSince[id]=tick;
                    else if((long)tick-since>=StallTicks){RemoveMember(g,id,tick);if(!groups.Contains(g))break;}
                }
                if(!groups.Contains(g))continue;
                if(g.Phase==SocialPhase.Walking&&g.Journey!=null)
                {
                    var lag=new float[g.Members.Count];
                    for(int i=0;i<g.Members.Count;i++)
                        lag[i]=bodies.TryGetValue(g.Members[i],out var p)?p.Position.Distance(Goal(g,i)):4f;
                    float pace=SocialLocomotion.GroupPace(lag);
                    float before=g.Distance;
                    g.Distance=Math.Min(g.Journey.Length,g.Distance+1.30f*pace/AuthoritativeArena.TickRate);
                    g.Step=g.Distance-before;g.Advancing=g.Step>0;
                    g.Anchor=g.Journey.At(g.Distance);
                    if(g.Distance>=g.Journey.Length)
                    {
                        if(g.AfterGather==SocialPhase.Browsing)g.NeedsExit=true;
                        g.Anchor=g.Journey.End;g.Slots=g.EndSlots;g.Journey=null;g.Advancing=false;
                        g.Phase=SocialPhase.Gathering;g.Until=tick+75;
                    }
                    continue;
                }
                if(tick<g.Until)continue;
                if(g.Phase==SocialPhase.Gathering)
                {
                    g.Phase=g.AfterGather;g.Until=tick+(g.Phase==SocialPhase.Browsing?180:120)+(int)(Hash(g.Id,g.Cycle)%121);
                }
                else
                {
                    if(g.Members.Count>=4&&g.Cycle>=(g.Members.Count==5?2:3)&&Split(g,bodies,tick)!=null)continue;
                    Walk(g,tick);
                }
            }
            foreach(int id in readyAt.Where(p=>p.Value<=tick).Select(p=>p.Key).ToArray())readyAt.Remove(id);
        }
        public bool TryGoal(int id,int tick,out SpatialPoint goal)
        {
            var g=Find(id);
            if(g==null){goal=default;return false;}
            goal=Goal(g,g.Members.IndexOf(id));return true;
        }
        public bool TryVelocity(int id,out float x,out float z)
        {
            x=z=0;var g=Find(id);
            if(g==null||g.Phase!=SocialPhase.Walking||!g.Advancing)return false;
            int index=g.Members.IndexOf(id);
            float dt=1f/AuthoritativeArena.TickRate;
            var now=Goal(g,index);var before=GoalAt(g,index,Math.Max(0,g.Distance-g.Step));
            x=(now.X-before.X)/dt;z=(now.Z-before.Z)/dt;return true;
        }
        public bool TryCohesion(int id,IReadOnlyDictionary<int,SocialPresence> bodies,out float x,out float z)
        {
            x=z=0;var g=Find(id);
            if(g==null||g.Phase!=SocialPhase.Walking||!bodies.TryGetValue(id,out var self)||!Usable(id,self))return false;
            var others=g.Members.Where(m=>m!=id&&bodies.TryGetValue(m,out var p)&&Usable(m,p)&&p.Surface==self.Surface)
                .Select(m=>bodies[m].Position).ToArray();
            if(others.Length==0)return false;
            (x,z)=SocialCohesion.Compute(self.Position,others);return true;
        }
        public bool TryFace(int id,int tick,out SpatialPoint goal)
        {
            var g=Find(id);
            if(g==null){goal=default;return false;}
            if(g.Phase==SocialPhase.Walking&&g.Journey!=null)
            {goal=g.Journey.At(Math.Min(g.Journey.Length,g.Distance+1));return true;}
            int index=g.Members.IndexOf(id),speaker=SocialConversation.Speaker(g.Id,g.Members.Count,tick);
            float glance=SocialConversation.LookAngle(id,tick);
            if(g.Phase==SocialPhase.Browsing&&Math.Abs(glance)<12)
            {goal=g.Focus;return true;}
            goal=speaker<0?g.Anchor:index==speaker
                ?g.Slots[(speaker+1+(int)(((long)Math.Max(0,tick)/150)%(g.Members.Count-1)))%g.Members.Count]
                :g.Slots[speaker];
            // Brief, smooth changes in attention keep listeners from turning in unison.
            var origin=g.Slots[index];
            float dx=goal.X-origin.X,dz=goal.Z-origin.Z;
            double angle=glance*Math.PI/180;
            goal=new SpatialPoint(origin.X+(float)(dx*Math.Cos(angle)-dz*Math.Sin(angle)),
                origin.Z+(float)(dx*Math.Sin(angle)+dz*Math.Cos(angle)),goal.Height);
            return true;
        }
        public void Reset(){groups.Clear();borrowed.Clear();readyAt.Clear();blockedSince.Clear();separatedSince.Clear();next=1;}
    }

    public static class SocialFormation
    {
        public static (float Side,float Lag) Individual(int id,float distance,float width)
        {
            if(id<=0||!float.IsFinite(distance)||!float.IsFinite(width))return (0,0);
            width=Math.Max(0,Math.Min(1,width));
            uint h=unchecked((uint)id*2654435761u);h^=h>>16;
            double phase=(h%4096)*(2*Math.PI/4096),travel=distance*(.45+((h>>12)%101)*.0025);
            return ((float)(.14*width*Math.Sin(phase+travel)),
                (float)((.07+.15*width)*Math.Sin(phase*.73+travel*.83)));
        }
        // Side is measured across the path and Lag backwards along it, in metres.
        public static (float Side,float Lag) Offset(int slot,int count,float width)
        {
            if(count<2||count>SocialGroups.MaximumSize||slot<0||slot>=count||!float.IsFinite(width))
                throw new ArgumentOutOfRangeException(nameof(slot));
            width=Math.Max(0,Math.Min(1,width));
            float side=0,lag=0;
            if(count%2==0||slot>0)
            {
                int pair=count%2==0?slot:slot-1;
                int row=pair/2+(count%2);
                side=(pair%2==0?-.68f:.68f);
                lag=row*1.08f+(pair%2==0?0:.18f);
            }
            return (side*width,slot*.98f+(lag-slot*.98f)*width);
        }
    }

    #nullable enable
    internal sealed class SocialJourney
    {
        private readonly SpatialPoint[] points;
        private readonly float[] distances,widths;
        private readonly VerticalGroundGrid? grid;
        public SpatialPoint Start=>points[0];
        public SpatialPoint End=>points[points.Length-1];
        public float Length=>distances[distances.Length-1];
        private SocialJourney(SpatialPoint[] points,VerticalDistrict? district)
        {
            this.points=points;distances=new float[points.Length];
            for(int i=1;i<points.Length;i++)distances[i]=distances[i-1]+points[i-1].Distance(points[i]);
            grid=district==null?null:VerticalGroundGrid.For(district);
            int samples=Math.Max(1,(int)Math.Ceiling(Length/.5f));
            widths=new float[samples+1];
            for(int i=0;i<=samples;i++)
            {
                float at=Length*i/samples;
                var center=At(at);var dir=Direction(at);
                var left=new SpatialPoint(center.X-dir.Z*.8f,center.Z+dir.X*.8f,center.Height);
                var right=new SpatialPoint(center.X+dir.Z*.8f,center.Z-dir.X*.8f,center.Height);
                widths[i]=grid==null||(grid.Clear(center,left)&&grid.Clear(center,right))?1:0;
            }
            // Anticipate narrow doors and ease back into two lanes after them.
            float ramp=Length/samples/1.5f;
            for(int i=1;i<=samples;i++)widths[i]=Math.Min(widths[i],widths[i-1]+ramp);
            for(int i=samples-1;i>=0;i--)widths[i]=Math.Min(widths[i],widths[i+1]+ramp);
        }
        private (float X,float Z) Direction(float at)
        {
            var a=At(Math.Max(0,at-.75f));var b=At(Math.Min(Length,at+.75f));
            float x=b.X-a.X,z=b.Z-a.Z,len=(float)Math.Sqrt(x*x+z*z);
            if(len<.15f)
            {
                a=At(at);b=At(Math.Min(Length,at+.5f));
                x=b.X-a.X;z=b.Z-a.Z;len=(float)Math.Sqrt(x*x+z*z);
                if(len<.00001f)return (1f,0f);
            }
            return (x/len,z/len);
        }
        private float WidthAt(float at)
        {
            float sample=Length<=.00001f?0:Math.Max(0,Math.Min(Length,at))/Length*(widths.Length-1);
            int index=Math.Min(widths.Length-2,(int)sample);
            return widths[index]+(widths[index+1]-widths[index])*(sample-index);
        }
        public SpatialPoint FormationAt(float distance,int slot,int count,int member=0)
        {
            float at=Math.Max(0,Math.Min(Length,distance));
            float width=WidthAt(at);
            // Keep the rear of the group narrow until it has cleared the opening.
            for(float back=.5f;back<=(count-1)*.98f;back+=.5f)
                width=Math.Min(width,WidthAt(Math.Max(0,at-back)));
            var offset=SocialFormation.Offset(slot,count,width);
            var individual=SocialFormation.Individual(member,at,width);
            float fade=Math.Max(0,Math.Min(1,Math.Min(at,Length-at)/1.5f));
            float lag=Math.Max(0,offset.Lag+individual.Lag*fade);
            offset.Side+=individual.Side*fade;
            float along=Math.Max(0,at-lag);
            var center=At(along);var dir=Direction(along);
            var goal=new SpatialPoint(center.X-dir.Z*offset.Side,center.Z+dir.X*offset.Side,center.Height);
            return grid==null||grid.Clear(center,goal)?goal:center;
        }
        public static SocialJourney? TryCreate(VerticalDistrict? district,SpatialPoint from,SpatialPoint to)
        {
            if(!from.Finite||!to.Finite||from.Distance(to)<.1f)return null;
            if(district==null)return new SocialJourney(new[]{from,to},null);
            var grid=VerticalGroundGrid.For(district);
            var path=grid.Path(from,to);
            if(path.Length==0)return null;
            // Keep the longest clear segments to avoid a stair-step walk on the grid.
            var smooth=new List<SpatialPoint>{from};
            int next=0;
            while(next<path.Length)
            {
                int far=path.Length-1;
                while(far>next&&!grid.Clear(smooth[smooth.Count-1],path[far]))far--;
                smooth.Add(path[far]);next=far+1;
            }
            return new SocialJourney(smooth.ToArray(),district);
        }
        public SpatialPoint At(float distance)
        {
            if(distance<=0)return Start;
            for(int i=1;i<distances.Length;i++)
            {
                if(distance>distances[i])continue;
                float length=distances[i]-distances[i-1];
                return length<.00001f?points[i]:points[i-1].Toward(points[i],(distance-distances[i-1])/length);
            }
            return End;
        }
    }

    public readonly struct SocialNeighbor
    {
        public readonly int Id,Surface;
        public readonly SpatialPoint Position;
        public readonly float VelocityX,VelocityZ;
        public SocialNeighbor(int id,int surface,SpatialPoint position,float x,float z)
        {Id=id;Surface=surface;Position=position;VelocityX=x;VelocityZ=z;}
    }

    // Predict short encounters before the physical sweep. Inputs and outputs are
    // normalized walking controls. The caller retains the last passing side.
    public static class SocialAvoidance
    {
        private static float Risk(int id,SpatialPoint at,int surface,float x,float z,float speed,
            IReadOnlyList<SocialNeighbor> neighbors)
        {
            float risk=0;
            foreach(var n in neighbors)
            {
                if(n.Id==id||n.Id<=0||n.Surface!=surface||!n.Position.Finite||
                   !float.IsFinite(n.VelocityX)||!float.IsFinite(n.VelocityZ)||
                   Math.Abs(n.Position.Height-at.Height)>.75f)continue;
                float px=n.Position.X-at.X,pz=n.Position.Z-at.Z;
                if(px*px+pz*pz>20.25f)continue;
                float vx=n.VelocityX-x*speed,vz=n.VelocityZ-z*speed;
                float vv=vx*vx+vz*vz;
                float t=vv<.00001f ? .15f : Math.Max(.15f,Math.Min(.9f,-(px*vx+pz*vz)/vv));
                float dx=px+vx*t,dz=pz+vz*t,dist=(float)Math.Sqrt(dx*dx+dz*dz);
                float close=Math.Max(0,1.02f-dist),contact=Math.Max(0,.82f-dist);
                risk+=45*close*close+180*contact*contact;
            }
            return risk;
        }
        public static (float X,float Z,int Side) Choose(int id,SpatialPoint at,int surface,float x,float z,float speed,
            IReadOnlyList<SocialNeighbor> neighbors,int preferredSide)
        {
            if(id<=0||surface<=0||!at.Finite||!float.IsFinite(x)||!float.IsFinite(z)||
               !float.IsFinite(speed)||speed<=0||neighbors==null)return (0,0,0);
            float length=(float)Math.Sqrt(x*x+z*z);
            if(length<.00001f)return (0,0,0);
            if(length>1){x/=length;z/=length;}
            float bestRisk=Risk(id,at,surface,x,z,speed,neighbors);
            if(bestRisk<.00001f)return (x,z,0);
            float bx=x,bz=z,best=bestRisk;int side=0;
            foreach(float scale in new[]{1f,.75f,.5f,.25f,0f})
            foreach(float angle in new[]{0f,25f,-25f,45f,-45f,65f,-65f,90f,-90f})
            {
                double rad=angle*Math.PI/180,c=Math.Cos(rad),s=Math.Sin(rad);
                float cx=(float)(x*c-z*s)*scale,cz=(float)(x*s+z*c)*scale;
                int turn=scale==0?0:Math.Sign(angle);
                float dx=(cx-x)*speed,dz=(cz-z)*speed;
                float score=Risk(id,at,surface,cx,cz,speed,neighbors)+dx*dx+dz*dz;
                if(turn!=0&&preferredSide!=0&&turn!=preferredSide)score+=.18f;
                if(turn<0)score+=.0001f;
                if(score>=best)continue;
                best=score;bx=cx;bz=cz;side=turn;
            }
            return (bx,bz,side);
        }
    }

    // Softened group coherence adapted from PySocialForce's GroupCoherenceForceAlt.
    // MIT notice: docs/third-party/pysocialforce-MIT.txt.
    public static class SocialCohesion
    {
        public static (float X,float Z) Compute(SpatialPoint self,IReadOnlyList<SpatialPoint> others)
        {
            if(!self.Finite||others==null||others.Count<1||others.Count>=SocialGroups.MaximumSize)return (0,0);
            double x=self.X,z=self.Z;
            foreach(var p in others)
            {
                if(!p.Finite||Math.Abs(p.Height-self.Height)>.75f)return (0,0);
                x+=p.X;z+=p.Z;
            }
            int count=others.Count+1;
            x=x/count-self.X;z=z/count-self.Z;
            double norm=Math.Sqrt(x*x+z*z);
            if(norm<.00001)return (0,0);
            double softened=(Math.Tanh(norm-(count-1)*.5)+1)*.5;
            double scale=Math.Min(.18*softened,.35/norm);
            return ((float)(x*scale),(float)(z*scale));
        }
    }

    public static class SocialConversation
    {
        private static uint Hash(int id)
        {uint h=unchecked((uint)id*2654435761u);h^=h>>16;return unchecked(h*2246822519u);}
        public static int Speaker(int group,int count,int tick)
        {
            if(group<=0||count<2||count>SocialGroups.MaximumSize||tick<0)return -1;
            uint h=Hash(group);long clock=(long)tick+h%150;
            int within=(int)(clock%150),start=8+(int)(h%14),end=108+(int)((h>>8)%28);
            return within<start||within>=end?-1:(int)((clock/150+group)%count);
        }
        public static float LookAngle(int id,int tick)
        {
            if(id<=0||tick<0)return 0;
            uint h=Hash(id);int period=110+(int)(h%61);
            double phase=((long)tick+(h>>8)%period)%period/(double)period;
            if(phase>.32)return 0;
            double wave=Math.Sin(Math.PI*phase/.32);
            return (float)(22*wave*wave*((h&1)==0?1:-1));
        }
    }

    public static class SocialLocomotion
    {
        public static float GroupPace(IReadOnlyList<float> distances)
        {
            if(distances==null||distances.Count<2||distances.Count>SocialGroups.MaximumSize||
               distances.Any(d=>!float.IsFinite(d)||d<0))return 0;
            var sorted=distances.OrderBy(d=>d).ToArray();
            // A single straggler can catch up without stopping a larger group.
            float lag=sorted[sorted.Length-(sorted.Length>=3?2:1)];
            return Math.Max(0,Math.Min(1,(4f-lag)/3.35f));
        }

        public static (float Speed,float Acceleration,float Deceleration) Profile(int id)
        {
            uint h=unchecked((uint)id*2654435761u);h^=h>>16;
            return (Math.Min(1.65f,1.45f+(h%101)/500f),2.8f+((h>>8)%101)/125f,5f+((h>>16)%101)/100f);
        }
        // Combine the formation velocity with a bounded correction toward the slot.
        // Inputs to TryStroll are normalized against the member's walking speed.
        public static (float X,float Z) Desired(float dx,float dz,float vx,float vz,float speed)
        {
            if(!float.IsFinite(dx)||!float.IsFinite(dz)||!float.IsFinite(vx)||!float.IsFinite(vz)||
               !float.IsFinite(speed)||speed<=0)return (0,0);
            float x=vx+2.2f*dx,z=vz+2.2f*dz;
            float length=(float)Math.Sqrt(x*x+z*z);
            float scale=1/Math.Max(speed,length);
            return (x*scale,z*scale);
        }
        public static (float X,float Z) Turn(float x,float z,float towardX,float towardZ,float seconds)
        {
            if(!float.IsFinite(x)||!float.IsFinite(z)||!float.IsFinite(towardX)||!float.IsFinite(towardZ)||
               !float.IsFinite(seconds)||seconds<=0)return (x,z);
            float length=(float)Math.Sqrt(x*x+z*z),target=(float)Math.Sqrt(towardX*towardX+towardZ*towardZ);
            if(target<.00001f)return (x,z);
            if(length<.00001f)return (towardX/target,towardZ/target);
            double angle=Math.Atan2(z*towardX-x*towardZ,x*towardX+z*towardZ);
            double turn=Math.Max(-2.8*seconds,Math.Min(2.8*seconds,angle));
            return ((float)((x*Math.Cos(turn)+z*Math.Sin(turn))/length),
                    (float)((z*Math.Cos(turn)-x*Math.Sin(turn))/length));
        }
    }

    // The adapter must sweep each proposed displacement and commit at most one.
    public static class SocialSteering
    {
        public static bool TryVelocity(float x,float z,int id,Func<float,float,bool> tryWalk)
        {
            if(id<=0||!float.IsFinite(x)||!float.IsFinite(z))return false;
            if(tryWalk(x,z))return true;
            float sign=(id&1)==0?1:-1;
            foreach(float angle in new[]{35f*sign,-35f*sign,65f*sign,-65f*sign})
            {
                double rad=angle*Math.PI/180,cos=Math.Cos(rad),sin=Math.Sin(rad);
                if(tryWalk((float)(x*cos-z*sin),(float)(x*sin+z*cos)))return true;
            }
            return false;
        }
        public static bool TryStep(SpatialPoint from,SpatialPoint goal,int id,Func<float,float,bool> tryWalk)
        {
            if(id<=0||!from.Finite||!goal.Finite||Math.Abs(from.Height-goal.Height)>.01f)return false;
            float dx=goal.X-from.X,dz=goal.Z-from.Z,len=(float)Math.Sqrt(dx*dx+dz*dz);
            if(len<.00001f)return false;
            float scale=Math.Min(1,len/(TraversalBody.WalkSpeed/AuthoritativeArena.TickRate))/len;
            dx*=scale;dz*=scale;
            if(tryWalk(dx,dz))return true;
            float sign=(id&1)==0?1:-1;
            foreach(float angle in new[]{35f*sign,-35f*sign,65f*sign,-65f*sign})
            {
                double rad=angle*Math.PI/180,cos=Math.Cos(rad),sin=Math.Sin(rad);
                if(tryWalk((float)(dx*cos-dz*sin),(float)(dx*sin+dz*cos)))return true;
            }
            return false;
        }
    }
}
