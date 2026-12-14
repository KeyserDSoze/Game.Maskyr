using System;

namespace Maskyr.Rules
{
    public readonly struct ProfilePoint
    {
        public readonly float X,Y;
        public ProfilePoint(float x,float y) { X=x; Y=y; }
    }

    public static class ArchProfile
    {
        public static ProfilePoint[] Build(float radius,float thickness,int segments)
        {
            if (!(radius>0) || float.IsInfinity(radius) ||
                !(thickness>0) || float.IsInfinity(thickness) ||
                float.IsInfinity(radius+thickness) || segments<2 || segments>256)
                throw new ArgumentOutOfRangeException(nameof(radius),"Invalid arch profile.");
            var points=new ProfilePoint[(segments+1)*2];
            for(int i=0;i<=segments;i++)
            {
                double angle=Math.PI*i/segments;
                float x=(float)Math.Cos(angle), y=(float)Math.Sin(angle);
                if(i==0 || i==segments) y=0;
                points[2*i]=new ProfilePoint(radius*x,radius*y);
                points[2*i+1]=new ProfilePoint((radius+thickness)*x,(radius+thickness)*y);
            }
            return points;
        }
    }
}
