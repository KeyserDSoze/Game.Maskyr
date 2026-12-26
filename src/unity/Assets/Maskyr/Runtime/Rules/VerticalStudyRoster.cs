#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // A civilian who works a market stall or a shop (StallId 0): fixed post, fixed facing,
    // never joins a conversation and cannot be shoved away.
    public readonly struct VerticalKeeper
    {
        public readonly int Ordinal,StallId;
        public readonly float FacingX,FacingZ;
        public VerticalKeeper(int ordinal,int stallId,float facingX,float facingZ)
        {Ordinal=ordinal;StallId=stallId;FacingX=facingX;FacingZ=facingZ;}
    }
    // A public starting pose on a supported surface. Members remain eligible
    // for the same social interactions as every other civilian.
    public readonly struct VerticalSceneMember
    {
        public readonly int Ordinal,Surface;
        public readonly float FacingX,FacingZ;
        public VerticalSceneMember(int ordinal,int surface,float facingX,float facingZ)
        {Ordinal=ordinal;Surface=surface;FacingX=facingX;FacingZ=facingZ;}
    }
    // Where a member of a household walks on the floor where they start, how long
    // they pause at each stop and what they look at there.
    public readonly struct VerticalRounds
    {
        public readonly int Ordinal,Rest;
        public readonly SpatialPoint Look;
        public readonly SpatialPoint[] Stops;
        // The bed they make for as the light goes, if they keep early hours.
        public readonly SpatialPoint? Night;
        public VerticalRounds(int ordinal,int rest,SpatialPoint look,params SpatialPoint[] stops)
        {Ordinal=ordinal;Rest=rest;Look=look;Stops=stops;Night=null;}
        public VerticalRounds(int ordinal,int rest,SpatialPoint look,SpatialPoint[] stops,SpatialPoint? night)
        {Ordinal=ordinal;Rest=rest;Look=look;Stops=stops;Night=night;}
    }
    // A townsman who steals at a counter, gets away as a player would, by a hoist or up a wall
    // and over the roofs, puts the takings away at home and stays there.
    public readonly struct VerticalThief
    {
        public readonly int Ordinal,FirstRoof,HomeRoof,Home;
        public readonly bool Hoist;
        public readonly SpatialPoint Mark,Victim,Safe;
        public readonly SpatialPoint[] Stays;
        public VerticalThief(int ordinal,SpatialPoint mark,SpatialPoint victim,bool hoist,int firstRoof,int homeRoof,int home,
            SpatialPoint safe,SpatialPoint[] stays)
        {Ordinal=ordinal;Mark=mark;Victim=victim;Hoist=hoist;FirstRoof=firstRoof;HomeRoof=homeRoof;Home=home;Safe=safe;Stays=stays;}
    }
    // A civilian whose role shows: a shopkeeper, a lord, a guard or the preacher.
    public readonly struct VerticalRoleLook
    {
        public readonly int Ordinal,Look;
        public VerticalRoleLook(int ordinal,int look){Ordinal=ordinal;Look=look;}
    }
    // A guard who keeps the open portal of a palace and is asked for the way in.
    public readonly struct VerticalDoorman
    {
        public readonly int Ordinal,Door;
        public VerticalDoorman(int ordinal,int door){Ordinal=ordinal;Door=door;}
    }
    // Spawn, crowd and patrol data travel with the district so a new map never inherits another map's coordinates.
    public sealed class VerticalRoster
    {
        public SpatialSpawn[] Spawns{get;}
        public SpatialPoint[] Civilians{get;}
        public int[][] Groups{get;}
        public SpatialPoint[] Patrol{get;}
        public VerticalKeeper[] Keepers{get;}
        public VerticalSceneMember[] SceneMembers{get;}
        public VerticalRounds[] Rounds{get;}
        public VerticalRoleLook[] RoleLooks{get;}
        public VerticalTradeHolder[] Trades{get;}
        // Which walk surface each civilian starts on, for maps with more than streets.
        public int[] CivilianSurfaces{get;}
        // What the city can do; each match draws its programme from these.
        public VerticalCityScene[] Scenes{get;}
        // Those on rounds in the streets who stop for company when they meet.
        public int[] Sociable{get;}
        public VerticalThief[] Thieves{get;}
        public VerticalDoorman[] Doormen{get;}
        // Those who live behind street doors that are all locked at night.
        public int[] Sealed{get;}
        public VerticalRoster(SpatialSpawn[] spawns,SpatialPoint[] civilians,int[][] groups,SpatialPoint[] patrol,VerticalKeeper[]? keepers=null,VerticalSceneMember[]? sceneMembers=null,VerticalRounds[]? rounds=null,VerticalRoleLook[]? roleLooks=null,VerticalTradeHolder[]? trades=null,int[]? civilianSurfaces=null,VerticalCityScene[]? scenes=null,int[]? sociable=null,VerticalThief[]? thieves=null,VerticalDoorman[]? doormen=null,int[]? sealedIn=null)
        {
            Sealed=sealedIn??Array.Empty<int>();
            Doormen=doormen??Array.Empty<VerticalDoorman>();
            Thieves=thieves??Array.Empty<VerticalThief>();
            Sociable=sociable??Array.Empty<int>();
            Scenes=scenes??Array.Empty<VerticalCityScene>();
            CivilianSurfaces=civilianSurfaces??Array.Empty<int>();
            Trades=trades??Array.Empty<VerticalTradeHolder>();
            Rounds=rounds??Array.Empty<VerticalRounds>();
            RoleLooks=roleLooks??Array.Empty<VerticalRoleLook>();
            Keepers=keepers??Array.Empty<VerticalKeeper>();
            SceneMembers=sceneMembers??Array.Empty<VerticalSceneMember>();
            Spawns=spawns??throw new ArgumentNullException(nameof(spawns));
            Civilians=civilians??throw new ArgumentNullException(nameof(civilians));
            Groups=groups??throw new ArgumentNullException(nameof(groups));
            Patrol=patrol??throw new ArgumentNullException(nameof(patrol));
        }
    }
    public static class VerticalStudyRoster
    {
        public static SpatialSpawn[] Spawns()=>new[]{new SpatialSpawn(1,new SpatialPoint(-18,-10,0)),
            new SpatialSpawn(2,new SpatialPoint(18,-10,0)),new SpatialSpawn(3,new SpatialPoint(-18,10,0)),new SpatialSpawn(4,new SpatialPoint(18,10,0))};
        public static int[][] GroupOrdinals()=>new[]{new[]{1,2,3,4},new[]{5,6,7,8},new[]{9,10},new[]{13,14,15,16},new[]{17,18}};
        public static SpatialPoint[] Patrol()=>new[]
        {
            new SpatialPoint(-22,-12,0),new SpatialPoint(-12,-12,0),new SpatialPoint(0,-12,0),
            new SpatialPoint(12,-12,0),new SpatialPoint(22,-12,0),new SpatialPoint(22,12,0),
            new SpatialPoint(12,12,0),new SpatialPoint(0,12,0),new SpatialPoint(-12,12,0),new SpatialPoint(-22,12,0)
        };
        public static VerticalRoster Study()=>new VerticalRoster(Spawns(),Civilians(),GroupOrdinals(),Patrol());
        public static SpatialPoint[] Civilians()
        {
            var points=new SpatialPoint[24];
            var groups=GroupOrdinals();
            var centers=new[]{new SpatialPoint(-16,-19,0),new SpatialPoint(0,-19,0),new SpatialPoint(-8,-12,0),
                new SpatialPoint(16,-19,0),new SpatialPoint(8,-12,0)};
            for(int g=0;g<groups.Length;g++)
                for(int i=0;i<groups[g].Length;i++)
                    points[groups[g][i]]=new SpatialPoint(centers[g].X+(i%2==0?-.8f:.8f),
                        centers[g].Z+(groups[g].Length==2?0:i<2?-.8f:.8f),0);
            points[0]=new SpatialPoint(-10,-7,0);points[12]=new SpatialPoint(10,-7,0);
            points[11]=new SpatialPoint(-20,-19,0);points[19]=new SpatialPoint(20,-19,0);
            points[20]=new SpatialPoint(-8,-16,0);points[21]=new SpatialPoint(8,-16,0);
            points[22]=new SpatialPoint(-24,-8,0);points[23]=new SpatialPoint(24,-8,0);
            return points;
        }
        // Piazza district: crowd gathers around the fountain and in the four access streets.
        public static VerticalRoster Piazza(IReadOnlyList<VerticalProp> props,IReadOnlyList<VerticalRoom>? rooms=null,
            IReadOnlyList<SpatialBox>? boxes=null)
        {
            var groups=new[]{new[]{5,6,7,8,9},new[]{10,11,13},new[]{14,15},new[]{16,17,18,19}};
            var centers=new[]{new SpatialPoint(9,4,0),new SpatialPoint(0,-9,0),
                new SpatialPoint(-4,9,0),new SpatialPoint(6,-9.5f,0)};
            var points=new SpatialPoint[24];
            for(int g=0;g<groups.Length;g++)
                for(int i=0;i<groups[g].Length;i++)
                {
                    double angle=(i*2*Math.PI/groups[g].Length)+(g*.63);
                    float radius=groups[g].Length==2 ? .85f : groups[g].Length==3 ? 1f : 1.2f;
                    points[groups[g][i]]=new SpatialPoint(centers[g].X+radius*(float)Math.Cos(angle),
                        centers[g].Z+radius*(float)Math.Sin(angle),0);
                }
            // Ordinals 0 and 12 guard the two palace doors.
            points[0]=new SpatialPoint(-7.3f,18.3f,0);points[12]=new SpatialPoint(7.3f,18.3f,0);
            points[11]=new SpatialPoint(-7.6f,20.6f,VerticalPalazzo.Upper);points[19]=new SpatialPoint(7.4f,26.4f,3);

            // The speaker stands on the existing climbable crate platform.
            // Listeners remain on the street and face the speaker.
            var platform=props.Single(p=>p.Id==4&&p.Kind=="crate");
            points[1]=new SpatialPoint(platform.X,platform.Z-.5f,platform.Height);
            points[2]=new SpatialPoint(-7.3f,-10.7f,0);
            points[3]=new SpatialPoint(-5.3f,-10.2f,0);
            points[4]=new SpatialPoint(-3.8f,-11.2f,0);
            var scene=new List<VerticalSceneMember>{new VerticalSceneMember(1,platform.SurfaceId,0,1)};
            scene.Add(new VerticalSceneMember(11,12,0,-1));
            scene.Add(new VerticalSceneMember(19,22,0,-1));

            // Ordinals 20-23 are the stall keepers, one per stall, standing 1.5 m behind the counter.
            var keepers=new List<VerticalKeeper>();
            int ordinal=20;
            foreach(var stall in props.Where(p=>p.Kind=="stall").OrderBy(p=>p.Id))
            {
                points[ordinal]=new SpatialPoint(stall.X-stall.FaceX*1.5f,stall.Z-stall.FaceZ*1.5f,0);
                keepers.Add(new VerticalKeeper(ordinal,stall.Id,stall.FaceX,stall.FaceZ));ordinal++;
            }
            var crowd=points.ToList();
            if(rooms!=null&&boxes!=null)
                foreach(var room in rooms.OrderBy(r=>r.Block))
                {
                    keepers.Add(new VerticalKeeper(crowd.Count,0,room.NormalX,room.NormalZ));
                    crowd.Add(ShopPost(room,boxes));
                }
            // The lord of the noble house and his servants stay on their own floors.
            var rounds=new List<VerticalRounds>
            {
                new VerticalRounds(11,180,new SpatialPoint(-9,18,VerticalPalazzo.Upper),
                    new SpatialPoint(-13,20.4f,VerticalPalazzo.Upper),new SpatialPoint(-10.4f,20.9f,VerticalPalazzo.Upper),points[11]),
                new VerticalRounds(19,210,new SpatialPoint(9,25,3),new SpatialPoint(9.65f,26.4f,3),new SpatialPoint(7.4f,26.4f,3))
            };
            void Servant(SpatialPoint start,int surface,int rest,SpatialPoint look,params SpatialPoint[] stops)
            {
                int servant=crowd.Count;
                crowd.Add(start);
                scene.Add(new VerticalSceneMember(servant,surface,0,-1));
                rounds.Add(new VerticalRounds(servant,rest,look,stops));
            }
            if(rooms!=null&&boxes!=null)
            {
                // The cook works between the hearth and the storeroom; the maid keeps the noble floor.
                var cook=new SpatialPoint(-13.1f,22.2f,0);
                Servant(cook,VerticalPalazzo.Ground,120,new SpatialPoint(-14.4f,22.1f,0),
                    new SpatialPoint(-13.2f,20.4f,0),new SpatialPoint(-12.6f,25.4f,0),cook);
                var maid=new SpatialPoint(-10.5f,23.6f,VerticalPalazzo.Upper);
                Servant(maid,VerticalPalazzo.UpperSurface,150,new SpatialPoint(-4.2f,23.3f,VerticalPalazzo.Upper),
                    new SpatialPoint(-5.2f,21.4f,VerticalPalazzo.Upper),maid);
            }
            var spawns=new[]{new SpatialSpawn(1,new SpatialPoint(-12,-8,0)),new SpatialSpawn(2,new SpatialPoint(12,-8,0)),
                new SpatialSpawn(3,new SpatialPoint(-12,8,0)),new SpatialSpawn(4,new SpatialPoint(12,8,0))};
            var patrol=new[]{new SpatialPoint(-15,-11,0),new SpatialPoint(-8,-11,0),new SpatialPoint(0,-11,0),
                new SpatialPoint(8,-11,0),new SpatialPoint(15,-11,0),new SpatialPoint(15,11,0),
                new SpatialPoint(8,11,0),new SpatialPoint(0,11,0),new SpatialPoint(-8,11,0),new SpatialPoint(-15,11,0)};
            // The preacher, the two palace guards, their lords and everyone who keeps a shop or stall.
            var looks=new List<VerticalRoleLook>
            {
                new VerticalRoleLook(1,VerticalAvatarCatalog.PreacherLook),
                new VerticalRoleLook(0,VerticalAvatarCatalog.GuardLook),new VerticalRoleLook(12,VerticalAvatarCatalog.GuardLook),
                new VerticalRoleLook(11,VerticalAvatarCatalog.LordLook),new VerticalRoleLook(19,VerticalAvatarCatalog.LordLook)
            };
            for(int i=0;i<keepers.Count;i++)
                looks.Add(new VerticalRoleLook(keepers[i].Ordinal,i%2==0?VerticalAvatarCatalog.KeeperLook:VerticalAvatarCatalog.ShopwomanLook));
            // Everyone else walks the city with a trade, whatever they look like. The preacher's first listeners are devout.
            var walkers=new List<int>{5,6,7,8,9,10,13,14,15,16,17,18};
            foreach(var (x,z) in new[]{(-22f,16f),(22f,16f),(20f,14f),(2f,14f),(-14f,12f),(14f,12f),
                (-14f,-4f),(10f,-4f),(-22f,-14f),(22f,-14f),(-22f,-18f),(2f,8f)})
            {walkers.Add(crowd.Count);crowd.Add(new SpatialPoint(x,z,0));}
            var order=new[]{VerticalTrade.Shopper,VerticalTrade.WaterCarrier,VerticalTrade.Porter,VerticalTrade.Messenger,
                VerticalTrade.Patron,VerticalTrade.Artisan,VerticalTrade.Idler};
            var trades=new List<VerticalTradeHolder>();
            for(int listener=2;listener<=4;listener++)trades.Add(new VerticalTradeHolder(listener,VerticalTrade.Devout));
            for(int i=0;i<walkers.Count;i++)trades.Add(new VerticalTradeHolder(walkers[i],order[i%order.Length]));
            return new VerticalRoster(spawns,crowd.ToArray(),groups,patrol,keepers.ToArray(),scene.ToArray(),rounds.ToArray(),looks.ToArray(),trades.ToArray());
        }
        // Behind the working furniture, beyond the stair, in sight of the door.
        private static SpatialPoint ShopPost(VerticalRoom room,IReadOnlyList<SpatialBox> boxes)
        {
            float tx=-room.NormalZ,tz=room.NormalX;
            foreach(float depth in new[]{6.9f,6.6f,7.2f})
                foreach(float along in new[]{.2f,1.2f,-.8f,2.2f,-1.8f,3.2f,-2.8f})
                {
                    var p=new SpatialPoint(room.DoorX+tx*along-room.NormalX*depth,room.DoorZ+tz*along-room.NormalZ*depth,0);
                    if(p.X<room.MinX+.5f||p.X>room.MaxX-.5f||p.Z<room.MinZ+.5f||p.Z>room.MaxZ-.5f)continue;
                    if(!boxes.Any(box=>SpatialBlockoutWorld.Segment(p,p,box,SpatialBlockoutWorld.Radius+.1f,SpatialBlockoutWorld.Height)))return p;
                }
            throw new InvalidOperationException($"No free post in the shop of block {room.Block}.");
        }
    }
}
