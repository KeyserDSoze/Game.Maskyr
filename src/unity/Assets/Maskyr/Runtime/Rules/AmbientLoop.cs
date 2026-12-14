using System;

namespace Maskyr.Rules
{
    // Original synthetic water/wind approximation; no sampled third-party audio.
    public static class AmbientLoop
    {
        public static float[] Generate(int rate,int seconds,int seed)
        {
            if(rate<8000 || rate>192000 || seconds<1 || seconds>60 ||
                (long)rate*seconds>6000000)
                throw new ArgumentOutOfRangeException(nameof(rate),"Unsupported audio allocation.");
            var samples=new float[rate*seconds];
            var random=new Random(seed);
            double slow=0, fast=0;
            int fade=Math.Max(1,rate/10);
            for(int i=0;i<samples.Length;i++)
            {
                double n=random.NextDouble()*2-1;
                slow=0.985*slow+0.015*n;
                fast=0.68*fast+0.32*n;
                double time=(double)i/rate;
                double envelope=Math.Min(1,Math.Min((double)i/fade,(double)(samples.Length-1-i)/fade));
                double ripple=0.65+0.25*Math.Sin(2*Math.PI*0.43*time);
                samples[i]=(float)(envelope*(0.24*fast*ripple+0.18*slow+0.018*Math.Sin(2*Math.PI*73*time)));
            }
            return samples;
        }
    }
}
