using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    // A ground-floor fixture shared by collision and presentation.
    public readonly struct VerticalShopFixture
    {
        public readonly int Block,Yaw;
        public readonly string Kind;
        public readonly SpatialPoint Center,Size;
        public VerticalShopFixture(int block,string kind,SpatialPoint center,SpatialPoint size,int yaw)
        {Block=block;Kind=kind;Center=center;Size=size;Yaw=yaw;}
    }

    internal static class VerticalShopInteriors
    {
        internal static List<VerticalShopFixture> Build(IReadOnlyList<VerticalRoom> rooms,List<SpatialBox> boxes)
        {
            var result=new List<VerticalShopFixture>();
            foreach(var r in rooms)
            {
                float h=r.Width/2,tx=-r.NormalZ,tz=r.NormalX;
                int yaw=r.NormalX==1?90:r.NormalX==-1?270:r.NormalZ==1?180:0;
                // Local u follows the facade, v runs into the room.
                void Place(string kind,float u,float v,float width,float depth,float height,int turn=0)
                {
                    float x=r.DoorX+tx*u-r.NormalX*v,z=r.DoorZ+tz*u-r.NormalZ*v;
                    var center=new SpatialPoint(x,z,height/2);
                    var size=new SpatialPoint(Math.Abs(tx)*width+Math.Abs(r.NormalX)*depth,
                        Math.Abs(tz)*width+Math.Abs(r.NormalZ)*depth,height);
                    result.Add(new VerticalShopFixture(r.Block,kind,center,size,(yaw+turn)%360));
                    boxes.Add(new SpatialBox(center,size));
                }
                float offset=(r.Block/4%3-1)*.32f;
                float depthShift=(r.Block/4%2==0?-.25f:.25f);
                float rearWidth=Math.Min(3.8f,r.Width-2.1f),rearU=.85f;
                // A narrow room shares its width with the stair: working furniture
                // turns lengthwise toward the far wall and leaves a walkable aisle.
                bool narrow=r.Width<7;
                void Work(string kind,float u,float v,float width,float depth,float height,float narrowU)
                {
                    if(narrow)Place(kind,narrowU,v,depth,width,height,90);
                    else Place(kind,u,v,width,depth,height);
                }
                switch(r.Kind)
                {
                    case 0:
                        Work("communal_table",1f+offset,4.4f+depthShift,2.6f,.9f,.86f,1.8f);
                        if(narrow)
                        {
                            Place("bench",1.05f,4.4f+depthShift,.35f,2.5f,.48f,90);
                            Place("bench",2.55f,4.4f+depthShift,.35f,2.5f,.48f,90);
                        }
                        else
                        {
                            Place("bench",1f+offset,2.9f,2.5f,.35f,.48f);
                            Place("bench",1f+offset,5.9f,2.5f,.35f,.48f);
                        }
                        Place("tavern_barrel",h-.65f,6.65f,.85f,.85f,.95f);
                        Place("serving_shelf",rearU,8.0f,rearWidth,.7f,1.9f);
                        break;
                    case 1:
                        Place("apothecary_cabinet",rearU,8.0f,rearWidth,.7f,2.55f);
                        Work("preparation_table",1f+offset,4.1f+depthShift,2.2f,.9f,.9f,1.3f);
                        Place("herb_rack",h-.48f,4.5f,.65f,2.4f,2.2f);
                        break;
                    case 2:
                        Work("loom",1f+offset,4.25f+depthShift,2.4f,1.25f,2.05f,2.2f);
                        Place("cloth_rack",rearU,8.0f,rearWidth,.7f,2.15f);
                        Place("cutting_table",h-.65f,6.6f,.85f,1.8f,.9f);
                        break;
                    case 3:
                        Work("pottery_wheel",1f+offset,4.1f+depthShift,1.35f,1.2f,1.05f,1.9f);
                        Place("kiln",h-1.0f,7.65f,1.8f,1.5f,2.6f);
                        Place("drying_rack",-h+2.55f,8.0f,1.5f,.7f,2.15f);
                        break;
                }
            }
            return result;
        }
    }
}
