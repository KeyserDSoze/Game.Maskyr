using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Metres. X/Z remain horizontal as in v1; Height is independent, not a floor ID.
    public readonly struct SpatialPoint:IEquatable<SpatialPoint>
    {
        public readonly float X,Z,Height;
        public SpatialPoint(float x,float z,float height){X=x;Z=z;Height=height;}
        public bool Finite=>!float.IsNaN(X)&&!float.IsInfinity(X)&&!float.IsNaN(Z)&&!float.IsInfinity(Z)&&
            !float.IsNaN(Height)&&!float.IsInfinity(Height);
        public float HorizontalLength=>(float)Math.Sqrt(X*X+Z*Z);
        public float Distance(SpatialPoint p)
        {double x=X-p.X,z=Z-p.Z,h=Height-p.Height;return (float)Math.Sqrt(x*x+z*z+h*h);}
        public SpatialPoint Toward(SpatialPoint p,float t)=>new SpatialPoint(X+(p.X-X)*t,Z+(p.Z-Z)*t,Height+(p.Height-Height)*t);
        public bool Equals(SpatialPoint other)=>X.Equals(other.X)&&Z.Equals(other.Z)&&Height.Equals(other.Height);
#nullable enable
        public override bool Equals(object? obj)=>obj is SpatialPoint p&&Equals(p);
#nullable restore
        public override int GetHashCode()=>unchecked((X.GetHashCode()*397^Z.GetHashCode())*397^Height.GetHashCode());
    }
    public readonly struct SpatialBounds
    {
        public readonly float MinX,MaxX,MinZ,MaxZ,MinHeight,MaxHeight;
        public SpatialBounds(float minX,float maxX,float minZ,float maxZ,float minHeight,float maxHeight)
        {
            if(!new SpatialPoint(minX,minZ,minHeight).Finite||!new SpatialPoint(maxX,maxZ,maxHeight).Finite||
               !(maxX>minX&&maxX-minX<=500&&maxZ>minZ&&maxZ-minZ<=500&&maxHeight>minHeight&&maxHeight-minHeight<=100))
                throw new ArgumentException("Invalid bounded spatial map.");
            MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;MinHeight=minHeight;MaxHeight=maxHeight;
        }
        public bool Contains(SpatialPoint p)=>p.Finite&&p.X>=MinX&&p.X<=MaxX&&p.Z>=MinZ&&p.Z<=MaxZ&&p.Height>=MinHeight&&p.Height<=MaxHeight;
        public bool Valid=>MaxX>MinX&&MaxZ>MinZ&&MaxHeight>MinHeight;
    }
    // A logical walk region, never a substitute for collision or floor support.
    public readonly struct WalkSurface
    {
        public readonly int Id;
        public readonly float MinX,MaxX,MinZ,MaxZ,Height;
        public WalkSurface(int id,float minX,float maxX,float minZ,float maxZ,float height)
        {
            if(id<=0||!new SpatialPoint(minX,minZ,height).Finite||!new SpatialPoint(maxX,maxZ,height).Finite||
               !(maxX>minX&&maxZ>minZ))throw new ArgumentException("Invalid walk surface.");
            Id=id;MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;Height=height;
        }
        public bool Contains(SpatialPoint p)=>p.Finite&&Math.Abs(p.Height-Height)<=.001f&&p.X>=MinX&&p.X<=MaxX&&p.Z>=MinZ&&p.Z<=MaxZ;
        public bool Inside(SpatialBounds bounds)=>Id>0&&MaxX>MinX&&MaxZ>MinZ&&
            bounds.Contains(new SpatialPoint(MinX,MinZ,Height))&&bounds.Contains(new SpatialPoint(MaxX,MaxZ,Height));
    }
    public enum TraversalKind {Door,Climb,Jump,Hatch,Drop}
    public sealed class TraversalLink
    {
        public readonly int Id,From,To,DurationTicks;
        public readonly TraversalKind Kind;
        public readonly SpatialPoint Entry,Exit;
        public bool IsStair {get;internal set;}
        // A wall climb whose face also has holds to go up by.
        internal bool HasHolds {get;set;}
        public int WindowId {get;internal set;}
        public bool WindowExit {get;internal set;}
        public SpatialPoint? WindowHang {get;internal set;}
        public float DoorApproachReach {get;internal set;}
        // A nonzero width declares a solid flight beneath the walking path.
        public float SolidHalfWidth {get;internal set;}
        public int StairId {get;internal set;}
        // Unit vector from the wall toward open air for wall climbs; zero for every other link.
        public (float X,float Z) Outward {get;internal set;}
        private readonly SpatialPoint[] via;
        public TraversalLink(int id,int from,int to,TraversalKind kind,SpatialPoint entry,SpatialPoint exit,int durationTicks,params SpatialPoint[] waypoints)
        {
            if(id<=0||from<=0||to<=0||!Enum.IsDefined(typeof(TraversalKind),kind)||!entry.Finite||!exit.Finite||
               durationTicks<1||durationTicks>300||waypoints==null||waypoints.Length>8||waypoints.Any(p=>!p.Finite)||
               (from==to&&kind!=TraversalKind.Jump))throw new ArgumentException("Invalid traversal link.");
            float h=exit.Height-entry.Height,dist=entry.Distance(exit);
            bool valid=kind==TraversalKind.Door?Math.Abs(h)<=.2f&&dist<=4.5f&&dist>.05f:
                kind==TraversalKind.Climb?Math.Abs(h)>=.25f&&Math.Abs(h)<=12&&dist<=14:
                kind==TraversalKind.Jump?Math.Abs(h)<=2.5f&&dist<=5&&dist>.05f:
                h<=-.25f&&h>=-14&&dist<=16;
            if(!valid)throw new ArgumentException("Unsupported traversal geometry.");
            Id=id;From=from;To=to;Kind=kind;Entry=entry;Exit=exit;DurationTicks=durationTicks;via=(SpatialPoint[])waypoints.Clone();
        }
        public SpatialPoint[] PathFrom(SpatialPoint start)=>new[]{start,Entry}.Concat(via).Append(Exit).ToArray();
        // A level doorway, passage or bridge mouth is ordinary ground, not an authored movement.
        public bool IsWalkway=>Kind==TraversalKind.Door&&!IsStair&&WindowId==0&&!WindowExit&&via.Length==0&&
            Math.Abs(Exit.Height-Entry.Height)<=.001f;
        private const float WalkwayHalfWidth=1f;
        // Distance walked along the strip between both ends, or a negative value outside it.
        internal float Along(SpatialPoint p)
        {
            float dx=Exit.X-Entry.X,dz=Exit.Z-Entry.Z,length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<.05f||Math.Abs(p.Height-Entry.Height)>.001f)return -1;
            float px=p.X-Entry.X,pz=p.Z-Entry.Z,along=(px*dx+pz*dz)/length;
            return along>=0&&along<=length&&Math.Abs(px*dz-pz*dx)/length<=WalkwayHalfWidth?along:-1;
        }
        // The point beside a ledge, at its height, from which the body steps onto it.
        internal SpatialPoint? Rim=>via.Length>0&&Math.Abs(via[via.Length-1].Height-Exit.Height)<.05f?via[via.Length-1]:null;
        internal bool Inside(SpatialBounds bounds)=>bounds.Contains(Entry)&&bounds.Contains(Exit)&&via.All(bounds.Contains);
    }
    public sealed class TraversalMap
    {
        private readonly Dictionary<int,WalkSurface> surfaces=new();
        private readonly Dictionary<int,TraversalLink> links=new();
        private readonly SolidStairFlight[] stairFlights;
        // Still null while the constructor validates anchors against plain surfaces.
        private readonly Dictionary<int,TraversalLink[]>? walkways;
        // Edges a body can hang from; the district derives them from its own boxes.
        internal HangEdge[] Edges=Array.Empty<HangEdge>();
        // Wall climbs that a jump can catch in mid-air. Window routes keep their own sill hold.
        internal readonly TraversalLink[] Catchable;
        public readonly string Id;
        public readonly SpatialBounds Bounds;
        public TraversalMap(string id,SpatialBounds bounds,IEnumerable<WalkSurface> regions,IEnumerable<TraversalLink> transitions,
            IEnumerable<HangEdge>? edges=null)
        {
            if(string.IsNullOrWhiteSpace(id)||id.Length>64||!bounds.Valid)throw new ArgumentException("Invalid map.");
            Id=id;Bounds=bounds;
            foreach(var surface in regions)
            {
                if(surfaces.Count>=4096||!surface.Inside(bounds)||surfaces.ContainsKey(surface.Id))throw new ArgumentException("Invalid surface.");
                surfaces.Add(surface.Id,surface);
            }
            if(surfaces.Count==0)throw new ArgumentException("Empty map.");
            foreach(var link in transitions)
            {
                if(link==null)throw new ArgumentException("Null traversal link.");
                if(links.Count>=16384||links.ContainsKey(link.Id)||!link.Inside(bounds)||
                   !Contains(link.From,link.Entry)||!Contains(link.To,link.Exit))
                    throw new ArgumentException($"Invalid traversal anchors for link {link.Id} ({link.From} to {link.To}): " +
                        $"duplicate={links.ContainsKey(link.Id)}, bounded={link.Inside(bounds)}, " +
                        $"entry={Contains(link.From,link.Entry)}, exit={Contains(link.To,link.Exit)}.");
                links.Add(link.Id,link);
            }
            if(edges!=null)Edges=edges.ToArray();
            walkways=links.Values.Where(l=>l.IsWalkway).GroupBy(l=>l.From).ToDictionary(g=>g.Key,g=>g.OrderBy(l=>l.Id).ToArray());
            stairFlights=links.Values.Where(l=>l.IsStair&&l.SolidHalfWidth>0&&l.Exit.Height>l.Entry.Height)
                .Select(l=>new SolidStairFlight(l,Id==VerticalDistrict.IdV3&&StairEnclosure.Closed(l.To))).ToArray();
            Catchable=links.Values.Where(l=>l.Kind==TraversalKind.Climb&&!l.IsStair&&l.WindowId==0&&!l.WindowExit&&
                    l.Outward!=(0f,0f)&&l.Rim.HasValue)
                .OrderBy(l=>l.Id).ToArray();
            // Reverse links share the identity of the ascending flight.
            var stairs=links.Values.Where(l=>l.IsStair).ToArray();
            foreach(var up in stairs.Where(l=>l.Exit.Height>l.Entry.Height))
            {
                up.StairId=up.Id;
                foreach(var down in stairs.Where(l=>l.From==up.To&&l.To==up.From&&l.Entry.Equals(up.Exit)&&l.Exit.Equals(up.Entry)))
                    down.StairId=up.Id;
            }
        }
        internal bool StairBlocks(SpatialPoint a,SpatialPoint b)
        {
            foreach(var flight in stairFlights)if(flight.Blocks(a,b))return true;
            return false;
        }
        // A surface also reaches along its walkways, which close the sill or the gap to the next one.
        public bool Contains(int surface,SpatialPoint p)
        {
            if(!Bounds.Contains(p)||!surfaces.TryGetValue(surface,out var s))return false;
            if(s.Contains(p))return true;
            foreach(var way in WalkwaysFrom(surface))if(way.Along(p)>=0)return true;
            return false;
        }
        internal TraversalLink[] WalkwaysFrom(int surface)=>
            walkways!=null&&walkways.TryGetValue(surface,out var ways)?ways:Array.Empty<TraversalLink>();
        // Candidate support levels crossed during a descending sweep, highest first.
        internal IEnumerable<(TraversalLink link,SpatialPoint point)> StairLandings(SpatialPoint from,SpatialPoint to)
        {
            foreach(var flight in stairFlights)
                if(flight.TryLanding(from,to,out var point))yield return (flight.Link,point);
        }
        internal IEnumerable<WalkSurface> LandingSurfaces(SpatialPoint from,SpatialPoint to)=>
            surfaces.Values.Where(s=>s.Height<=from.Height+.001f&&s.Height>=to.Height-.001f)
                .OrderByDescending(s=>s.Height).ThenBy(s=>s.Id);
#nullable enable
        public bool TryLink(int id,out TraversalLink? link)=>links.TryGetValue(id,out link);
        private Dictionary<int,TraversalLink[]>? outgoing;
        internal IEnumerable<TraversalLink> LinksFrom(int surface)=>
            (outgoing??=links.Values.GroupBy(l=>l.From).ToDictionary(g=>g.Key,g=>g.OrderBy(l=>l.Id).ToArray()))
                .TryGetValue(surface,out var found)?found:Array.Empty<TraversalLink>();
#nullable restore
    }
    // Trusted engine boundary. TrySweep must be atomic: on false the capsule stays at from.
    // HasSupport checks actual support at the candidate foot position, without moving the body.
    public interface ISpatialTraversalWorld
    {
        bool TrySweep(int entity,SpatialPoint from,SpatialPoint to);
        bool HasSupport(int entity,SpatialPoint point);
    }
    public enum TraversalState {Grounded,Traversing,Interrupted,Airborne,Hanging}
    // Reference deterministic traversal body. Only simulation ticks invoke it; not wired into v1.
    public sealed partial class TraversalBody
    {
        public const float WalkSpeed=2.2f,RunSpeed=5f,Acceleration=16f,Deceleration=30f;
        private const float LowClimbRise=1.3f,LowReach=1.2f,RunLowReach=1.8f,StepDownLaunch=2.6f,CatchRise=1.9f,CatchReach=.9f;
        private const int CatchTicks=18;
        private const float ClimbEntryRadius=.85f,DefaultEntryRadius=.4f,DropEntryRadius=1.1f,GrabReach=2.1f,RunGrabReach=3.4f,AutoClimbReach=1.6f,AutoDoorReach=.6f,GrabStandingReach=1.2f;
        private readonly int entity;
        private readonly TraversalMap map;
        private readonly ISpatialTraversalWorld world;
        private readonly Func<TraversalLink,bool>? allowLink;
        private readonly Func<int,int,bool>? allowSurface;
        private readonly Func<SpatialPoint,SpatialPoint,bool>? allowMove;
        private readonly Func<SpatialPoint,SpatialPoint,bool>? clear,around;
        private int lastSurface,roundSide;
        // True while the body is stepping around an obstacle without losing its heading.
        public bool Rounding {get;private set;}
        public (float X,float Z) Heading {get{float s=HorizontalSpeed;return s>.01f?(velocityX/s,velocityZ/s):(0,0);}}
        private SpatialPoint[] path=Array.Empty<SpatialPoint>();
        private float[] cumulative=Array.Empty<float>();
        private int progress,duration,destination,jumpTick;
        private TraversalKind activeKind;
        private bool activeWindowExit,windowContinued,activeWalkway;
        private int windowHoldTick;
        public bool HangingAtWindow=>State==TraversalState.Traversing&&activeWindowExit&&windowHoldTick>0&&!windowContinued&&progress>=windowHoldTick;
        private SpatialPoint activeEntry,activeExit;
        private (float X,float Z) activeOutward;
        private JumpArc jump;
        private float jumpVelocityX,jumpVelocityZ;
        private float fallVelocity,velocityX,velocityZ,climbEntryRatio;
        private int fallNudgeDirection=-1;
        private bool walkingStair;
        private int stairOrigin;
        private float stairDistance,stairSpeed,stairOffset,stairSideX,stairSideZ;
        private TraversalLink? stairLink;
        public float StairOffset=>stairOffset;
        public bool OnStair=>walkingStair;
        public (float X,float Z) StairFacing
        {
            get
            {
                if(!walkingStair||stairLink==null)return (0,0);
                float x=stairLink.Exit.X-stairLink.Entry.X,z=stairLink.Exit.Z-stairLink.Entry.Z;
                float length=(float)Math.Sqrt(x*x+z*z);
                float sign=stairSpeed<-.01f?-1:1;
                return length>.001f?(sign*x/length,sign*z/length):(0,0);
            }
        }
        public bool TryStairTraveler(bool player,bool running,bool yielding,out StairTraveler traveler)
        {
            traveler=default;
            if(!walkingStair||stairLink==null||stairLink.StairId==0)return false;
            var l=stairLink;
            float dx=l.Exit.X-l.Entry.X,dz=l.Exit.Z-l.Entry.Z,len=(float)Math.Sqrt(dx*dx+dz*dz);
            if(len<.01f)return false;
            float t=((Position.X-l.Entry.X)*dx+(Position.Z-l.Entry.Z)*dz)/len;
            int sign=l.Exit.Height>l.Entry.Height?1:-1;
            traveler=new StairTraveler(entity,l.StairId,sign>0?t:len-t,stairSpeed<-.01f?-sign:sign,stairOffset,player,running,yielding,
                SideLimit<2*SpatialBlockoutWorld.Radius);
            return true;
        }
        private float SideLimit=>stairLink!=null&&stairLink.SolidHalfWidth>0?
            Math.Min(StairTraffic.SideOffset,stairLink.SolidHalfWidth-SpatialBlockoutWorld.Radius):StairTraffic.SideOffset;
        // Every actor uses the same bounded, collision-swept sideways movement.
        public bool TryShiftStair(float target)
        {
            if(!walkingStair||State!=TraversalState.Traversing||!float.IsFinite(target))return false;
            float limit=SideLimit;
            target=Math.Max(-limit,Math.Min(limit,target));
            float delta=Math.Max(-StairTraffic.YieldSpeed/AuthoritativeArena.TickRate,
                Math.Min(StairTraffic.YieldSpeed/AuthoritativeArena.TickRate,target-stairOffset));
            if(Math.Abs(delta)<.00001f)return true;
            var next=new SpatialPoint(Position.X+stairSideX*delta,Position.Z+stairSideZ*delta,Position.Height);
            if(!Sweep(Position,next))return false;
            Position=next;stairOffset+=delta;return true;
        }
        // A carried load slows the body; bounded so it can never freeze or exceed normal speed.
        public float SpeedScale {get{return speedScale;}set{speedScale=float.IsFinite(value)?Math.Max(.3f,Math.Min(1f,value)):1f;}}
        private float speedScale=1f;
        // Which way the move that just ended was heading; read once, by the command that follows it.
        private (float X,float Z) arrival;
        private bool arrived;
        // Ticks before a climb, drop or pull-up puts the body back on its feet; zero in anything else.
        public int MoveTicksLeft=>
            State==TraversalState.Traversing&&!walkingStair&&!(activeWindowExit&&!windowContinued)?duration-progress:
            State==TraversalState.Hanging&&edgeMove.Length>0&&arrivesOnTop?edgeTicks-edgeTick:0;
        // Whoever keeps going out of a move is already moving, rather than starting again from rest.
        public bool KeepMomentum(float x,float z,bool running)
        {
            if(!arrived)return false;
            arrived=false;
            float length=(float)Math.Sqrt(x*x+z*z);
            if(State!=TraversalState.Grounded||!(length>=.7f&&length<=1.5f))return false;
            x/=length;z/=length;
            if(x*arrival.X+z*arrival.Z<-.5f)return false;
            float speed=(running?RunSpeed:WalkSpeed)*speedScale;
            velocityX=x*speed;velocityZ=z*speed;return true;
        }
        private void Arrive(float x,float z)
        {
            float length=(float)Math.Sqrt(x*x+z*z);
            arrived=length>.01f;
            if(arrived)arrival=(x/length,z/length);
        }
        // Forward is along the last level stretch of the way. A way straight up or down has none:
        // then it is into the wall that was climbed, or away from the one that was dropped from.
        private void ArriveAlongPath()
        {
            for(int i=path.Length-1;i>0;i--)
            {
                float x=path[i].X-path[i-1].X,z=path[i].Z-path[i-1].Z;
                if(x*x+z*z>.0004f){Arrive(x,z);return;}
            }
            float side=activeKind==TraversalKind.Drop?1:-1;
            Arrive(side*activeOutward.X,side*activeOutward.Z);
        }
        public SpatialPoint Position {get;private set;}
        public int SurfaceId {get;private set;}
        public TraversalState State {get;private set;}
        public float HorizontalSpeed=>(float)Math.Sqrt(velocityX*velocityX+velocityZ*velocityZ);
        public TraversalBody(int id,TraversalMap map,ISpatialTraversalWorld world,int surface,SpatialPoint start,Func<TraversalLink,bool>? allowLink=null,Func<int,int,bool>? allowSurface=null,
            Func<SpatialPoint,SpatialPoint,bool>? allowMove=null,Func<SpatialPoint,SpatialPoint,bool>? clear=null,
            Func<SpatialPoint,SpatialPoint,bool>? around=null)
        {
            this.map=map??throw new ArgumentNullException(nameof(map));
            this.world=world??throw new ArgumentNullException(nameof(world));
            if(id<=0||!map.Contains(surface,start)||!world.HasSupport(id,start))throw new ArgumentException("Invalid supported spawn.");
            entity=id;SurfaceId=surface;Position=start;this.allowLink=allowLink;this.allowSurface=allowSurface;this.allowMove=allowMove;this.clear=clear;this.around=around??clear;lastSurface=surface;
        }
        private bool Sweep(SpatialPoint from,SpatialPoint to)=>
            (allowMove==null||allowMove(from,to))&&world.TrySweep(entity,from,to);
        public bool TryWalk(float x,float z,bool running)
        {
            if(State!=TraversalState.Grounded||!(x>=-1&&x<=1&&z>=-1&&z<=1))return false;
            float length=(float)Math.Sqrt(x*x+z*z),step=(running?RunSpeed:WalkSpeed)*speedScale/AuthoritativeArena.TickRate;
            if(length>1){x/=length;z/=length;}
            var next=new SpatialPoint(Position.X+x*step,Position.Z+z*step,Position.Height);
            if(!map.Contains(SurfaceId,next)||!world.HasSupport(entity,next)||!Sweep(Position,next))return false;
            Position=next;return true;
        }
        public void Halt(){velocityX=velocityZ=0;Rounding=false;}
        // Player locomotion: bounded acceleration gives starts, stops and turns weight; collision removes momentum.
        public bool TryDrive(float x,float z,bool running)
        {
            if(!Drive(x,z,running?RunSpeed:WalkSpeed,Acceleration,Deceleration))return false;
            CrossWalkway();return true;
        }
        // The surface changes just past the middle, so turning back there does not flicker between both.
        internal void CrossWalkway()
        {
            foreach(var way in map.WalkwaysFrom(SurfaceId))
            {
                if(way.Along(Position)<=way.Entry.Distance(way.Exit)/2+.05f||!map.Contains(way.To,Position)||
                   (allowLink!=null&&!allowLink(way))||(allowSurface!=null&&!allowSurface(SurfaceId,way.To)))continue;
                SurfaceId=lastSurface=way.To;return;
            }
        }
        // An authored crossing of level ground, used by residents and by the traverse key.
        public bool CrossingWalkway=>State==TraversalState.Traversing&&!walkingStair&&activeWalkway;
        // Social walking uses the same swept movement with a slower, bounded response.
        public bool TryStroll(float x,float z,float speed,float acceleration,float deceleration)
        {
            if(!float.IsFinite(speed)||!float.IsFinite(acceleration)||!float.IsFinite(deceleration)||
               speed<=0||speed>WalkSpeed||acceleration<=0||acceleration>Acceleration||
               deceleration<=0||deceleration>Deceleration)return false;
            return Drive(x,z,speed,acceleration,deceleration);
        }
        private bool Drive(float x,float z,float speed,float acceleration,float deceleration)
        {
            if(State!=TraversalState.Grounded||!(x>=-1&&x<=1&&z>=-1&&z<=1))return false;
            float length=(float)Math.Sqrt(x*x+z*z);
            if(length>1){x/=length;z/=length;length=1;}
            float top=speed*speedScale,targetSpeed=top*length,tx=x*top,tz=z*top;
            float dt=1f/AuthoritativeArena.TickRate,dx=tx-velocityX,dz=tz-velocityZ;
            float delta=(float)Math.Sqrt(dx*dx+dz*dz),limit=(targetSpeed>=HorizontalSpeed?acceleration:deceleration)*dt;
            if(delta<=limit){velocityX=tx;velocityZ=tz;}
            else{velocityX+=dx/delta*limit;velocityZ+=dz/delta*limit;}
            if(targetSpeed==0&&HorizontalSpeed<.02f)Halt();
            var next=new SpatialPoint(Position.X+velocityX*dt,Position.Z+velocityZ*dt,Position.Height);
            Rounding=false;
            if(next.Equals(Position))return false;
            if(CanDriveTo(next)){Position=next;roundSide=0;return true;}
            // A blocked diagonal step can still move along a wall. Sweep one
            // axis at a time, preferring the larger component and breaking ties
            // consistently. Never bypass support or collision for a slide.
            bool diagonal=Math.Abs(velocityX)>.00001f&&Math.Abs(velocityZ)>.00001f;
            bool xFirst=Math.Abs(velocityX)>=Math.Abs(velocityZ);
            if(diagonal&&(TryDriveAxis(dt,xFirst,.35f)||TryDriveAxis(dt,!xFirst,.35f)))return true;
            // A narrow obstacle is stepped around before settling for a crawl.
            if(TryRound(dt))return true;
            if(diagonal&&(TryDriveAxis(dt,xFirst,0)||TryDriveAxis(dt,!xFirst,0)))return true;
            Halt();return false;
        }
        private bool TryRound(float dt)
        {
            float speed=HorizontalSpeed;
            if(around==null||speed<.2f)return false;
            float fx=velocityX/speed,fz=velocityZ/speed,h=Position.Height;
            int first=roundSide!=0?roundSide:1;
            for(float offset=.15f;offset<=1.11f;offset+=.15f)
                for(int i=0;i<2;i++)
                {
                    int side=i==0?first:-first;
                    float sx=-fz*side,sz=fx*side;
                    var corner=new SpatialPoint(Position.X+sx*offset,Position.Z+sz*offset,h);
                    var beyond=new SpatialPoint(corner.X+fx*.55f,corner.Z+fz*.55f,h);
                    if(!around(Position,corner)||!around(corner,beyond))continue;
                    float step=Math.Min(offset,Math.Max(WalkSpeed,speed*.7f)*dt);
                    var next=new SpatialPoint(Position.X+sx*step,Position.Z+sz*step,h);
                    if(!CanDriveTo(next))continue;
                    Position=next;roundSide=side;Rounding=true;return true;
                }
            return false;
        }
        private bool CanDriveTo(SpatialPoint next)=>!next.Equals(Position)&&map.Contains(SurfaceId,next)&&
            world.HasSupport(entity,next)&&Sweep(Position,next);
        private bool TryDriveAxis(float dt,bool alongX,float minimumShare)
        {
            if(Math.Abs(alongX?velocityX:velocityZ)<HorizontalSpeed*minimumShare)return false;
            var next=new SpatialPoint(Position.X+(alongX?velocityX*dt:0),
                Position.Z+(alongX?0:velocityZ*dt),Position.Height);
            if(!CanDriveTo(next))return false;
            Position=next;
            if(alongX)velocityZ=0;else velocityX=0;
            return true;
        }
        public bool TryStart(int linkId)
        {
            if(State!=TraversalState.Grounded||!map.TryLink(linkId,out var link)||link==null||
               link.From!=SurfaceId||Position.Distance(link.Entry)>(link.Kind==TraversalKind.Climb?ClimbEntryRadius:
                   link.Kind==TraversalKind.Drop?DropEntryRadius:DefaultEntryRadius)||
               !world.HasSupport(entity,Position))return false;
            return link.IsStair?StartStair(link):Begin(link);
        }
        // A kicked counterweight carries the body up the rope onto the roof.
        public bool TryRide(TraversalLink pulley)=>State==TraversalState.Grounded&&pulley.From==SurfaceId&&
            Position.Distance(pulley.Entry)<=VerticalPulleys.Reach&&world.HasSupport(entity,Position)&&Begin(pulley);
        // A jump toward a nearby authored ledge grabs it instead of leaping: only explicit climb links, never free-climb.
        public bool TryGrab(float x,float z,bool running=false)
        {
            if(State!=TraversalState.Grounded||!(x>=-1&&x<=1&&z>=-1&&z<=1)||!world.HasSupport(entity,Position))return false;
            float input=(float)Math.Sqrt(x*x+z*z);
            var best=PickClimb(x,z,input,running?RunGrabReach:GrabReach,input<=.2f?GrabStandingReach:float.MaxValue,.5f,
                running?RunLowReach:LowReach)??PickAlongWall(x,z,input);
            return best!=null&&Begin(best);
        }
        // Running straight at an authored climb commits to it without a jump press.
        public bool TryAutoClimb(float x,float z,bool running)
        {
            if(!running||State!=TraversalState.Grounded||!(x>=-1&&x<=1&&z>=-1&&z<=1)||!world.HasSupport(entity,Position))return false;
            float input=(float)Math.Sqrt(x*x+z*z);
            if(input<.7f)return false;
            // Furniture is never mounted by proximity alone: only walls commit by themselves.
            var best=PickClimb(x,z,input,AutoClimbReach,float.MaxValue,.85f,-1)??PickAlongWall(x,z,input);
            return best!=null&&Begin(best);
        }
        private const float WallReach=1f,AlongReach=3f;
        // Pressed against a wall between two holds, the hands find the nearest one
        // and the body moves along to it, so a face is climbed without searching.
        private TraversalLink? PickAlongWall(float x,float z,float input)
        {
            if(clear==null||input<.7f)return null;
            TraversalLink? best=null;float nearest=float.MaxValue;
            foreach(var link in map.LinksFrom(SurfaceId))
            {
                if(link.IsStair||link.Kind!=TraversalKind.Climb||link.WindowId!=0||link.WindowExit||link.Outward==(0f,0f)||
                   Freehand&&link.HasHolds||
                   link.Exit.Height-link.Entry.Height<LowClimbRise||Math.Abs(link.Entry.Height-Position.Height)>.6f)continue;
                var (ox,oz)=link.Outward;
                float dx=Position.X-link.Entry.X,dz=Position.Z-link.Entry.Z;
                float depth=dx*ox+dz*oz,aside=Math.Abs(dz*ox-dx*oz);
                if(-(ox*x+oz*z)/input<.85f||depth<-.35f||depth>WallReach||aside>AlongReach||aside>=nearest||
                   clear(Position,new SpatialPoint(Position.X-ox*(depth+.6f),Position.Z-oz*(depth+.6f),Position.Height))||
                   !clear(Position,link.Entry))continue;
                best=link;nearest=aside;
            }
            return best;
        }
        // Walking off a table, crate or stall hops down; taller edges still need an explicit drop.
        public bool TryStepDown(float x,float z)
        {
            if(State!=TraversalState.Grounded||Position.Height<.25f||!(x>=-1&&x<=1&&z>=-1&&z<=1))return false;
            float input=(float)Math.Sqrt(x*x+z*z);
            if(input<.3f)return false;
            float nx=x/input,nz=z/input;
            var ahead=new SpatialPoint(Position.X+nx*.25f,Position.Z+nz*.25f,Position.Height);
            if(map.Contains(SurfaceId,ahead)&&world.HasSupport(entity,ahead))return false;
            var below=new SpatialPoint(Position.X+nx*1.1f,Position.Z+nz*1.1f,Math.Max(map.Bounds.MinHeight,Position.Height-LowClimbRise));
            bool landing=map.LandingSurfaces(Position,below).Any(s=>s.Height<Position.Height-.2f&&
                map.Contains(s.Id,new SpatialPoint(below.X,below.Z,s.Height))&&
                world.HasSupport(entity,new SpatialPoint(below.X,below.Z,s.Height)));
            if(!landing)return false;
            float speed=Math.Max(WalkSpeed,Math.Min(RunSpeed,HorizontalSpeed))*speedScale;
            jump=new JumpArc(Position,nx,nz,speed,StepDownLaunch);jumpTick=0;
            jumpVelocityX=jump.VelocityX;jumpVelocityZ=jump.VelocityZ;
            lastSurface=SurfaceId;Halt();State=TraversalState.Airborne;SurfaceId=0;return true;
        }
        // A jump toward a wall catches a ledge within arm's reach, so balconies chain.
        private bool TryCatchLedge(float x,float z)
        {
            float input=(float)Math.Sqrt(x*x+z*z);
            if(jumpTick<3||!(input>=.5f&&input<=1.5f))return false;
            TraversalLink? best=null;float nearest=float.MaxValue;
            foreach(var link in map.Catchable)
            {
                float rise=link.Exit.Height-Position.Height;
                if(rise<.3f||rise>CatchRise||Freehand&&link.HasHolds)continue;
                var rim=link.Rim!.Value;
                float dx=rim.X-Position.X,dz=rim.Z-Position.Z,d=(float)Math.Sqrt(dx*dx+dz*dz);
                if(d>CatchReach||d>=nearest||-(link.Outward.X*x+link.Outward.Z*z)/input<.8f||
                   -(dx*link.Outward.X+dz*link.Outward.Z)<-.25f)continue;
                if((allowLink!=null&&!allowLink(link))||(allowSurface!=null&&!allowSurface(lastSurface,link.To)))continue;
                best=link;nearest=d;
            }
            if(best==null)return false;
            var edge=best.Rim!.Value;
            var hold=new TraversalLink(best.Id,best.From,best.To,TraversalKind.Climb,Position,best.Exit,CatchTicks,edge);
            // The sweep must be open before committing, otherwise the jump simply continues.
            if(clear!=null&&!clear(Position,edge))return false;
            SurfaceId=lastSurface;
            if(Begin(hold))return true;
            SurfaceId=0;return false;
        }
        // A stair is a narrow authored walking path. Movement input advances or
        // reverses along it, and every segment still goes through the world sweep.
        // Returns true while the stair owns movement, including when standing still.
        public bool TryDriveStair(float x,float z,bool running)
        {
            if(!(x>=-1&&x<=1&&z>=-1&&z<=1))return false;
            float input=(float)Math.Sqrt(x*x+z*z);
            if(input>1){x/=input;z/=input;input=1;}
            if(!walkingStair)
            {
                if(State!=TraversalState.Grounded||input<.3f)return false;
                TraversalLink? best=null;float nearest=float.MaxValue;
                foreach(var link in map.LinksFrom(SurfaceId))
                {
                    if(!link.IsStair||Math.Abs(Position.Height-link.Entry.Height)>.01f)continue;
                    var first=link.PathFrom(link.Entry).Skip(2).First();
                    float dx=first.X-link.Entry.X,dz=first.Z-link.Entry.Z;
                    float length=(float)Math.Sqrt(dx*dx+dz*dz);
                    if(length<.01f||(dx*x+dz*z)/(length*input)<.7f)continue;
                    float px=Position.X-link.Entry.X,pz=Position.Z-link.Entry.Z;
                    float along=(px*dx+pz*dz)/length,across=Math.Abs(px*dz-pz*dx)/length;
                    float width=link.SolidHalfWidth>0?link.SolidHalfWidth:StairTraffic.SideOffset;
                    if(along<-.22f||along>Math.Min(.2f,length*.5f)||across>width)continue;
                    float distance=Position.Distance(link.Entry);
                    if(distance>=nearest)continue;
                    best=link;nearest=distance;
                }
                if(best==null)return false;
                // At a solid flight's edge, step inward before taking the first
                // riser. Keep the correction bounded and collision swept.
                if(best.SolidHalfWidth>0)
                {
                    var first=best.PathFrom(best.Entry).Skip(2).First();
                    float dx=first.X-best.Entry.X,dz=first.Z-best.Entry.Z;
                    float length=(float)Math.Sqrt(dx*dx+dz*dz);
                    float nx=-dz/length,nz=dx/length;
                    float offset=(Position.X-best.Entry.X)*nx+(Position.Z-best.Entry.Z)*nz;
                    float safe=Math.Min(StairTraffic.SideOffset,best.SolidHalfWidth-SpatialBlockoutWorld.Radius);
                    if(Math.Abs(offset)>safe)
                    {
                        // Reach the foot first. The vestibule screen can still
                        // obstruct a sideways correction just before the entry.
                        float along=((Position.X-best.Entry.X)*dx+(Position.Z-best.Entry.Z)*dz)/length;
                        if(along<0)return false;
                        float step=(running?RunSpeed:WalkSpeed)/AuthoritativeArena.TickRate;
                        float amount=Math.Min(1,(Math.Abs(offset)-safe+.01f)/step);
                        TryWalk(-Math.Sign(offset)*nx*amount,-Math.Sign(offset)*nz*amount,running);
                        Halt();return true;
                    }
                }
                if(!StartStair(best))return false;
            }
            if(State!=TraversalState.Traversing)return false;
            int segment=1;
            while(segment<path.Length-1&&stairDistance>cumulative[segment]+.00001f)segment++;
            float Along(int i)
            {
                float len=cumulative[i]-cumulative[i-1];
                return len<.00001f?0:((path[i].X-path[i-1].X)*x+(path[i].Z-path[i-1].Z)*z)/len;
            }
            float direction=Along(segment);
            if(segment<path.Length-1&&Math.Abs(stairDistance-cumulative[segment])<.00001f)
            {
                float next=Along(segment+1);
                if(next>Math.Abs(Math.Min(0,direction)))direction=next;
            }
            else if(segment>1&&Math.Abs(stairDistance-cumulative[segment-1])<.00001f)
            {
                float prev=Along(segment-1);
                if(-prev>Math.Abs(Math.Max(0,direction)))direction=prev;
            }
            float target=direction*(running?RunSpeed:WalkSpeed)*speedScale;
            float dt=1f/AuthoritativeArena.TickRate;
            float limit=(Math.Abs(target)>Math.Abs(stairSpeed)?Acceleration:Deceleration)*dt;
            stairSpeed+=Math.Max(-limit,Math.Min(limit,target-stairSpeed));
            if(Math.Abs(stairSpeed)<.001f){stairSpeed=0;return true;}
            float total=cumulative[cumulative.Length-1];
            float end=Math.Max(0,Math.Min(total,stairDistance+stairSpeed*dt));
            bool forward=end>stairDistance;
            while(Math.Abs(end-stairDistance)>.000001f)
            {
                int i=1;
                if(forward)while(i<path.Length-1&&stairDistance>=cumulative[i]-.000001f)i++;
                else while(i<path.Length-1&&stairDistance>cumulative[i]+.000001f)i++;
                float at=forward?Math.Min(end,cumulative[i]):Math.Max(end,cumulative[i-1]);
                float span=cumulative[i]-cumulative[i-1];
                if(span<.000001f){stairSpeed=0;return true;}
                var center=path[i-1].Toward(path[i],(at-cumulative[i-1])/span);
                var next=new SpatialPoint(center.X+stairSideX*stairOffset,center.Z+stairSideZ*stairOffset,center.Height);
                bool finished=at>=total-.000001f||at<=.000001f;
                int surface=forward?destination:stairOrigin;
                // Access may have changed since the stair was entered.
                if(finished&&allowSurface!=null&&!allowSurface(lastSurface,surface))
                {
                    State=TraversalState.Interrupted;SurfaceId=0;walkingStair=false;stairLink=null;
                    Halt();return true;
                }
                if(!map.Bounds.Contains(next)||(finished&&(!map.Contains(surface,next)||!world.HasSupport(entity,next)))||
                   !Sweep(Position,next)){stairSpeed=0;return true;}
                Position=next;stairDistance=at;
                if(finished)
                {
                    SurfaceId=surface;State=TraversalState.Grounded;walkingStair=false;stairLink=null;stairOffset=0;Halt();return true;
                }
            }
            return true;
        }
        private bool StartStair(TraversalLink link)
        {
            if(allowLink!=null&&!allowLink(link))return false;
            lastSurface=SurfaceId;
            float dx=link.Exit.X-link.Entry.X,dz=link.Exit.Z-link.Entry.Z,len=(float)Math.Sqrt(dx*dx+dz*dz);
            if(len<.01f)return false;
            int sign=link.Exit.Height>link.Entry.Height?1:-1;
            stairSideX=-dz/len*sign;stairSideZ=dx/len*sign;
            float offset=(Position.X-link.Entry.X)*stairSideX+(Position.Z-link.Entry.Z)*stairSideZ;
            float limit=link.SolidHalfWidth>0?Math.Min(StairTraffic.SideOffset,link.SolidHalfWidth-SpatialBlockoutWorld.Radius):StairTraffic.SideOffset;
            if(Math.Abs(offset)>limit+.001f)return false;
            var center=new SpatialPoint(Position.X-stairSideX*offset,Position.Z-stairSideZ*offset,Position.Height);
            var points=new List<SpatialPoint>{center};
            foreach(var p in link.PathFrom(link.Entry).Skip(2))
                if(!p.Equals(points[points.Count-1]))points.Add(p);
            var lengths=new float[points.Count];
            for(int i=1;i<points.Count;i++)
            {
                float x=points[i].X-points[i-1].X,z=points[i].Z-points[i-1].Z;
                lengths[i]=lengths[i-1]+(float)Math.Sqrt(x*x+z*z);
            }
            if(lengths.Length<2||lengths[lengths.Length-1]<.01f)return false;
            path=points.ToArray();cumulative=lengths;stairOrigin=SurfaceId;destination=link.To;stairDistance=0;
            stairOffset=offset;stairLink=link;
            float firstLength=cumulative[1];
            stairSpeed=firstLength>.001f?Math.Max(0,Math.Min(RunSpeed*speedScale,
                ((path[1].X-center.X)*velocityX+(path[1].Z-center.Z)*velocityZ)/firstLength)):0;
            walkingStair=true;State=TraversalState.Traversing;Halt();return true;
        }
        // Walking into a doorway or a bridge mouth crosses it without pressing the traverse key.
        public bool TryAutoDoor(float x,float z)
        {
            if(State!=TraversalState.Grounded||!(x>=-1&&x<=1&&z>=-1&&z<=1)||!world.HasSupport(entity,Position))return false;
            float input=(float)Math.Sqrt(x*x+z*z);
            if(input<.3f)return false;
            TraversalLink? best=null;float bestDistance=float.MaxValue;
            foreach(var link in map.LinksFrom(SurfaceId))
            {
                if(link.Kind!=TraversalKind.Door||link.IsWalkway||Math.Abs(link.Entry.Height-Position.Height)>.3f)continue;
                float ex=link.Entry.X-Position.X,ez=link.Entry.Z-Position.Z,d=(float)Math.Sqrt(ex*ex+ez*ez);
                // Approach the sill directly before moving sideways to its balcony.
                var aim=link.WindowExit&&link.WindowHang.HasValue?link.WindowHang.Value:link.Exit;
                float dx=aim.X-link.Entry.X,dz=aim.Z-link.Entry.Z,length=(float)Math.Sqrt(dx*dx+dz*dz);
                float reach=link.DoorApproachReach>0?link.DoorApproachReach:AutoDoorReach;
                if(d>reach||length<.1f||(dx*x+dz*z)/(length*input)<.7f)continue;
                if(d<bestDistance){best=link;bestDistance=d;}
            }
            return best!=null&&Begin(best);
        }
        // Magnetism: among reachable climbs ahead of the input, prefer the best aligned one, then the nearest.
        private TraversalLink? PickClimb(float x,float z,float input,float reach,float standingReach,float minAlignment,float lowReach)
        {
            TraversalLink? best=null;float bestScore=float.MaxValue;
            foreach(var link in map.LinksFrom(SurfaceId))
            {
                if(link.IsStair||link.Kind!=TraversalKind.Climb||link.Exit.Height-link.Entry.Height<.25f||
                   Freehand&&link.HasHolds||Math.Abs(link.Entry.Height-Position.Height)>.6f)continue;
                float dx=link.Entry.X-Position.X,dz=link.Entry.Z-Position.Z,d=(float)Math.Sqrt(dx*dx+dz*dz);
                if(d>reach||d>standingReach)continue;
                bool low=link.Exit.Height-link.Entry.Height<LowClimbRise;
                if(low&&(d>lowReach||input<=.2f))continue;
                float required=low?Math.Max(minAlignment,.82f):minAlignment;
                float alignment=1;
                if(input>.2f)
                {
                    // At the anchor the vector to Entry is undefined. The wall normal,
                    // or the side of the furniture, still tells inward from lateral input.
                    float nx=link.Outward.X,nz=link.Outward.Z;
                    if(nx==0&&nz==0){nx=link.Entry.X-link.Exit.X;nz=link.Entry.Z-link.Exit.Z;}
                    float normal=(float)Math.Sqrt(nx*nx+nz*nz);
                    float inward=normal>.05f?-(nx*x+nz*z)/(normal*input):1;
                    if(inward<required)continue;
                    if(d>.5f){alignment=(dx*x+dz*z)/(d*input);if(alignment<required)continue;}
                }
                float score=d*(2-alignment);
                if(score<bestScore){best=link;bestScore=score;}
            }
            return best;
        }
        // Hold the outside sill until the player jumps onto the balcony or releases.
        public bool WaitAtWindow(bool jump)
        {
            if(!HangingAtWindow||windowContinued)return false;
            if(jump){windowContinued=true;return false;}
            return true;
        }
        // Release is an explicit action. Directional movement never drops a grip.
        public bool TryReleaseGrip()
        {
            if(State==TraversalState.Hanging)return TryLetGoOfEdge();
            if(HangingAtWindow&&!windowContinued)
            {
                State=TraversalState.Interrupted;SurfaceId=0;fallVelocity=0;Halt();return true;
            }
            if(walkingStair||State!=TraversalState.Traversing||activeKind!=TraversalKind.Climb||progress<4||progress>duration-4||
               activeExit.Height-activeEntry.Height<.25f)return false;
            State=TraversalState.Interrupted;SurfaceId=0;fallVelocity=5f;Halt();return true;
        }
        private bool Begin(TraversalLink link)
        {
            if(allowLink!=null&&!allowLink(link))return false;
            lastSurface=SurfaceId;
            var raw=link.PathFrom(Position);
            var unique=new List<SpatialPoint>{raw[0]};
            for(int i=1;i<raw.Length;i++)if(!raw[i].Equals(unique[unique.Count-1]))unique.Add(raw[i]);
            var points=unique.ToArray();
            var lengths=new float[points.Length];
            for(int i=1;i<points.Length;i++)lengths[i]=lengths[i-1]+points[i-1].Distance(points[i]);
            // A long run-up to the wall costs extra time so the body never exceeds the speed bound.
            float approach=Position.Distance(link.Entry);
            int ticks=link.DurationTicks+(int)Math.Ceiling(Math.Max(0,approach-1.5f)*AuthoritativeArena.TickRate/6f);
            // Authored paths are finite and bounded; no unreasonably fast/long traversal.
            if(!(lengths[lengths.Length-1]>.05f&&lengths[lengths.Length-1]<=30&&
                 lengths[lengths.Length-1]*AuthoritativeArena.TickRate/ticks<=10))return false;
            // Climb acceleration and the final mantle use a bounded trapezoidal
            // velocity profile. Extend short durations when needed to retain the
            // same 10 m/s path-speed ceiling.
            if(link.Kind==TraversalKind.Climb)
            {
                ticks=Math.Max(ticks,(int)Math.Ceiling(lengths[lengths.Length-1]*AuthoritativeArena.TickRate/(10f*(1f-ClimbRamp))));
                if(ticks>300)return false;
            }
            climbEntryRatio=0;
            if(link.Kind==TraversalKind.Climb)
            {
                // Project the run-up onto the first path segment. A sideways or
                // opposing approach must retain the stationary climb profile.
                float first=lengths[1];
                float forward=Math.Max(0,((points[1].X-points[0].X)*velocityX+
                    (points[1].Z-points[0].Z)*velocityZ)/first);
                float mean=lengths[lengths.Length-1]*AuthoritativeArena.TickRate/ticks;
                // Solve for the initial fraction of peak speed in the ramp
                // profile. The existing duration bound still limits the peak.
                float denominator=mean-forward*ClimbRamp*.5f;
                climbEntryRatio=forward<=0?0:denominator<=0?1:
                    Math.Max(0,Math.Min(1,forward*(1-ClimbRamp)/denominator));
            }
            path=points;cumulative=lengths;progress=0;duration=ticks;destination=link.To;
            activeKind=link.Kind;activeEntry=link.Entry;activeExit=link.Exit;activeOutward=link.Outward;
            activeWindowExit=link.WindowExit;windowContinued=false;windowHoldTick=0;activeWalkway=link.IsWalkway;
            if(activeWindowExit&&link.WindowHang.HasValue)
            {
                int index=Array.FindIndex(points,p=>p.Equals(link.WindowHang.Value));
                if(index>0&&lengths[lengths.Length-1]>0)
                    windowHoldTick=(int)Math.Ceiling(ticks*lengths[index]/lengths[lengths.Length-1]);
            }
            ForgetEdge();Halt();arrived=false;State=TraversalState.Traversing;return true;
        }
        private const float AirAcceleration=8f;
        // Steer the horizontal velocity by a bounded amount per simulation tick.
        // The carried load limits the target speed in the air as well as on land.
        private void SteerAir(float x,float z,bool running)
        {
            if(!(x>=-1&&x<=1&&z>=-1&&z<=1))return;
            float length=(float)Math.Sqrt(x*x+z*z);
            if(length<=.02f)return; // Neutral input preserves momentum.
            if(length>1){x/=length;z/=length;}
            float speed=(running?RunSpeed:WalkSpeed)*speedScale;
            float dx=x*speed-jumpVelocityX,dz=z*speed-jumpVelocityZ;
            float delta=(float)Math.Sqrt(dx*dx+dz*dz),limit=AirAcceleration/AuthoritativeArena.TickRate;
            if(delta<=limit){jumpVelocityX+=dx;jumpVelocityZ+=dz;}
            else{jumpVelocityX+=dx/delta*limit;jumpVelocityZ+=dz/delta*limit;}
        }
        public bool TryJump(float x,float z,bool running)
        {
            if((State!=TraversalState.Grounded&&!walkingStair)||!(x>=-1&&x<=1&&z>=-1&&z<=1)||
               !world.HasSupport(entity,Position))return false;
            if(walkingStair)
            {
                int segment=1;
                while(segment<path.Length-1&&stairDistance>cumulative[segment]+.00001f)segment++;
                float len=cumulative[segment]-cumulative[segment-1];
                if(len>.00001f)
                {
                    velocityX=(path[segment].X-path[segment-1].X)*stairSpeed/len;
                    velocityZ=(path[segment].Z-path[segment-1].Z)*stairSpeed/len;
                }
                SurfaceId=stairOrigin;walkingStair=false;stairLink=null;
            }
            jump=new JumpArc(Position,x,z,(running?RunSpeed:WalkSpeed)*speedScale);jumpTick=0;ForgetEdge();
            if(HorizontalSpeed>.02f)
            {
                // Inherit the run-up. A new direction can only steer it gradually.
                jumpVelocityX=velocityX;jumpVelocityZ=velocityZ;
                float speed=HorizontalSpeed,limit=RunSpeed*speedScale;
                if(speed>limit){jumpVelocityX*=limit/speed;jumpVelocityZ*=limit/speed;}
                SteerAir(x,z,running);
            }
            else
            {
                // A standing jump retains the directional launch impulse.
                jumpVelocityX=jump.VelocityX;jumpVelocityZ=jump.VelocityZ;
            }
            lastSurface=SurfaceId;Halt();State=TraversalState.Airborne;SurfaceId=0;return true;
        }
        // Air input changes horizontal velocity gradually. Releasing input keeps
        // momentum, while the ballistic height and every sweep remain server-owned.
        public TraversalState StepAirborne(float x,float z,bool running,bool catchLedges=true)
        {
            if(State!=TraversalState.Airborne)return State;
            if(plungeTicks>0){StepPlunge();return State;}
            SteerAir(x,z,running);
            if(catchLedges&&x>=-1&&x<=1&&z>=-1&&z<=1&&TryCatchLedge(x,z))return State;
            if(catchLedges&&TryCatchEdge(x,z))return State;
            return StepJump();
        }
        // A jump may touch down between the ends of a flight. Join its
        // existing walking path at the contact point, preserving horizontal speed.
        // A fall may touch down beside the walking lane and settles into it.
        private bool LandOnStair(TraversalLink link,SpatialPoint landing,bool fallen=false)
        {
            if((allowLink!=null&&!allowLink(link))||
               (allowSurface!=null&&!allowSurface(lastSurface,link.To))||
               !world.HasSupport(entity,landing))return false;
            var points=new List<SpatialPoint>{link.Entry};
            foreach(var p in link.PathFrom(link.Entry).Skip(2))
                if(!p.Equals(points[points.Count-1]))points.Add(p);
            var lengths=new float[points.Count];
            int contact=-1;float distance=0,offset=0,nx=0,nz=0,speed=0;
            for(int i=1;i<points.Count;i++)
            {
                var a=points[i-1];var b=points[i];
                float dx=b.X-a.X,dz=b.Z-a.Z,len=(float)Math.Sqrt(dx*dx+dz*dz);
                lengths[i]=lengths[i-1]+len;
                if(len<.00001f||b.Height<=a.Height)continue;
                float t=((landing.X-a.X)*dx+(landing.Z-a.Z)*dz)/(len*len);
                if(t<-.001f||t>1.001f||Math.Abs(landing.Height-(a.Height+(b.Height-a.Height)*t))>.02f)continue;
                float side=(-(landing.X-a.X)*dz+(landing.Z-a.Z)*dx)/len;
                float usable=link.SolidHalfWidth-SpatialBlockoutWorld.Radius,limit=Math.Min(StairTraffic.SideOffset,usable);
                if(Math.Abs(side)>(fallen?usable:limit)+.001f)continue;
                contact=i;distance=lengths[i-1]+len*Math.Max(0,Math.Min(1,t));
                offset=side;nx=-dz/len;nz=dx/len;
                speed=(jumpVelocityX*dx+jumpVelocityZ*dz)/len;
            }
            if(contact<0)return false;
            if(fallen)
            {
                float limit=Math.Min(StairTraffic.SideOffset,link.SolidHalfWidth-SpatialBlockoutWorld.Radius);
                float lane=Math.Max(-limit,Math.Min(limit,offset));
                landing=new SpatialPoint(landing.X+nx*(lane-offset),landing.Z+nz*(lane-offset),landing.Height);
                offset=lane;
                if(!world.HasSupport(entity,landing))return false;
            }
            if(!Sweep(Position,landing))return false;
            Position=landing;path=points.ToArray();cumulative=lengths;
            stairOrigin=link.From;destination=link.To;stairLink=link;stairDistance=distance;
            stairOffset=offset;stairSideX=nx;stairSideZ=nz;stairSpeed=speed;
            walkingStair=true;SurfaceId=0;State=TraversalState.Traversing;return true;
        }
        private TraversalState StepJump()
        {
            var height=jump.AtTick(++jumpTick).Height;
            float dt=1f/AuthoritativeArena.TickRate;
            var next=new SpatialPoint(Position.X+jumpVelocityX*dt,Position.Z+jumpVelocityZ*dt,height);
            // The tread plane can rise faster than the body even during
            // ascent. Test relative motion before testing flat landing levels.
            foreach(var (link,landing) in map.StairLandings(Position,next))
                if(LandOnStair(link,landing))return State;
            if(next.Height<=Position.Height)
            {
                foreach(var surface in map.LandingSurfaces(Position,next))
                {
                    float change=next.Height-Position.Height;
                    float t=change==0?0:Math.Max(0,Math.Min(1,(surface.Height-Position.Height)/change));
                    var at=Position.Toward(next,t);
                    var landing=new SpatialPoint(at.X,at.Z,surface.Height);
                    if(!map.Contains(surface.Id,landing)||!world.HasSupport(entity,landing)||
                       (allowSurface!=null&&!allowSurface(lastSurface,surface.Id)))continue;
                    if(!Sweep(Position,landing)){State=TraversalState.Interrupted;return State;}
                    Position=landing;SurfaceId=lastSurface=surface.Id;
                    // Continue the flight velocity on the ground instead of restarting from rest.
                    velocityX=jumpVelocityX;velocityZ=jumpVelocityZ;
                    State=TraversalState.Grounded;return State;
                }
            }
            if(jumpTick>=90||!map.Bounds.Contains(next)||!Sweep(Position,next))
            {State=TraversalState.Interrupted;return State;}
            Position=next;return State;
        }
        private const float ClimbRamp=.18f;
        private static float ClimbProgress(float t,float initial)
        {
            // Integrate a linear speed ramp, a plateau and a final deceleration.
            // Normalize by the area so the endpoint stays exactly on the link.
            float area=1-ClimbRamp+initial*ClimbRamp*.5f;
            if(t<ClimbRamp)return (initial*t+(1-initial)*t*t/(2*ClimbRamp))/area;
            if(t>1-ClimbRamp)
            {float remaining=1-t;return 1-remaining*remaining/(2*ClimbRamp*area);}
            return ((t-ClimbRamp)+ClimbRamp*(1+initial)*.5f)/area;
        }
        public TraversalState Step()
        {
            if(State==TraversalState.Hanging){if(edgeMove.Length>0)StepEdgeMove();return State;}
            if(State==TraversalState.Airborne)
            {
                if(plungeTicks==0)return StepJump();
                StepPlunge();return State;
            }
            if(walkingStair&&State==TraversalState.Traversing)
            {
                // Autonomous traversal follows the current segment at each
                // landing, including the lateral approach to a central stair.
                int segment=1;
                while(segment<path.Length-1&&stairDistance>=cumulative[segment]-.000001f)segment++;
                float dx=path[segment].X-path[segment-1].X,dz=path[segment].Z-path[segment-1].Z;
                float length=(float)Math.Sqrt(dx*dx+dz*dz);
                if(length>.01f)TryDriveStair(dx/length,dz/length,false);
                return State;
            }
            if(State!=TraversalState.Traversing)return State;
            // A temporary invitation can expire during an authored traversal.
            if(progress+1==duration&&allowSurface!=null&&!allowSurface(lastSurface,destination))
            {
                State=TraversalState.Interrupted;SurfaceId=0;return State;
            }
            float start=(float)progress/duration,end=(float)(progress+1)/duration;
            if(activeKind==TraversalKind.Climb){start=ClimbProgress(start,climbEntryRatio);end=ClimbProgress(end,climbEntryRatio);}
            float from=cumulative[cumulative.Length-1]*start;
            float to=cumulative[cumulative.Length-1]*end;
            // Do not skip corners when a tick crosses multiple authored segments.
            for(int i=1;i<path.Length;i++)
            {
                if(cumulative[i]<=from||cumulative[i]==cumulative[i-1])continue;
                float t=Math.Min(to,cumulative[i]);
                if(t<=from)break;
                var next=progress+1==duration&&i==path.Length-1?path[i]:
                    path[i-1].Toward(path[i],(t-cumulative[i-1])/(cumulative[i]-cumulative[i-1]));
                if(!map.Bounds.Contains(next)||(progress+1==duration&&i==path.Length-1&&
                   (!map.Contains(destination,next)||!world.HasSupport(entity,next)))||!Sweep(Position,next))
                {State=TraversalState.Interrupted;SurfaceId=0;return State;}
                Position=next;from=t;
                if(t>=to)break;
            }
            progress++;
            if(progress==duration){SurfaceId=lastSurface=destination;State=TraversalState.Grounded;ArriveAlongPath();}
            return State;
        }
        // Recover an interrupted jump or link without moving horizontally or teleporting.
        public bool TryRecoverFall()
        {
            if(State!=TraversalState.Interrupted)return false;
            foreach(var surface in map.LandingSurfaces(Position,Position))
                if(TryRecover(surface.Id)){fallVelocity=0;return true;}
            fallVelocity=Math.Min(10f,fallVelocity+9.81f/AuthoritativeArena.TickRate);
            var next=new SpatialPoint(Position.X,Position.Z,Math.Max(map.Bounds.MinHeight,Position.Height-fallVelocity/AuthoritativeArena.TickRate));
            // Falling onto a flight ends on its treads, with no momentum along them.
            jumpVelocityX=jumpVelocityZ=0;
            foreach(var (link,tread) in map.StairLandings(Position,next))
                if(LandOnStair(link,tread,true)){fallVelocity=0;return true;}
            foreach(var surface in map.LandingSurfaces(Position,next))
            {
                var landing=new SpatialPoint(Position.X,Position.Z,surface.Height);
                if(!map.Contains(surface.Id,landing)||!world.HasSupport(entity,landing)||
                       (allowSurface!=null&&!allowSurface(lastSurface,surface.Id)))continue;
                if(!Sweep(Position,landing)){fallVelocity=0;return TryNudgeClear();}
                Position=landing;SurfaceId=lastSurface=surface.Id;State=TraversalState.Grounded;fallVelocity=0;return true;
            }
            if(next.Equals(Position)||!Sweep(Position,next)){fallVelocity=0;return TryNudgeClear();}
            Position=next;fallNudgeDirection=-1;return true;
        }
        private const int StuckAfter=12;
        private float stuckHeight;
        private int stuckTicks;
        private static readonly (float X,float Z)[] NudgeDirections={(1,0),(-1,0),(0,1),(0,-1),(.7071f,.7071f),(-.7071f,.7071f),(.7071f,-.7071f),(-.7071f,-.7071f)};
        // A body resting over a solid that has no walk surface slides off it instead of hanging forever.
        private bool TryNudgeClear()
        {
            // A body that stopped losing height is going nowhere by sliding flat.
            if(Position.Height>stuckHeight+.05f||Position.Height<stuckHeight-1.5f){stuckHeight=Position.Height;stuckTicks=0;}
            else if(++stuckTicks>StuckAfter&&(TryLeaveRim()||TryStepDownhill()||TryScrambleOut()))return true;
            // Keep the chosen direction until it is blocked. Restarting at
            // +X every tick oscillates on furniture beside a wall.
            for(int attempt=0;attempt<NudgeDirections.Length;attempt++)
            {
                int index=fallNudgeDirection<0?attempt:(fallNudgeDirection+attempt)%NudgeDirections.Length;
                var (x,z)=NudgeDirections[index];
                var next=new SpatialPoint(Position.X+x*.2f,Position.Z+z*.2f,Position.Height);
                if(!map.Bounds.Contains(next)||!Sweep(Position,next))continue;
                Position=next;fallNudgeDirection=index;return true;
            }
            return false;
        }
        // Off a sloped cover, such as the top of a stairwell, the way out is downhill,
        // sometimes by less than a whole nudge under an overhang.
        private bool TryStepDownhill()
        {
            foreach(float step in new[]{.2f,.1f,.05f})
                foreach(var (x,z) in NudgeDirections)
                {
                    var down=new SpatialPoint(Position.X+x*step,Position.Z+z*step,Position.Height-step*.5f);
                    if(!map.Bounds.Contains(down)||!Sweep(Position,down))continue;
                    Position=down;fallNudgeDirection=-1;return true;
                }
            return false;
        }
        // A stairwell opening is a pit once a body is on the cover inside it: scramble
        // back onto the floor around it.
        private bool TryScrambleOut()
        {
            var above=new SpatialPoint(Position.X,Position.Z,Position.Height+1f);
            var floors=map.LandingSurfaces(above,Position).Where(s=>s.Height>=Position.Height+.05f&&
                (allowSurface==null||allowSurface(lastSurface,s.Id))).ToArray();
            // The walk surface runs across the opening, so look for where it is solid again.
            WalkSurface? nearest=null;SpatialPoint over=default;
            for(float reach=.2f;nearest==null&&reach<1.55f;reach+=.1f)
                foreach(var (x,z) in NudgeDirections)
                {
                    foreach(var surface in floors)
                    {
                        var at=new SpatialPoint(Position.X+x*reach,Position.Z+z*reach,surface.Height);
                        if(!map.Contains(surface.Id,at)||!world.HasSupport(entity,at))continue;
                        nearest=surface;over=at;break;
                    }
                    if(nearest!=null)break;
                }
            if(nearest==null)return false;
            var up=new SpatialPoint(Position.X,Position.Z,nearest.Value.Height);
            path=new[]{Position,up,over};
            cumulative=new float[path.Length];
            for(int i=1;i<path.Length;i++)cumulative[i]=cumulative[i-1]+path[i-1].Distance(path[i]);
            progress=0;duration=15;destination=nearest.Value.Id;climbEntryRatio=0;
            activeKind=TraversalKind.Climb;activeEntry=Position;activeExit=over;activeOutward=default;
            activeWindowExit=windowContinued=activeWalkway=false;windowHoldTick=0;
            fallVelocity=0;stuckTicks=0;ForgetEdge();Halt();State=TraversalState.Traversing;return true;
        }
        // Solids reach past their walk surface. A body resting on that rim steps back
        // onto the surface when it is barely off it, and pushes away otherwise.
        private bool TryLeaveRim()
        {
            var below=new SpatialPoint(Position.X,Position.Z,Position.Height-.35f);
            WalkSurface? nearest=null;float least=.95f,nx=0,nz=0;
            foreach(var surface in map.LandingSurfaces(Position,below))
            {
                float x=Math.Max(surface.MinX,Math.Min(surface.MaxX,Position.X)),z=Math.Max(surface.MinZ,Math.Min(surface.MaxZ,Position.Z));
                float away=new SpatialPoint(x,z,0).Distance(new SpatialPoint(Position.X,Position.Z,0));
                if(away<=.0001f||away>=least)continue;
                nearest=surface;least=away;nx=x;nz=z;
            }
            if(nearest==null)return false;
            var next=new SpatialPoint(nx,nz,nearest.Value.Height);
            // Stepping back is only worth it where the surface would hold the body.
            if(least>.45f||!world.HasSupport(entity,next))
                next=new SpatialPoint(Position.X+(Position.X-nx)/least*.2f,Position.Z+(Position.Z-nz)/least*.2f,Position.Height);
            if(!map.Bounds.Contains(next)||!Sweep(Position,next))return false;
            Position=next;fallNudgeDirection=-1;return true;
        }
        // No teleport on interruption. Engine must establish support at the actual position.
        public bool TryRecover(int surface)
        {
            if(State!=TraversalState.Interrupted||!map.Contains(surface,Position)||!world.HasSupport(entity,Position)||
               (allowSurface!=null&&!allowSurface(lastSurface,surface)))return false;
            SurfaceId=lastSurface=surface;State=TraversalState.Grounded;fallVelocity=0;return true;
        }
    }
}
