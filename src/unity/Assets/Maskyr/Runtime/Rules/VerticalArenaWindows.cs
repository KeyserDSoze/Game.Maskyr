#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // The shutters of the piazza's windows and the way through them (#343): out from the room
    // to hang below the sill, and back in from there.
    public sealed partial class VerticalPracticeArena
    {
        // How far from the face a hand reaches a window inside, to either side of it, and where
        // a body stands to climb through.
        private const float WindowReach=1.5f,WindowAside=.9f,WindowStand=.9f,WindowSpare=.05f;
        // The course below each window a body hangs from, outside.
        private readonly Dictionary<int,HangEdge> sills=new();
        // Windows opened to go through, to be shut behind.
        private readonly Dictionary<int,(int Body,int Until)> windowPasses=new();
        private readonly HashSet<int> shuttingWindows=new();
        private void FindSills()
        {
            foreach(var w in district.Windows)
            {
                if(!w.Facade)continue;
                var face=w.At(0,0,VerticalFacadeHolds.SillCourse);
                foreach(var e in district.HangEdges)
                {
                    if(e.Surface!=0||e.OutwardX!=w.NormalX||e.OutwardZ!=w.NormalZ||Math.Abs(e.A.Height-face.Height)>.01f||
                       Math.Abs(e.OutFrom(face))>.05f||e.Project(face)<0||e.Project(face)>e.Length)continue;
                    sills.Add(w.Id,e);break;
                }
            }
        }
        // The window a hand reaches: from the room before it, facing it, or hanging below its sill.
        private VerticalWindow? WindowAtHand(Body b,out bool outside)
        {
            outside=b.Motion.Hanging;
            var p=b.Motion.Position;
            foreach(var w in district.Windows)
            {
                if(!w.Facade||Math.Abs(w.Along(p))>WindowAside)continue;
                if(outside)
                {
                    if(b.Motion.Edge is {} edge&&sills.TryGetValue(w.Id,out var sill)&&edge.Id==sill.Id)return w;
                }
                else if(b.Motion.State==TraversalState.Grounded&&Math.Abs(p.Height-w.Floor)<.3f&&w.Outward(p)<-.4f&&
                        w.Outward(p)>-WindowReach&&b.FacingX*w.NormalX+b.FacingZ*w.NormalZ>.5f)return w;
            }
            return null;
        }
        // A window locked for the night does not give to a hand outside.
        private bool MayOpen(VerticalWindow w,bool outside)=>!(outside&&Evening&&w.LocksAtNight);
        private bool Vacant(VerticalWindow w)=>!bodies.Values.Any(b=>Live(b)&&InOpening(w,b.Motion.Position));
        private static bool InOpening(VerticalWindow w,SpatialPoint p)=>Math.Abs(w.Along(p))<VerticalWindow.Width/2+.2f&&
            p.Height>w.Floor+.2f&&p.Height<w.Floor+VerticalWindow.Head&&w.Outward(p)>-.65f&&w.Outward(p)<.55f;
        private bool GoThrough(Body b,VerticalWindow w,bool outside)
        {
            float over=w.Floor+VerticalWindow.Sill+WindowSpare;
            var floor=w.At(0,-WindowStand,0);
            return outside?b.Motion.TryClimbIn(w.At(0,HangEdge.Out,0),floor,w.Surface,over):
                sills.TryGetValue(w.Id,out var sill)&&b.Motion.TryClimbOut(floor,sill,sill.Project(w.At(0,0,0)),over);
        }
        private bool TryWindowToggle(Body b)
        {
            if(WindowAtHand(b,out bool outside) is not {} w)return false;
            if(windows.IsOpen(w.Id)){if(Vacant(w))windows.Set(w.Id,false);}
            else if(MayOpen(w,outside))windows.Set(w.Id,true);
            windowPasses.Remove(w.Id);
            return true;
        }
        // Open, through and shut behind, in one movement.
        private bool TryWindowPass(Body b)
        {
            if(WindowAtHand(b,out bool outside) is not {} w)return false;
            bool stood=windows.IsOpen(w.Id);
            if(!stood&&!MayOpen(w,outside))return true;
            windows.Set(w.Id,true);
            if(GoThrough(b,w,outside))windowPasses[w.Id]=(b.Id,Tick+PassLimit);
            else if(!stood)windows.Set(w.Id,false);
            return true;
        }
        // A jump at an open window goes through it and leaves it open.
        private bool TryWindowJump(Body b)=>WindowAtHand(b,out bool outside) is {} w&&windows.IsOpen(w.Id)&&GoThrough(b,w,outside);
        // Hanging below a window: the same keys, and a jump with no direction climbs in, also one
        // pressed while the hands were still on their way.
        private bool TryWindowFromSill(Body b,Input input,bool fresh)
        {
            bool jump=fresh&&input.Action==VerticalAction.Jump||input.BufferedJumpUntil>=Tick;
            bool handled=jump&&input.X*input.X+input.Z*input.Z<.1225f?TryWindowJump(b):
                fresh&&(input.Action==VerticalAction.Interact?TryWindowToggle(b):input.Action==VerticalAction.Pass&&TryWindowPass(b));
            if(handled){input.Action=VerticalAction.None;input.BufferedJumpUntil=-1;}
            return handled;
        }
        private void ShutWindowsForTheNight()
        {
            foreach(var w in district.Windows)if(w.Facade&&w.LocksAtNight)shuttingWindows.Add(w.Id);
        }
        private void WindowStep()
        {
            foreach(var pass in windowPasses.ToArray())
            {
                var w=district.Windows[pass.Key-1];
                if(!bodies.TryGetValue(pass.Value.Body,out var b)||!Live(b)||Tick>pass.Value.Until){windowPasses.Remove(pass.Key);continue;}
                if(b.Motion.State!=TraversalState.Grounded&&!b.Motion.Hanging||!Vacant(w))continue;
                windows.Set(w.Id,false);windowPasses.Remove(pass.Key);
            }
            foreach(int id in shuttingWindows.ToArray())
            {
                if(windows.IsOpen(id)&&!Vacant(district.Windows[id-1]))continue;
                windows.Set(id,false);shuttingWindows.Remove(id);
            }
        }
    }
}
