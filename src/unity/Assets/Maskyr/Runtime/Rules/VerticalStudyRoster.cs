#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // A civilian who works a market stall: fixed post, fixed facing, never joins a conversation.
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
    // Spawn, crowd and patrol data travel with the district so a new map never inherits another map's coordinates.
    public sealed class VerticalRoster
    {
        public SpatialSpawn[] Spawns{get;}
        public SpatialPoint[] Civilians{get;}
        public int[][] Groups{get;}
        public SpatialPoint[] Patrol{get;}
        public VerticalKeeper[] Keepers{get;}
        public VerticalSceneMember[] SceneMembers{get;}
        public VerticalRoster(SpatialSpawn[] spawns,SpatialPoint[] civilians,int[][] groups,SpatialPoint[] patrol,VerticalKeeper[]? keepers=null,VerticalSceneMember[]? sceneMembers=null)
        {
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
        public static VerticalRoster Piazza(IReadOnlyList<VerticalProp> props)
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
            points[0]=new SpatialPoint(-9,16.5f,0);points[12]=new SpatialPoint(9,16.5f,0);
            points[11]=new SpatialPoint(-7.4f,26.4f,3);points[19]=new SpatialPoint(7.4f,26.4f,3);
            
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
            for(int listener=2;listener<=4;listener++)
            {
                float dx=points[1].X-points[listener].X,dz=points[1].Z-points[listener].Z;
                float length=(float)Math.Sqrt(dx*dx+dz*dz);
                scene.Add(new VerticalSceneMember(listener,1,dx/length,dz/length));
            }

            // Ordinals 20-23 are the stall keepers, one per stall, standing 1.5 m behind the counter.
            var keepers=new List<VerticalKeeper>();
            int ordinal=20;
            foreach(var stall in props.Where(p=>p.Kind=="stall").OrderBy(p=>p.Id))
            {
                points[ordinal]=new SpatialPoint(stall.X-stall.FaceX*1.5f,stall.Z-stall.FaceZ*1.5f,0);
                keepers.Add(new VerticalKeeper(ordinal,stall.Id,stall.FaceX,stall.FaceZ));ordinal++;
            }
            var spawns=new[]{new SpatialSpawn(1,new SpatialPoint(-12,-8,0)),new SpatialSpawn(2,new SpatialPoint(12,-8,0)),
                new SpatialSpawn(3,new SpatialPoint(-12,8,0)),new SpatialSpawn(4,new SpatialPoint(12,8,0))};
            var patrol=new[]{new SpatialPoint(-15,-11,0),new SpatialPoint(-8,-11,0),new SpatialPoint(0,-11,0),
                new SpatialPoint(8,-11,0),new SpatialPoint(15,-11,0),new SpatialPoint(15,11,0),
                new SpatialPoint(8,11,0),new SpatialPoint(0,11,0),new SpatialPoint(-8,11,0),new SpatialPoint(-15,11,0)};
            return new VerticalRoster(spawns,points,groups,patrol,keepers.ToArray(),scene.ToArray());
        }
    }
}
