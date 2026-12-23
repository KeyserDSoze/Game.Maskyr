using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    public enum PalaceHint { None, Request, Invited, Restricted }

    // The palace owns its private floors and its household staff. These roles
    // are simulation data and never appear in public body snapshots.
    public readonly struct VerticalPalace
    {
        public readonly int Id,Ground,Upper,Roof,StewardOrdinal,NobleOrdinal;
        public readonly float X,FrontZ;
        public VerticalPalace(int id,float x,float frontZ,int steward,int noble)
        {
            Id=id;Ground=id*10+1;Upper=Ground+1;Roof=Ground+2;
            X=x;FrontZ=frontZ;StewardOrdinal=steward;NobleOrdinal=noble;
        }
        public bool PrivateFloor(int surface)=>surface==Upper||surface==Roof;
        // The guard stands beside the door, on the piazza side, clear of the threshold.
        public SpatialPoint Post=>new SpatialPoint(X-Math.Sign(X)*1.7f,FrontZ-.7f,0);
        public bool PublicHall(int surface)=>surface==1||surface==Ground;
        public bool NearHall(SpatialPoint p)=>Math.Abs(p.X-X)<=3.5f&&
            p.Z>=FrontZ-4&&p.Z<=FrontZ+3&&Math.Abs(p.Height)<.1f;
    }

    public sealed class VerticalPalaceHouseholds
    {
        public const int InvitationTicks=45*AuthoritativeArena.TickRate;
        public const float RequestRange=2.2f;
        private readonly HashSet<int> players=new();
        private readonly Dictionary<int,VerticalPalace> stewards=new();
        private readonly Dictionary<(int player,int palace),int> invitations=new();
        public IReadOnlyList<VerticalPalace> Palaces {get;}

        public VerticalPalaceHouseholds(VerticalDistrict district,bool enabled=true)
        {
            if(district==null)throw new ArgumentNullException(nameof(district));
            Palaces=enabled&&district.MapId==VerticalDistrict.IdV3
                ?new[]{new VerticalPalace(1,-9,19,0,11),new VerticalPalace(2,9,19,12,19)}
                :Array.Empty<VerticalPalace>();
        }
        public void RegisterPlayer(int id)
        {
            if(id<=0||stewards.ContainsKey(id))throw new ArgumentException("Invalid visitor.");
            players.Add(id);
        }
        public void RegisterSteward(int palace,int id)
        {
            if(id<=0||players.Contains(id)||stewards.ContainsKey(id))throw new ArgumentException("Invalid steward.");
            var home=Palaces.FirstOrDefault(p=>p.Id==palace);
            if(home.Id==0||stewards.Values.Any(p=>p.Id==palace))throw new ArgumentException("Invalid palace.");
            stewards.Add(id,home);
        }
        public bool HasInvitation(int player,int palace,int tick)=>
            invitations.TryGetValue((player,palace),out int until)&&tick<until;
        public bool CanRequest(int player,int steward,int surface,SpatialPoint position,int stewardSurface,SpatialPoint stewardPosition)
        {
            return players.Contains(player)&&stewards.TryGetValue(steward,out var home)&&
                home.PublicHall(surface)&&home.PublicHall(stewardSurface)&&home.NearHall(position)&&
                home.NearHall(stewardPosition)&&position.Distance(stewardPosition)<=RequestRange;
        }
        public bool TryInvite(int player,int steward,int surface,SpatialPoint position,int stewardSurface,SpatialPoint stewardPosition,int tick)
        {
            if(tick<0||!CanRequest(player,steward,surface,position,stewardSurface,stewardPosition))return false;
            invitations[(player,stewards[steward].Id)]=tick+InvitationTicks;
            return true;
        }
        public bool CanLand(int entity,int from,int to,int tick)
        {
            if(!players.Contains(entity))return true;
            foreach(var home in Palaces)
            {
                if(from==1&&to==home.Ground)return HasInvitation(entity,home.Id,tick);
                // Once admitted, the central stair is ordinary walking space.
                if(from==home.Ground&&to==home.Upper)return true;
                if(home.PrivateFloor(to)&&!home.PrivateFloor(from))
                    return HasInvitation(entity,home.Id,tick);
            }
            return true;
        }
        // The street walk surface also extends under buildings. Check the
        // entrance plane on every sweep so ordinary movement cannot bypass it.
        public bool CanMove(int entity,SpatialPoint from,SpatialPoint to,int tick)
        {
            if(!players.Contains(entity)||to.Z<=from.Z)return true;
            foreach(var home in Palaces)
            {
                float plane=home.FrontZ-.4f;
                if(from.Z>plane||to.Z<=plane)continue;
                float t=(plane-from.Z)/(to.Z-from.Z);
                float x=from.X+(to.X-from.X)*t,h=from.Height+(to.Height-from.Height)*t;
                if(Math.Abs(x-home.X)<=1.6f&&h<2.5f&&!HasInvitation(entity,home.Id,tick))return false;
            }
            return true;
        }
        public bool CanTraverse(int entity,TraversalLink link,int tick)=>
            CanLand(entity,link.From,link.To,tick);
        public PalaceHint Hint(int player,int surface,SpatialPoint position,int tick,
            IEnumerable<(int id,int surface,SpatialPoint position)> staff)
        {
            if(!players.Contains(player))return PalaceHint.None;
            foreach(var home in Palaces)
            {
                if(!home.NearHall(position)&&!home.PrivateFloor(surface))continue;
                if(HasInvitation(player,home.Id,tick))return PalaceHint.Invited;
                foreach(var s in staff)
                    if(stewards.TryGetValue(s.id,out var assigned)&&assigned.Id==home.Id&&
                       CanRequest(player,s.id,surface,position,s.surface,s.position))return PalaceHint.Request;
                if(surface==home.Ground||home.PrivateFloor(surface))return PalaceHint.Restricted;
            }
            return PalaceHint.None;
        }
        public void Revoke(int player)
        {
            foreach(var key in invitations.Keys.Where(k=>k.player==player).ToArray())invitations.Remove(key);
        }
        public void Reset()=>invitations.Clear();
    }
}
