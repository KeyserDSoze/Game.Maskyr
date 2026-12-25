using System;
using System.Collections.Generic;
using System.Linq;

#nullable enable
namespace Maskyr.Rules
{
    public enum VerticalActivity {Work,Browse,Kneel,Drink,Sit,Sleep}

    // Where a body can stand to use a piece of furniture. It is public layout data: the client
    // animates anyone who stands there, so it says nothing about who controls a body.
    public readonly struct VerticalActivitySpot
    {
        public readonly int Surface;
        public readonly SpatialPoint Stand;
        public readonly float FaceX,FaceZ;
        public readonly VerticalActivity Kind;
        // Of a bed only: the middle of the place to lie and which way the head goes.
        public readonly float LieX,LieZ,HeadX,HeadZ;
        public VerticalActivitySpot(int surface,SpatialPoint stand,float faceX,float faceZ,VerticalActivity kind,
            float lieX=0,float lieZ=0,float headX=0,float headZ=0)
        {Surface=surface;Stand=stand;FaceX=faceX;FaceZ=faceZ;Kind=kind;LieX=lieX;LieZ=lieZ;HeadX=headX;HeadZ=headZ;}
    }

    internal static class VerticalActivities
    {
        private const float Standoff=.47f;
        private static VerticalActivity? Use(string kind)=>kind switch
        {
            "loom" or "pottery_wheel" or "cutting_table" or "preparation_table" or "kitchen_table" or "desk" or
                "crate" or "wagon"=>VerticalActivity.Work,
            "drying_rack" or "cloth_rack" or "herb_rack" or "apothecary_cabinet" or "serving_shelf" or "shelves" or
                "wardrobe" or "weapon_rack" or "stall"=>VerticalActivity.Browse,
            "kiln" or "tavern_barrel" or "barrel" or "chest" or "cassone" or "hearth"=>VerticalActivity.Kneel,
            "table" or "table_long" or "communal_table" or "banquet_table" or "fountain"=>VerticalActivity.Drink,
            _=>null
        };
        public static List<VerticalActivitySpot> Build(VerticalDistrict district)
        {
            var spots=new List<VerticalActivitySpot>();
            var floors=district.Surfaces.ToDictionary(s=>s.Id,s=>s.Height);
            void Offer(string kind,int surface,float x,float z,float sizeX,float sizeZ,params (float X,float Z)[] sides)
            {
                var use=Use(kind);
                if(use==null||!floors.TryGetValue(surface,out float floor))return;
                foreach(var (nx,nz) in sides)
                {
                    float reach=(nx!=0?sizeX:sizeZ)/2+Standoff;
                    var stand=new SpatialPoint(x+nx*reach,z+nz*reach,floor);
                    if(!district.Map.Contains(surface,stand)||!district.ClearForBody(stand,stand))continue;
                    spots.Add(new VerticalActivitySpot(surface,stand,0f-nx,0f-nz,use.Value));return;
                }
            }
            // The long sides come first: that is where people work.
            (float,float)[] Around(SpatialPoint size)=>size.X>=size.Z?
                new[]{(0f,1f),(0f,-1f),(1f,0f),(-1f,0f)}:new[]{(1f,0f),(-1f,0f),(0f,1f),(0f,-1f)};
            foreach(var f in district.ShopFixtures)Offer(f.Kind,1,f.Center.X,f.Center.Z,f.Size.X,f.Size.Z,Around(f.Size));
            foreach(var f in district.StoreyFurniture)Offer(f.Kind,f.Surface,f.Center.X,f.Center.Z,f.Size.X,f.Size.Z,Around(f.Size));
            if(district.Palazzo!=null)
                foreach(var f in district.Palazzo.Furniture)Offer(f.Kind,f.Surface,f.Center.X,f.Center.Z,f.Size.X,f.Size.Z,Around(f.Size));
            // The piazza's furniture already faces into its room.
            if(district.Piazza!=null)spots.AddRange(district.Piazza.Spots);
            // Customers stand on the open side of a market stall, facing its keeper. The fountain,
            // loose crates and the wagon are used from any side; the preacher's crate is taken.
            foreach(var p in district.Props)
            {
                if(district.Roster.SceneMembers.Any(m=>m.Surface==p.SurfaceId))continue;
                if(p.FaceX!=0||p.FaceZ!=0)Offer(p.Kind,1,p.X,p.Z,p.SizeX,p.SizeZ,(p.FaceX,p.FaceZ));
                else foreach(var side in new[]{(0f,1f),(0f,-1f),(1f,0f),(-1f,0f)})Offer(p.Kind,1,p.X,p.Z,p.SizeX,p.SizeZ,side);
            }
            return spots;
        }
    }
}
