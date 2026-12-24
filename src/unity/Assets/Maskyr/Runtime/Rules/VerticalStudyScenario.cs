using System;

namespace Maskyr.Rules
{
    public readonly struct VerticalStudyEvidence
    {
        public readonly int Ticks;
        public readonly bool Parried,CounterHit,JumpLanded;
        public readonly float JumpPeak;
        public VerticalStudyEvidence(int ticks,bool parried,bool counterHit,bool jumpLanded,float jumpPeak)
        {Ticks=ticks;Parried=parried;CounterHit=counterHit;JumpLanded=jumpLanded;JumpPeak=jumpPeak;}
    }
    // Same deterministic scenario for the reference and real native spatial adapters.
    public static class VerticalStudyScenario
    {
        public static VerticalStudyEvidence Run(VerticalDistrict district,ISpatialArenaWorld world,Action pump)
        {
            var arena=new VerticalPracticeArena(district,world,"assassinate",17,
                new[]{new SpatialSpawn(1,new SpatialPoint(0,-12,0)),new SpatialSpawn(2,new SpatialPoint(0,-10.5f,0)),
                      new SpatialSpawn(3,new SpatialPoint(5,-12,0)),new SpatialSpawn(4,new SpatialPoint(8,-12,0))},
                Array.Empty<SpatialPoint>());
            void Step(){pump();arena.Step();}
            void Submit(int slot,VerticalIntent intent)
            {if(!arena.Submit(slot,intent))throw new InvalidOperationException("Study intent rejected.");}
            // A blow from behind cannot be parried: the defender turns round first.
            Submit(2,new VerticalIntent(1,0,-1,false));Step();
            Submit(2,new VerticalIntent(2,0,0,false));
            for(int i=0;i<6;i++)Step();
            Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Strike,arena.PrivateFor(2).EntityId));Step();
            if(arena.PrivateFor(2).IncomingUntil!=arena.Tick+9)throw new InvalidOperationException("Missing incoming window.");
            Submit(2,new VerticalIntent(3,0,0,false,VerticalAction.Parry));Step();
            bool parried=arena.PrivateFor(2).IncomingUntil==0&&arena.PrivateFor(1).StunnedUntil>arena.Tick;
            Submit(2,new VerticalIntent(4,0,0,false,VerticalAction.Strike,arena.PrivateFor(1).EntityId));Step();
            for(int i=0;i<9;i++)Step();
            bool counter=!arena.PrivateFor(1).Alive&&arena.PrivateFor(2).Score>0;
            Submit(3,new VerticalIntent(1,0,1,true,VerticalAction.Jump));Step();
            float peak=0;
            for(int i=0;i<40;i++){Step();peak=Math.Max(peak,arena.PrivateFor(3).Position.Height);}
            bool landed=arena.PrivateFor(3).Position.Height==0&&arena.PrivateFor(3).Position.Z>-10;
            if(!parried||!counter||!landed||peak<.9f||peak>1.1f)
                throw new InvalidOperationException("Vertical study scenario failed.");
            return new VerticalStudyEvidence(arena.Tick,parried,counter,landed,peak);
        }
    }
}
