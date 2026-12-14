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
