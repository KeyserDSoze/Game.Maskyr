using System;

namespace Maskyr.Rules
{
    // One cadence per observed actor. Large corrections, death and respawn reset it.
    public sealed class StepCadence
    {
        private float travel;
        public void Reset()=>travel=0;
        public bool Advance(float distance,bool visible)
        {
            if(!visible||!(distance>=0&&distance<=1.5f)){Reset();return false;}
            travel+=distance;
            if(travel<.8f)return false;
            travel%=.8f;return true;
        }
    }

    // Client-local request: only observed geometry, speed and public identity.
    public readonly struct FootstepRequest
    {
        public readonly int EntityId;
        public readonly ArenaPoint Position;
        public readonly float DistanceSquared,Speed,Y;
        public FootstepRequest(int entityId,ArenaPoint position,float distanceSquared,float speed,float y=0)
        {EntityId=entityId;Position=position;DistanceSquared=distanceSquared;Speed=speed;Y=y;}
    }

    // Sorted fixed-capacity buffer retaining the closest requests regardless
    // of arrival order. At most capacity comparisons/shifts per request.
    public sealed class FootstepBudget
    {
        private readonly FootstepRequest[] requests;
        public int Count {get;private set;}
        public FootstepBudget(int capacity)
        {
            if(capacity<1||capacity>64)throw new ArgumentOutOfRangeException(nameof(capacity));
            requests=new FootstepRequest[capacity];
        }
        private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        private static int Compare(FootstepRequest a,FootstepRequest b)
        {
            int order=a.DistanceSquared.CompareTo(b.DistanceSquared);
            if(order!=0)return order;
            order=a.EntityId.CompareTo(b.EntityId);
            if(order!=0)return order;
            order=a.Position.X.CompareTo(b.Position.X);
            if(order!=0)return order;
            order=a.Position.Z.CompareTo(b.Position.Z);
            if(order!=0)return order;
            order=a.Y.CompareTo(b.Y);
            return order!=0?order:a.Speed.CompareTo(b.Speed);
        }
        public bool Add(FootstepRequest request)
        {
            if(request.EntityId<0||!Finite(request.Position.X)||!Finite(request.Position.Z)||!Finite(request.Y)||
                !(request.DistanceSquared>=0&&request.DistanceSquared<=196)||!(request.Speed>.05f&&request.Speed<=10))return false;
            int index=0;
            while(index<Count&&Compare(requests[index],request)<=0)index++;
            if(index>=requests.Length)return false;
            int end=Math.Min(Count,requests.Length-1);
            for(int i=end;i>index;i--)requests[i]=requests[i-1];
            requests[index]=request;
            if(Count<requests.Length)Count++;
            return true;
        }
        public FootstepRequest At(int index)=>index>=0&&index<Count?requests[index]:throw new ArgumentOutOfRangeException(nameof(index));
        public void Clear()=>Count=0;
    }

    public static class FootstepSound
    {
        public static float[] Generate(int rate,int seed)
        {
            if(rate<8000||rate>48000)throw new ArgumentOutOfRangeException(nameof(rate));
            int length=(int)(rate*.18);
            var samples=new float[length];var rng=new Random(seed);
            double low=0;
            for(int i=1;i<length-1;i++)
            {
                double t=(double)i/rate,n=rng.NextDouble()*2-1;
                low=.77*low+.23*n;
                double attack=Math.Min(1,t/.005);
                double fade=Math.Min(1,(length-1-i)/(rate*.012));
                double impact=Math.Exp(-28*t)*(.32*Math.Sin(2*Math.PI*92*t)+.47*low);
                double scrape=.16*n*Math.Exp(-16*Math.Max(0,t-.025))*Math.Min(1,t/.025);
                samples[i]=(float)Math.Max(-1,Math.Min(1,(impact+scrape)*attack*fade));
            }
            return samples;
        }
    }

    // Local rustle mix only; no classification, visibility inference or speech.
    public static class MarketAmbienceRules
    {
        public static float Gain(int count)=>.35f+.65f*Math.Min(20,Math.Max(0,count))/20f;
        public static bool Near(ArenaPoint anchor,ArenaPoint body,bool visible)
        {
            if(!visible)return false;
            float dx=body.X-anchor.X,dz=body.Z-anchor.Z;
            return dx*dx+dz*dz<=36;
        }
        public static float Approach(float current,float target,double dt)
        {
            if(!(current>=.34999f&&current<=1)||!(target>=.34999f&&target<=1)||
                double.IsNaN(dt)||double.IsInfinity(dt)||dt<0)
                throw new ArgumentOutOfRangeException(nameof(dt));
            return (float)(target+((double)current-target)*Math.Exp(-2*dt));
        }
    }

    public enum SoundscapeKind { Water, Wind, Market }

    public static class SoundscapeSound
    {
        public static float[] Generate(SoundscapeKind kind,int rate,int seconds,int seed)
        {
            if(rate<8000||rate>48000||seconds<1||seconds>30)throw new ArgumentOutOfRangeException(nameof(rate));
            if(kind==SoundscapeKind.Water)return AmbientLoop.Generate(rate,seconds,seed);
            if(kind!=SoundscapeKind.Wind&&kind!=SoundscapeKind.Market)throw new ArgumentOutOfRangeException(nameof(kind));
            var samples=new float[rate*seconds];var rng=new Random(seed);
            double slow=0,mid=0;
            int fade=Math.Max(1,rate/8);
            for(int i=1;i<samples.Length-1;i++)
            {
                double t=(double)i/rate,n=rng.NextDouble()*2-1;
                slow=.991*slow+.009*n;mid=.92*mid+.08*n;
                double envelope=Math.Min(1,Math.Min((double)i/fade,(double)(samples.Length-1-i)/fade));
                double sway=.6+.24*Math.Sin(2*Math.PI*.21*t+seed*.1);
                // Market is a non-vocal rustle bed, not synthesized speech or a crowd recording.
                double signal=kind==SoundscapeKind.Wind?
                    (.50*slow+.12*mid)*sway:
                    (.18*mid+.13*slow)*(.7+.24*Math.Sin(2*Math.PI*.73*t));
                samples[i]=(float)(signal*envelope);
            }
            return samples;
        }
    }
}
