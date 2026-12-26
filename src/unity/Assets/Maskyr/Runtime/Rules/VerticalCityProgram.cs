#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Where one of the townsfolk goes, and what they look at there, while something happens in the city.
    public readonly struct VerticalErrand
    {
        public readonly int Ordinal,Rest;
        public readonly SpatialPoint Look;
        public readonly SpatialPoint[] Stops;
        public VerticalErrand(int ordinal,int rest,SpatialPoint look,params SpatialPoint[] stops)
        {Ordinal=ordinal;Rest=rest;Look=look;Stops=stops;}
    }
    // One place in a company: whoever takes it stands or walks there.
    public readonly struct VerticalCitySlot
    {
        public readonly int Rest;
        public readonly SpatialPoint Look;
        public readonly SpatialPoint[] Stops;
        public VerticalCitySlot(int rest,SpatialPoint look,params SpatialPoint[] stops)
        {Rest=rest;Look=look;Stops=stops;}
    }
    // Somewhere something can be held, the places there and who is near enough to come, nearest first.
    public sealed class VerticalScenePlace
    {
        public SpatialPoint At{get;}
        public VerticalCitySlot[] Slots{get;}
        public int[] Nearby{get;}
        public VerticalScenePlace(SpatialPoint at,VerticalCitySlot[] slots,int[] nearby){At=at;Slots=slots;Nearby=nearby;}
    }
    // Something the city can do.
    public sealed class VerticalCityScene
    {
        public string Kind{get;}
        public int Least{get;}
        public int Most{get;}
        // Each slot belongs to the person in the same position of Nearby, as a servant's washing line does.
        public bool Bound{get;}
        public VerticalScenePlace[] Places{get;}
        public VerticalCityScene(string kind,int least,int most,VerticalScenePlace[] places,bool bound=false)
        {Kind=kind;Least=least;Most=most;Places=places;Bound=bound;}
    }
    // One thing that happens in one match. Everybody sees it alike; no geometry changes.
    public sealed class VerticalCityEvent
    {
        public string Kind{get;}
        public int Start{get;}
        public int End{get;}
        public SpatialPoint At{get;}
        public VerticalErrand[] Errands{get;}
        // What is said, in order, by the client's numbering of the lines of this kind.
        public int[] Lines{get;}
        public VerticalCityEvent(string kind,int start,int end,SpatialPoint at,VerticalErrand[] errands,int[] lines)
        {Kind=kind;Start=start;End=end;At=at;Errands=errands;Lines=lines;}
    }
    // What a frame tells about it, the same for every seat.
    public sealed class VerticalCityNews
    {
        public string Kind{get;}
        public int Since{get;}
        public int Line{get;}
        public SpatialPoint At{get;}
        public VerticalCityNews(string kind,int since,int line,SpatialPoint at){Kind=kind;Since=since;Line=line;At=at;}
    }
    // Each match draws its own programme from its seed: which things happen, when, where, who comes and what is said.
    public static class VerticalCityProgram
    {
        public const int LineTicks=210,DuskTick=12600,EndTick=14401,Spoken=6;
        // At the fifth minute the shops and some palaces shut for the night.
        public const int EveningTick=9000;
        // Those who would be locked out answer no call that ends later than this before the evening.
        public const int HomeLead=1800;
        // As the light goes, some of the townsfolk make for their beds.
        public const int Bedtime=11700;
        public static readonly string[] Kinds=
        {
            "crier","preacher","charlatan","auction","edict","musicians","jugglers","unveiling","storyteller","astrologer",
            "quarrel","dice","tavern","alms","patrol","procession","wedding","funeral","dance","merchant","water","laundry",
            "theft","dusk"
        };
        public static bool Known(string? kind)=>kind!=null&&Array.IndexOf(Kinds,kind)>=0;
        public static int LineCount(string kind)=>kind=="dusk"?0:Spoken;

        public static VerticalCityEvent[] Draw(VerticalRoster roster,int seed)
        {
            if(roster.Scenes.Length==0)return Array.Empty<VerticalCityEvent>();
            var random=new Random(unchecked(seed*486187739+977));
            var program=new List<VerticalCityEvent>();
            int tick=random.Next(450,900);
            // Whatever else happens, the thieves are at work early in the match and again later.
            var order=Shuffled(roster.Scenes.Where(s=>s.Kind!="theft").ToArray(),random).ToList();
            var thefts=Shuffled(roster.Scenes.Where(s=>s.Kind=="theft").ToArray(),random);
            for(int i=0;i<thefts.Length;i++)order.Insert(Math.Min(order.Count,1+i*3),thefts[i]);
            foreach(var scene in order)
            {
                int length=Math.Min(random.Next(1050,1500),DuskTick-tick);
                if(length<900)break;
                program.Add(Hold(scene,tick,tick+length,random,roster.Sealed));
                tick+=length+random.Next(90,300);
            }
            // The last minute is always the evening.
            program.Add(new VerticalCityEvent("dusk",DuskTick,EndTick,new SpatialPoint(0,0,0),Array.Empty<VerticalErrand>(),Array.Empty<int>()));
            return program.ToArray();
        }
        private static VerticalCityEvent Hold(VerticalCityScene scene,int start,int end,Random random,int[] indoors)
        {
            var place=scene.Places[random.Next(scene.Places.Length)];
            // What keeps to its own house goes on; calls into the street pass over whoever could not get back.
            var nearby=scene.Bound||end<=EveningTick-HomeLead?place.Nearby:place.Nearby.Where(o=>!indoors.Contains(o)).ToArray();
            int count=Math.Min(random.Next(scene.Least,scene.Most+1),place.Slots.Length);
            var who=scene.Bound?
                Shuffled(Enumerable.Range(0,place.Slots.Length).ToArray(),random).Take(count).Select(i=>(Ordinal:place.Nearby[i],Slot:i)).ToArray():
                // Not always the same neighbours: any of twice as many as are wanted.
                Shuffled(nearby.Take(count*2).ToArray(),random).Take(count).Select((o,i)=>(Ordinal:o,Slot:i)).ToArray();
            var errands=who.Select(w=>new VerticalErrand(w.Ordinal,place.Slots[w.Slot].Rest,place.Slots[w.Slot].Look,place.Slots[w.Slot].Stops)).ToArray();
            var lines=Enumerable.Range(0,LineCount(scene.Kind)).ToArray();
            // A theft is told as it happens; the rest is said in no particular order.
            if(scene.Kind!="theft")lines=Shuffled(lines,random);
            return new VerticalCityEvent(scene.Kind,start,end,place.At,errands,lines);
        }
        private static T[] Shuffled<T>(T[] source,Random random)
        {
            var copy=(T[])source.Clone();
            for(int i=copy.Length-1;i>0;i--)
            {
                int j=random.Next(i+1);
                (copy[i],copy[j])=(copy[j],copy[i]);
            }
            return copy;
        }
    }
}
