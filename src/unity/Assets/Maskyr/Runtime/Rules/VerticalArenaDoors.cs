#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Who opens and shuts the leaves. A person chooses whether to shut behind them; townsfolk always do.
    public sealed partial class VerticalPracticeArena
    {
        // How far a hand reaches a door, and how far past it somebody passing through comes to rest.
        private const float DoorReach=1.6f,DoorPast=.85f,LidEdge=.42f;
        private const int PassLimit=120,ShutDelay=10;
        // Townsfolk reach out this long before they would walk into a leaf.
        private const float DoorAhead=.6f;
        private readonly VerticalDoorState doors;
        private readonly VerticalDoorWorld leaves;
        // Hatches opened to go through: who is going, from which side, and until when it is remembered.
        private readonly Dictionary<int,(int Body,bool Below,int Until)> hatchPasses=new();
        public int[] OpenDoors()=>doors.OpenIds();
        // In the evening some doors are locked: they open only from inside.
        private bool Evening=>Tick>=VerticalCityProgram.EveningTick;
        private bool Locked(VerticalDoor door)=>Evening&&door.LocksAtNight;
        private bool StandsOpen(VerticalDoor door)=>door.StandsOpen&&!Locked(door);
        // Doors to be shut for the night as soon as their doorway is clear.
        private readonly HashSet<int> closing=new();
        private void CloseForTheNight()
        {
            foreach(var door in doors.All)if(door.LocksAtNight)closing.Add(door.Id);
            ShutWindowsForTheNight();
        }
        // Doors somebody of the town has used, and when they were last in the way.
        private readonly Dictionary<int,int> shutting=new();
        // Computer opponents use doors as the townsfolk do.
        private bool OfTheTown(Body b)=>b.Slot==0||trainingBots.ContainsKey(b.Slot);
        private static bool InDoorway(VerticalDoor door,SpatialPoint p)=>door.IsHatch?
            p.Height>door.Top-3.2f&&p.Height<door.Top+.8f&&door.Aside(p)<LidEdge:
            Math.Abs(p.Height-door.Floor)<1&&Math.Abs(door.Outward(p))<.75f&&Math.Abs(door.Along(p))<door.Width/2+.45f;
        private bool MayOpen(VerticalDoor door,Body by)=>door.IsHatch?
            !bodies.Values.Any(b=>Live(b)&&b.Motion.State==TraversalState.Grounded&&leaves.Leans(b.Id,b.Motion.Position)):
            !Locked(door)||door.Outward(by.Motion.Position)<0;
        private bool Vacant(VerticalDoor door)
        {
            var leaf=door.Leaf;
            return !bodies.Values.Any(b=>Live(b)&&SpatialBlockoutWorld.Segment(b.Motion.Position,b.Motion.Position,leaf,
                SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height));
        }
        private void DoorPushed(int entity,int id)
        {
            if(!bodies.TryGetValue(entity,out var b)||!OfTheTown(b)||!MayOpen(doors[id],b))return;
            doors.Set(id,true);shutting[id]=Tick;
        }
        private void DoorStep()
        {
            foreach(var door in doors.All)
            {
                bool inUse=false,town=false;
                foreach(var b in bodies.Values)
                {
                    if(!Live(b))continue;
                    var p=b.Motion.Position;
                    if(Math.Abs(p.Height-door.Floor)>4||Math.Abs(p.X-door.X)+Math.Abs(p.Z-door.Z)>6)continue;
                    bool own=OfTheTown(b);
                    // A hatch lies flat: nobody walks into it from the side.
                    if(own&&!door.IsHatch&&MayOpen(door,b)&&b.VelocityX*b.VelocityX+b.VelocityZ*b.VelocityZ>.2f&&SpatialBlockoutWorld.Segment(p,
                        new SpatialPoint(p.X+b.VelocityX*DoorAhead,p.Z+b.VelocityZ*DoorAhead,p.Height),door.Leaf,
                        SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height))
                    {doors.Set(door.Id,true);inUse=town=true;}
                    else if(InDoorway(door,p)){inUse=true;town|=own;}
                }
                if(town)shutting[door.Id]=Tick;
                else if(!shutting.TryGetValue(door.Id,out int last))continue;
                else if(inUse)shutting[door.Id]=Tick;
                else if(Tick-last>=ShutDelay)
                {
                    if(!StandsOpen(door)&&!Vacant(door))continue;
                    shutting.Remove(door.Id);
                    if(!StandsOpen(door))doors.Set(door.Id,false);
                }
            }
            foreach(int id in closing.ToArray())
            {
                if(doors.IsOpen(id)&&!Vacant(doors[id]))continue;
                doors.Set(id,false);closing.Remove(id);shutting.Remove(id);
            }
            foreach(var pass in hatchPasses.ToArray())
            {
                var hatch=doors[pass.Key];
                if(!bodies.TryGetValue(pass.Value.Body,out var b)||!Live(b)||Tick>pass.Value.Until){hatchPasses.Remove(pass.Key);continue;}
                var p=b.Motion.Position;
                // Through: up on the roof and off the lid, or well down the stair.
                if(pass.Value.Below?p.Height<hatch.Top-.05f||hatch.Aside(p)<LidEdge:
                    p.Height>hatch.Top-2.4f)continue;
                hatchPasses.Remove(pass.Key);shutting[pass.Key]=Tick;
            }
        }
        // The hatch a hand reaches: from beside it on the roof or from the stair beneath.
        private VerticalDoor? HatchAtHand(Body b)
        {
            var p=b.Motion.Position;
            foreach(var door in doors.All)
                if(door.IsHatch&&p.Height>door.Top-2.8f&&p.Height<door.Top+.3f&&door.Aside(p)<=1.1f)return door;
            return null;
        }
        private bool TryHatch(Body b,bool shutBehind)
        {
            if(HatchAtHand(b) is not {} hatch)return false;
            if(doors.IsOpen(hatch.Id)&&!shutBehind)
            {
                if(Vacant(hatch))doors.Set(hatch.Id,false);
            }
            else if(!doors.IsOpen(hatch.Id)&&!MayOpen(hatch,b))return true;
            else
            {
                doors.Set(hatch.Id,true);
                if(shutBehind)hatchPasses[hatch.Id]=(b.Id,b.Motion.Position.Height<hatch.Top-.3f,Tick+PassLimit*3);
            }
            shutting.Remove(hatch.Id);
            return true;
        }
        // The door a hand would go to: close by, on the same floor and in front.
        private VerticalDoor? DoorAtHand(Body b)
        {
            VerticalDoor? best=null;float nearest=DoorReach;
            var p=b.Motion.Position;
            foreach(var door in doors.All)
            {
                float outward=door.Outward(p);
                if(door.IsHatch||Math.Abs(p.Height-door.Floor)>.5f||Math.Abs(outward)>nearest||Math.Abs(door.Along(p))>door.Width/2+.3f)continue;
                if(-(b.FacingX*door.NormalX+b.FacingZ*door.NormalZ)*Math.Sign(outward)<.3f)continue;
                best=door;nearest=Math.Abs(outward);
            }
            return best;
        }
        // Opens a shut door or shuts an open one, which then stays as it was left.
        private bool TryDoorToggle(Body b)
        {
            if(DoorAtHand(b) is not {} door||StandsOpen(door))return TryHatch(b,false);
            // A locked door answers, but does not give.
            if(!doors.IsOpen(door.Id)){if(!MayOpen(door,b))return true;doors.Set(door.Id,true);}
            else if(Vacant(door))doors.Set(door.Id,false);
            shutting.Remove(door.Id);
            return true;
        }
        // Open, through and shut behind, in one movement.
        private void TryPass(Body b)
        {
            if(DoorAtHand(b) is not {} door){TryHatch(b,true);return;}
            if(!doors.IsOpen(door.Id)&&!MayOpen(door,b))return;
            if(door.Kind==DoorKind.Guarded)TryAskGuard(b);
            doors.Set(door.Id,true);
            float side=door.Outward(b.Motion.Position)>0?1:-1,half=door.Width/2-.45f;
            b.Passing=door.Id;b.PassUntil=Tick+PassLimit;
            b.PassTo=door.At(Math.Max(-half,Math.Min(half,door.Along(b.Motion.Position))),-side*DoorPast);
        }
        private bool StepPass(Body b,Input input)
        {
            var door=doors[b.Passing];
            if(Tick>b.PassUntil||input.Action!=VerticalAction.None){b.Passing=0;return false;}
            var p=b.Motion.Position;
            float across=door.Along(b.PassTo),past=door.Outward(b.PassTo);
            // Line up with the opening before going through it, clear of the jambs.
            var goal=Math.Abs(door.Along(p)-across)>.05f&&door.Outward(p)*past<0&&Math.Abs(door.Outward(p))>.7f?
                door.At(across,-Math.Sign(past)*.7f):b.PassTo;
            float dx=goal.X-p.X,dz=goal.Z-p.Z,length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<=.05f)
            {
                if(goal.Equals(b.PassTo)){b.Passing=0;shutting[door.Id]=Tick;}
                return true;
            }
            float step=(input.Run?TraversalBody.RunSpeed:TraversalBody.WalkSpeed)*b.Motion.SpeedScale/AuthoritativeArena.TickRate;
            float scale=Math.Min(1,length/step)/length;
            if(b.Motion.TryWalk(dx*scale,dz*scale,input.Run))b.Motion.CrossWalkway();
            return true;
        }
    }
}
