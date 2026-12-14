using System;

namespace Maskyr.Rules
{
    public static class SmokePuffShape
    {
        public static double Alpha(double u,double v,int seed)
        {
            if(!(u>=0&&u<=1&&v>=0&&v<=1))return 0;
            double x=2*u-1,y=2*v-1;
            double radius=Math.Sqrt(x*x+y*y);
            if(radius>=1)return 0;
            double edge=Math.Max(0,Math.Min(1,(1-radius)/.40));
            edge=edge*edge*(3-2*edge);
            double noise=.86+.08*Math.Sin(21*x+13*y+seed*.2)*Math.Cos(17*x-19*y);
            return Math.Max(0,Math.Min(1,edge*noise));
        }
    }

    public readonly struct PresentationSettings
    {
        public readonly string Locale;
        public readonly float Master,Ambience,Footsteps,UiScale;
        public readonly bool HighContrast;
        public PresentationSettings(string locale,float master,float ambience,float footsteps,float uiScale,bool highContrast)
        {
            Locale=string.Equals(locale,"it",StringComparison.OrdinalIgnoreCase)?"it":"en";
            Master=Limit(master,0,1);Ambience=Limit(ambience,0,1);Footsteps=Limit(footsteps,0,1);
            UiScale=Limit(uiScale,.8f,1.3f);HighContrast=highContrast;
        }
        private static float Limit(float value,float min,float max)=>
            float.IsNaN(value)||float.IsInfinity(value)?1:Math.Max(min,Math.Min(max,value));
    }
}
