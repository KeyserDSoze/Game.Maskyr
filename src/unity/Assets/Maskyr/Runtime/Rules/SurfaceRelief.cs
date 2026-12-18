using System;

namespace Maskyr.Rules
{
    public enum SurfaceKind { Limestone, Plaster, Timber, Terracotta, Linen }

    public readonly struct SurfaceSample
    {
        public readonly double Albedo,Height,Occlusion,Smoothness;
        public SurfaceSample(double albedo,double height,double occlusion,double smoothness)
        {Albedo=albedo;Height=height;Occlusion=occlusion;Smoothness=smoothness;}
    }
    public readonly struct SurfaceNormal
    {
        public readonly double X,Y,Z;
        public SurfaceNormal(double x,double y,double z){X=x;Y=y;Z=z;}
    }

    // Original, tileable material signals; no sampled external textures.
    public static class SurfaceRelief
    {
        private const double Tau=2*Math.PI;
        private static double Frac(double x)=>x-Math.Floor(x);
        private static double Clamp(double x)=>Math.Max(0,Math.Min(1,x));
        private static double Edge(double x)=>Math.Min(Frac(x),1-Frac(x));
        private static double Smooth(double x)
        {x=Clamp(x);return x*x*(3-2*x);}
        public static SurfaceSample Sample(SurfaceKind kind,double u,double v,int seed)
        {
            if(double.IsNaN(u)||double.IsInfinity(u)||double.IsNaN(v)||double.IsInfinity(v))
                throw new ArgumentOutOfRangeException(nameof(u));
            u=Frac(u);v=Frac(v);
            double phase=seed*.193;
            double grain=Math.Sin(Tau*(31*u+17*v)+phase)*Math.Cos(Tau*(13*u-29*v)+phase);
            double broad=Math.Sin(Tau*3*u+phase)*Math.Cos(Tau*2*v-phase);
            double relief=.5+.09*broad+.025*grain,albedo=.80+.07*broad+.035*grain,ao=.96,smooth=.24;
            switch(kind)
            {
                case SurfaceKind.Limestone:
                    double row=v*8,col=u*4+((int)row%2)*.5;
                    double stone=Smooth(Edge(row)/.09)*Smooth(Edge(col)/.045);
                    relief=.2+stone*(.46+.05*broad+.018*grain);
                    albedo=.50+stone*(.34+.055*broad+.025*grain);
                    ao=.67+.31*stone;smooth=.14+.12*stone;
                    break;
                case SurfaceKind.Plaster:
                    relief=.5+.055*broad+.045*grain;smooth=.18+.035*broad;
                    break;
                case SurfaceKind.Timber:
                    double plank=Smooth(Edge(u*5)/.045);
                    double rings=Math.Sin(Tau*(18*u+.15*Math.Sin(Tau*2*v+phase))+phase);
                    relief=.25+plank*(.32+.045*rings+.015*grain);
                    albedo=.48+plank*(.29+.09*rings+.035*broad);
                    ao=.7+.28*plank;smooth=.26+.045*rings;
                    break;
                case SurfaceKind.Terracotta:
                    double tile=Smooth(Edge(v*6)/.075)*Smooth(Edge(u*8)/.075);
                    relief=.22+tile*(.38+.06*broad);
                    albedo=.52+tile*(.30+.055*broad+.025*grain);
                    ao=.68+.3*tile;smooth=.20+.05*broad;
                    break;
                case SurfaceKind.Linen:
                    double weave=Math.Sin(Tau*48*u)*Math.Sin(Tau*48*v);
                    relief=.5+.045*weave+.015*broad;
                    albedo=.83+.045*weave+.035*broad;smooth=.12;break;
                default:throw new ArgumentOutOfRangeException(nameof(kind));
            }
            return new SurfaceSample(Clamp(albedo),Clamp(relief),Clamp(ao),Clamp(smooth));
        }
        public static SurfaceNormal Normal(SurfaceKind kind,double u,double v,int seed,double step)
        {
            if(!(step>0&&step<=.1))throw new ArgumentOutOfRangeException(nameof(step));
            double x=(Sample(kind,u-step,v,seed).Height-Sample(kind,u+step,v,seed).Height)*.018/(2*step);
            double y=(Sample(kind,u,v-step,seed).Height-Sample(kind,u,v+step,seed).Height)*.018/(2*step);
            double length=Math.Sqrt(x*x+y*y+1);
            return new SurfaceNormal(x/length,y/length,1/length);
        }
    }
}
