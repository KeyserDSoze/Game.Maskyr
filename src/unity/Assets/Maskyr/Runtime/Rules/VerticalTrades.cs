using System.Collections.Generic;
using System.Linq;
#nullable enable

namespace Maskyr.Rules
{
    // What takes someone around the city. Trades are server data and independent of looks.
    public enum VerticalTrade {None,Shopper,WaterCarrier,Porter,Messenger,Devout,Patron,Artisan,Idler}
    public readonly struct VerticalTradeHolder
    {
        public readonly int Ordinal;
        public readonly VerticalTrade Trade;
        public VerticalTradeHolder(int ordinal,VerticalTrade trade){Ordinal=ordinal;Trade=trade;}
    }

    internal enum VerticalStop {Fountain,Crate,Wagon,Stall,Palace,Pulpit,Tavern,Apothecary,Weaver,Potter,Home}

    internal static class VerticalTrades
    {
        private static VerticalStop[] Itinerary(VerticalTrade trade)=>trade switch
        {
            VerticalTrade.Shopper=>new[]{VerticalStop.Stall,VerticalStop.Weaver,VerticalStop.Stall,VerticalStop.Apothecary,VerticalStop.Potter,VerticalStop.Home},
            VerticalTrade.WaterCarrier=>new[]{VerticalStop.Fountain,VerticalStop.Home,VerticalStop.Fountain,VerticalStop.Tavern},
            VerticalTrade.Porter=>new[]{VerticalStop.Wagon,VerticalStop.Weaver,VerticalStop.Crate,VerticalStop.Potter,VerticalStop.Wagon,VerticalStop.Apothecary},
            VerticalTrade.Messenger=>new[]{VerticalStop.Palace,VerticalStop.Apothecary,VerticalStop.Palace,VerticalStop.Tavern,VerticalStop.Stall,VerticalStop.Home},
            VerticalTrade.Devout=>new[]{VerticalStop.Pulpit,VerticalStop.Fountain,VerticalStop.Pulpit,VerticalStop.Home},
            VerticalTrade.Patron=>new[]{VerticalStop.Tavern,VerticalStop.Stall,VerticalStop.Tavern,VerticalStop.Fountain},
            VerticalTrade.Artisan=>new[]{VerticalStop.Potter,VerticalStop.Stall,VerticalStop.Weaver,VerticalStop.Crate},
            _=>new[]{VerticalStop.Fountain,VerticalStop.Stall,VerticalStop.Pulpit,VerticalStop.Crate}
        };
        public static VerticalStop Stop(VerticalTrade trade,int step)
        {
            var round=Itinerary(trade);return round[step%round.Length];
        }
        // Shop and house stops are visits to a room of that kind; the rest are places in the street.
        public static int? RoomKind(VerticalStop stop)=>stop switch
        {
            VerticalStop.Tavern=>0,VerticalStop.Apothecary=>1,VerticalStop.Weaver=>2,VerticalStop.Potter=>3,VerticalStop.Home=>4,
            _=>null
        };
        public static int Linger(VerticalTrade trade,int ordinal)=>trade switch
        {
            VerticalTrade.Messenger=>45+ordinal%3*30,
            VerticalTrade.Idler=>300+ordinal%4*60,
            _=>150+ordinal%5*45
        };
        public static VerticalActivitySpot[] Places(VerticalDistrict district,VerticalStop stop)
        {
            if(stop==VerticalStop.Pulpit)return Pulpit(district);
            if(stop==VerticalStop.Palace)
                return Open(district,new VerticalPalaceHouseholds(district).Palaces.Select(p=>
                    new VerticalActivitySpot(1,new SpatialPoint(p.X,p.FrontZ-1.6f,0),0,1,VerticalActivity.Browse)));
            string kind=stop==VerticalStop.Fountain?"fountain":stop==VerticalStop.Crate?"crate":
                stop==VerticalStop.Wagon?"wagon":"stall";
            var props=district.Props.Where(p=>p.Kind==kind).ToArray();
            return district.Activities.Where(a=>a.Surface==1&&props.Any(p=>
                System.Math.Abs(a.Stand.X-p.X)<=p.SizeX/2+.6f&&System.Math.Abs(a.Stand.Z-p.Z)<=p.SizeZ/2+.6f)).ToArray();
        }
        // Where people gather to hear the preacher, facing him.
        private static VerticalActivitySpot[] Pulpit(VerticalDistrict district)
        {
            var preacher=district.Roster.RoleLooks.FirstOrDefault(r=>r.Look==VerticalAvatarCatalog.PreacherLook);
            if(preacher.Look!=VerticalAvatarCatalog.PreacherLook)return System.Array.Empty<VerticalActivitySpot>();
            var at=district.Roster.Civilians[preacher.Ordinal];
            return Open(district,new[]{(-1.3f,3.8f),(.7f,4.3f),(2.2f,3.3f),(-.6f,4.9f)}.Select(o=>
            {
                float length=(float)System.Math.Sqrt(o.Item1*o.Item1+o.Item2*o.Item2);
                return new VerticalActivitySpot(1,new SpatialPoint(at.X+o.Item1,at.Z+o.Item2,0),
                    -o.Item1/length,-o.Item2/length,VerticalActivity.Browse);
            }));
        }
        private static VerticalActivitySpot[] Open(VerticalDistrict district,IEnumerable<VerticalActivitySpot> spots)=>
            spots.Where(s=>district.Map.Contains(s.Surface,s.Stand)&&district.ClearForBody(s.Stand,s.Stand)).ToArray();
    }
}
