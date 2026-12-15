namespace Maskyr.Rules
{
    public static class VerticalStudyRoster
    {
        public static SpatialSpawn[] Spawns()=>new[]{new SpatialSpawn(1,new SpatialPoint(-18,-10,0)),
            new SpatialSpawn(2,new SpatialPoint(18,-10,0)),new SpatialSpawn(3,new SpatialPoint(-18,10,0)),new SpatialSpawn(4,new SpatialPoint(18,10,0))};
        public static SpatialPoint[] Civilians()
        {
            var points=new System.Collections.Generic.List<SpatialPoint>();
            for(int i=0;i<6;i++)for(int j=0;j<4;j++)points.Add(new SpatialPoint(-15+i*6,-20+j*2,0));
            return points.ToArray();
        }
    }
}
