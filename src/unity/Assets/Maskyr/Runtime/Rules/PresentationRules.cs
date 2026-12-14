using System;
using System.Collections.Generic;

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

    // Practice feedback only: never predicts authoritative blending bonuses or
    // distinguishes civilians, rivals or decoys. Visibility here is the public
    // body flag, not a raycast or a claim that the actor is in line of sight.
    public enum SocialBlendHint { Unavailable, Fast, Sparse, Mixed, Similar }

    public static class SocialBlendRules
    {
        public const float Radius=2.8f,MaximumPace=2f,PaceTolerance=.65f;
        public static SocialBlendHint Observe(int ownId,IReadOnlyList<ArenaEntity> bodies)
        {
            if(ownId<=0||bodies==null||bodies.Count>SceneBridgeCodec.MaxCrowd+16)return SocialBlendHint.Unavailable;
            var ids=new HashSet<int>();
            ArenaEntity own=default;bool found=false;
            foreach(var body in bodies)
            {
                if(body.EntityId<=0||!ids.Add(body.EntityId)||body.Appearance<0||body.Appearance>=AvatarCatalog.Count||
                    !(body.X>=-12.01f&&body.X<=12.01f&&body.Z>=-10.01f&&body.Z<=10.01f&&body.Speed>=0&&body.Speed<=10))
                    return SocialBlendHint.Unavailable;
                if(body.EntityId==ownId){own=body;found=true;}
            }
            if(!found||!own.Visible)return SocialBlendHint.Unavailable;
            if(own.Speed>MaximumPace)return SocialBlendHint.Fast;
            int nearby=0,similar=0;
            foreach(var body in bodies)
            {
                if(!body.Visible||body.EntityId==ownId)continue;
                float dx=body.X-own.X,dz=body.Z-own.Z;
                if(dx*dx+dz*dz>Radius*Radius)continue;
                nearby++;
                if(body.Appearance==own.Appearance&&body.Speed<=MaximumPace&&Math.Abs(body.Speed-own.Speed)<=PaceTolerance)similar++;
            }
            if(nearby<2)return SocialBlendHint.Sparse;
            return similar>=2?SocialBlendHint.Similar:SocialBlendHint.Mixed;
        }
    }

    // Portable client-side consistency checks; server still owns competitive state.
    public static class RankedStandingRules
    {
        public static bool ValidKey(string key)
        {
            if(string.IsNullOrEmpty(key)||key.Length>64||key[0]<'a'||key[0]>'z')return false;
            foreach(char c in key)
                if(!(c>='a'&&c<='z'||c>='0'&&c<='9'||c=='-'))return false;
            return true;
        }

        public static bool ValidTotals(long played,long victories,long defeats,long draws,long points,
            bool hasPosition,long position,long participants)
        {
            if(played<0||victories<0||defeats<0||draws<0||points<0||participants<0||
                victories>played||defeats>played-victories||draws!=played-victories-defeats)
                return false;
            if(victories>(long.MaxValue-draws)/3||points!=victories*3+draws)return false;
            return played==0?!hasPosition&&position==0:hasPosition&&position>=1&&position<=participants;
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
