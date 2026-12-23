using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

// Furniture offers places to use it, and townsfolk walk up and do so (#272).
public sealed class VerticalActivityTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreateV3();

    [Fact]
    public void FurnitureOffersAPlaceToStandAndUseIt()
    {
        Assert.True(District.Activities.Count>=80,$"only {District.Activities.Count} spots");
        Assert.Equal(4,District.Activities.Select(a=>a.Kind).Distinct().Count());
        foreach(var spot in District.Activities)
        {
            Assert.True(District.Map.Contains(spot.Surface,spot.Stand));
            Assert.True(District.ClearForBody(spot.Stand,spot.Stand));
            Assert.Equal(1f,Math.Abs(spot.FaceX)+Math.Abs(spot.FaceZ));
            var ahead=new SpatialPoint(spot.Stand.X+spot.FaceX*.7f,spot.Stand.Z+spot.FaceZ*.7f,spot.Stand.Height);
            Assert.False(District.ClearForBody(spot.Stand,ahead),"nothing to use in front");
        }
    }

    [Fact]
    public void TownsfolkWalkUpAndUseTheFurniture()
    {
        var arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),"deathmatch",3,
            District.Roster.Spawns,District.Roster.Civilians,movingCrowd:true,catalogSize:8);
        var spots=District.Activities;
        var time=new Dictionary<(int body,int spot),int>();
        for(int tick=0;tick<5400;tick++)
        {
            arena.Step();
            foreach(var body in arena.PublicSnapshot())
            {
                if(!body.Visible||body.Speed>.15f||body.Motion!=TraversalState.Grounded)continue;
                for(int i=0;i<spots.Count;i++)
                    if(body.Position.Distance(spots[i].Stand)<=.45f&&Math.Abs(body.Position.Height-spots[i].Stand.Height)<.2f&&
                       body.FacingX*spots[i].FaceX+body.FacingZ*spots[i].FaceZ>=.7f)
                        time[(body.EntityId,i)]=time.GetValueOrDefault((body.EntityId,i))+1;
            }
        }
        var used=time.Where(v=>v.Value>=90).Select(v=>v.Key).ToArray();
        Assert.True(used.Select(u=>u.spot).Distinct().Count()>=15,$"{used.Select(u=>u.spot).Distinct().Count()} spots used");
        Assert.True(used.Select(u=>u.body).Distinct().Count()>=10,$"{used.Select(u=>u.body).Distinct().Count()} people");
    }

    [Fact]
    public void ShopkeepersWorkAtTheirOwnFurnitureAndReturnToTheDoor()
    {
        var r=District.Roster;
        var arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),"deathmatch",5,
            r.Spawns,r.Civilians,movingCrowd:true,catalogSize:8);
        var shops=r.Keepers.Where(k=>k.StallId==0).Select(k=>
        {
            var post=r.Civilians[k.Ordinal];
            return (Id:arena.PublicSnapshot().Single(b=>b.Position.Distance(post)<.01f).EntityId,Post:post,Keeper:k,
                Room:District.Rooms.Single(o=>post.X>o.MinX&&post.X<o.MaxX&&post.Z>o.MinZ&&post.Z<o.MaxZ));
        }).ToArray();
        var working=new Dictionary<int,int>();var returned=new HashSet<int>();
        for(int tick=0;tick<3600;tick++)
        {
            arena.Step();
            var bodies=arena.PublicSnapshot().ToDictionary(b=>b.EntityId);
            foreach(var shop in shops)
            {
                var body=bodies[shop.Id];
                Assert.InRange(body.Position.X,shop.Room.MinX,shop.Room.MaxX);
                Assert.InRange(body.Position.Z,shop.Room.MinZ,shop.Room.MaxZ);
                if(body.Speed>.15f)continue;
                if(District.Activities.Any(a=>body.Position.Distance(a.Stand)<=.45f&&Math.Abs(a.Stand.Height)<.2f&&
                    body.FacingX*a.FaceX+body.FacingZ*a.FaceZ>=.7f))working[shop.Id]=working.GetValueOrDefault(shop.Id)+1;
                else if(working.GetValueOrDefault(shop.Id)>=90&&body.Position.Distance(shop.Post)<=.15f&&
                    body.FacingX*shop.Keeper.FacingX+body.FacingZ*shop.Keeper.FacingZ>=.99f)returned.Add(shop.Id);
            }
        }
        Assert.Equal(shops.Length,shops.Count(s=>working.GetValueOrDefault(s.Id)>=90));
        Assert.Equal(shops.Length,returned.Count);
    }

    [Fact]
    public void TheServantsWorkAtTheFurnitureOfTheirFloor()
    {
        var r=District.Roster;
        var arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),"deathmatch",19,
            r.Spawns,r.Civilians,movingCrowd:true,catalogSize:8);
        var servants=r.SceneMembers.Where(m=>m.Ordinal>=24).ToDictionary(
            m=>arena.PublicSnapshot().Single(b=>b.Position.Distance(r.Civilians[m.Ordinal])<.01f).EntityId,m=>m.Surface);
        Assert.Equal(2,servants.Count);
        var time=new Dictionary<(int body,int spot),int>();
        for(int tick=0;tick<3600;tick++)
        {
            arena.Step();
            foreach(var body in arena.PublicSnapshot().Where(b=>servants.ContainsKey(b.EntityId)&&b.Speed<=.15f))
                for(int i=0;i<District.Activities.Count;i++)
                {
                    var a=District.Activities[i];
                    if(a.Surface==servants[body.EntityId]&&body.Position.Distance(a.Stand)<=.45f&&
                       body.FacingX*a.FaceX+body.FacingZ*a.FaceZ>=.7f)
                        time[(body.EntityId,i)]=time.GetValueOrDefault((body.EntityId,i))+1;
                }
        }
        foreach(var id in servants.Keys)
            Assert.True(time.Count(t=>t.Key.body==id&&t.Value>=90)>=2,$"surface {servants[id]}");
    }
}
