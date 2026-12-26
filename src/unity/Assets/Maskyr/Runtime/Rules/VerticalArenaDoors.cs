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
        private const float DoorReach=1.6f,DoorPast=.85f;
        private const int PassLimit=120,ShutDelay=10;
        // Townsfolk reach out this long before they would walk into a leaf.
        private const float DoorAhead=.6f;
        private readonly VerticalDoorState doors;
        public int[] OpenDoors()=>doors.OpenIds();
        // Doors somebody of the town has used, and when they were last in the way.
        private readonly Dictionary<int,int> shutting=new();
        // Computer opponents use doors as the townsfolk do.
        private bool OfTheTown(Body b)=>b.Slot==0||trainingBots.ContainsKey(b.Slot);
        private static bool InDoorway(VerticalDoor door,SpatialPoint p)=>Math.Abs(p.Height-door.Floor)<1&&
            Math.Abs(door.Outward(p))<.75f&&Math.Abs(door.Along(p))<door.Width/2+.45f;
        private bool Vacant(VerticalDoor door)
        {
            var leaf=door.Leaf;
            return !bodies.Values.Any(b=>Live(b)&&SpatialBlockoutWorld.Segment(b.Motion.Position,b.Motion.Position,leaf,
                SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height));
        }
        private void DoorPushed(int entity,int id)
        {
            if(!bodies.TryGetValue(entity,out var b)||!OfTheTown(b))return;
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
                    if(Math.Abs(p.Height-door.Floor)>1||Math.Abs(p.X-door.X)+Math.Abs(p.Z-door.Z)>4)continue;
                    bool own=OfTheTown(b);
                    if(own&&b.VelocityX*b.VelocityX+b.VelocityZ*b.VelocityZ>.2f&&SpatialBlockoutWorld.Segment(p,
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
                    shutting.Remove(door.Id);
                    if(!door.StandsOpen)doors.Set(door.Id,false);
                }
            }
        }
        // The door a hand would go to: close by, on the same floor and in front.
        private VerticalDoor? DoorAtHand(Body b)
        {
            VerticalDoor? best=null;float nearest=DoorReach;
            var p=b.Motion.Position;
            foreach(var door in doors.All)
            {
                float outward=door.Outward(p);
                if(Math.Abs(p.Height-door.Floor)>.5f||Math.Abs(outward)>nearest||Math.Abs(door.Along(p))>door.Width/2+.3f)continue;
                if(-(b.FacingX*door.NormalX+b.FacingZ*door.NormalZ)*Math.Sign(outward)<.3f)continue;
                best=door;nearest=Math.Abs(outward);
            }
            return best;
        }
        // Opens a shut door or shuts an open one, which then stays as it was left.
        private bool TryDoorToggle(Body b)
        {
            if(DoorAtHand(b) is not {} door||door.StandsOpen)return false;
            if(!doors.IsOpen(door.Id))doors.Set(door.Id,true);
            else if(Vacant(door))doors.Set(door.Id,false);
            shutting.Remove(door.Id);
            return true;
        }
        // Open, through and shut behind, in one movement.
        private void TryPass(Body b)
        {
            if(DoorAtHand(b) is not {} door)return;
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
            var goal=Math.Abs(door.Along(p)-across)>.05f&&door.Outward(p)*past<0&&Math.Abs(door.Outward(p))>.55f?
                door.At(across,-Math.Sign(past)*.55f):b.PassTo;
            float dx=goal.X-p.X,dz=goal.Z-p.Z,length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<=.05f)
            {
                if(goal.Equals(b.PassTo)){b.Passing=0;shutting[door.Id]=Tick;}
                return true;
            }
            float step=(input.Run?TraversalBody.RunSpeed:TraversalBody.WalkSpeed)*b.Motion.SpeedScale/AuthoritativeArena.TickRate;
            float scale=Math.Min(1,length/step)/length;
            b.Motion.TryWalk(dx*scale,dz*scale,input.Run);
            return true;
        }
    }
}
