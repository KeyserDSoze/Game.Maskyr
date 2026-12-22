using System;

namespace Maskyr.Rules
{
    public enum RhythmLane { Up, Right, Down, Left }
    public enum RhythmLockState { Active, Completed, Failed, Cancelled }
    public enum RhythmLockResult { Ignored, Advanced, Completed, Failed }

    // One server-owned attempt. The caller supplies simulation ticks and
    // routes the result to the door only after the final valid beat.
    public sealed class RhythmLockSession
    {
        public const int BeatCount=5, LeadTicks=30, IntervalTicks=20, WindowTicks=6;
        private readonly RhythmLane[] lanes=new RhythmLane[BeatCount];
        private readonly int first;
        private int lastTick;
        public int Index {get;private set;}
        public RhythmLockState State {get;private set;}=RhythmLockState.Active;
        public int DueTick=>first+Math.Min(Index,BeatCount-1)*IntervalTicks;

        public RhythmLockSession(int startTick,uint seed)
        {
            if(startTick<0||startTick>int.MaxValue-LeadTicks-BeatCount*IntervalTicks-WindowTicks)
                throw new ArgumentOutOfRangeException(nameof(startTick));
            lastTick=startTick;first=startTick+LeadTicks;
            uint value=seed;
            for(int i=0;i<BeatCount;i++)
            {
                value=unchecked(value*1664525u+1013904223u);
                int lane=(int)((value>>24)%4);
                if(i>0&&lane==(int)lanes[i-1])
                    lane=(lane+1+(int)((value>>16)%3))%4;
                lanes[i]=(RhythmLane)lane;
            }
        }

        public RhythmLane LaneAt(int index)
        {
            if(index<0||index>=BeatCount)throw new ArgumentOutOfRangeException(nameof(index));
            return lanes[index];
        }

        public void Advance(int tick)
        {
            if(State!=RhythmLockState.Active||tick<lastTick)return;
            lastTick=tick;
            if(tick>DueTick+WindowTicks)State=RhythmLockState.Failed;
        }

        public RhythmLockResult Press(int tick,RhythmLane lane)
        {
            if(State!=RhythmLockState.Active||tick<lastTick)return RhythmLockResult.Ignored;
            Advance(tick);
            if(State!=RhythmLockState.Active)return RhythmLockResult.Failed;
            if(tick<DueTick-WindowTicks||lane< RhythmLane.Up||lane>RhythmLane.Left||lane!=lanes[Index])
            {
                State=RhythmLockState.Failed;
                return RhythmLockResult.Failed;
            }
            if(++Index<BeatCount)return RhythmLockResult.Advanced;
            State=RhythmLockState.Completed;
            return RhythmLockResult.Completed;
        }

        public void Cancel()
        {
            if(State==RhythmLockState.Active)State=RhythmLockState.Cancelled;
        }
    }
}
