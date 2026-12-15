namespace Maskyr.Rules
{
    public static class VerticalStudyRoster
    {
        public static SpatialSpawn[] Spawns()=>new[]{new SpatialSpawn(1,new SpatialPoint(-18,-10,0)),
            new SpatialSpawn(2,new SpatialPoint(18,-10,0)),new SpatialSpawn(3,new SpatialPoint(-18,10,0)),new SpatialSpawn(4,new SpatialPoint(18,10,0))};
        public static int[][] GroupOrdinals()=>new[]{new[]{1,2,3,4},new[]{5,6,7,8},new[]{9,10},new[]{13,14,15,16},new[]{17,18}};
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
    }
}
