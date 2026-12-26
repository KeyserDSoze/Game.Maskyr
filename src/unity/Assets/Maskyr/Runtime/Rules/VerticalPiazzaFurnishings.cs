#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Furniture stands against the walls and in the quarters of a room; the ways between
    // doors, stairs and every other way in or out are kept free.
    internal sealed partial class PiazzaBuilder
    {
        private const float Walk=.75f,DoorClear=1.35f,FrontClear=1f,InnerClear=.75f,WindowClear=1.15f,Reach=.56f,Berth=SpatialBlockoutWorld.Radius+.15f;
        private static readonly Dictionary<string,(float W,float D,float H)> Sizes=new()
        {
            {"hearth",(2.2f,.7f,2.2f)},{"preparation_table",(1.8f,.8f,.9f)},{"kitchen_table",(2f,1f,.85f)},
            {"shelves",(1.6f,.45f,2f)},{"barrel",(.8f,.8f,1f)},{"cassone",(1.4f,.55f,.65f)},{"sacks",(1.2f,.8f,.8f)},
            {"chest",(1f,.55f,.6f)},{"crate",(1f,1f,.9f)},{"desk",(1.5f,.75f,.8f)},{"weapon_rack",(1.6f,.45f,1.8f)},
            {"bench",(1.8f,.45f,.5f)},{"settle",(2.5f,.65f,1.1f)},{"bed",(2.1f,1.7f,1f)},{"cot",(1.9f,.9f,.6f)},{"table",(1.5f,.9f,.8f)},
            {"manger",(2f,.7f,.9f)},{"hay",(1.4f,1.2f,1.1f)},{"carriage",(3f,1.6f,1.8f)},{"washtub",(1.1f,1f,.7f)},
            {"serving_shelf",(2f,.55f,1.4f)},{"banquet_table",(3.2f,1.2f,.85f)},{"table_long",(2.6f,1f,.8f)},
            {"statue",(.8f,.8f,1.9f)},{"bookcase",(1.8f,.45f,2.2f)},{"lectern",(.7f,.6f,1.2f)},{"throne",(1.4f,.9f,1.8f)},
            {"harpsichord",(2.2f,1f,1f)},{"lute_stand",(.6f,.6f,1.2f)},{"loom",(1.8f,.9f,1.6f)},
            {"cloth_rack",(1.6f,.5f,1.7f)},{"cutting_table",(2f,1f,.9f)},{"wardrobe",(1.5f,.65f,2.1f)},
            {"washstand",(.8f,.55f,.9f)},{"mirror",(.8f,.25f,1.8f)},{"prie_dieu",(.7f,.55f,1f)},
            {"tavern_barrel",(1.2f,1f,1.3f)},{"communal_table",(2.4f,1f,.8f)},{"counter",(2.6f,.7f,1.05f)},
            {"drying_rack",(1.8f,.6f,1.6f)},{"kiln",(1.6f,1.2f,1.8f)},{"dye_vat",(1.4f,1.4f,1f)},{"well",(1.6f,1.6f,1f)},
            {"cart",(2.2f,1.2f,1.1f)},{"apothecary_cabinet",(1.6f,.5f,2f)},{"herb_rack",(1.2f,.4f,1.8f)},
            {"planter",(1f,1f,.6f)},{"candelabrum",(.4f,.4f,1.5f)},{"tree",(.7f,.7f,3f)},{"chair",(.7f,.7f,1.2f)},
            {"chimney",(.9f,.9f,1.6f)},{"dormer",(2f,1.4f,1.5f)},{"dovecote",(1.2f,1.2f,1.4f)},{"safe",(.9f,.6f,.75f)},
            // The things of a tenement home, small enough for its small rooms.
            {"cooking_hearth",(1.5f,.55f,2.1f)},{"acquaio",(.85f,.45f,1.5f)},{"desco",(1f,.65f,.75f)},{"stool",(.4f,.4f,.46f)},
            {"madia",(1.2f,.55f,.9f)},{"bread_rack",(1.2f,.4f,1.8f)},{"peels",(.8f,.3f,2.3f)},{"firewood",(1f,.5f,.9f)},
            {"spinning_wheel",(.9f,.5f,1.2f)},{"wool_basket",(.6f,.6f,.6f)},{"skeins",(1.2f,.4f,1.9f)},{"cauldron",(.75f,.75f,.85f)},
            {"dye_jars",(1.1f,.45f,1.3f)},{"cobbler_bench",(1.1f,.55f,.85f)},{"lasts",(1f,.35f,1.7f)},{"hides",(1f,.4f,1.7f)},
            {"linen_basket",(.7f,.6f,.7f)},{"lye_jar",(.55f,.55f,.95f)},{"cradle",(.95f,.55f,.7f)},{"porter_gear",(1f,.4f,1.8f)},
            {"workbench",(1.6f,.6f,.85f)},{"planks",(.8f,.35f,2.4f)},{"loot_table",(1.1f,.7f,.85f)},{"loot_heap",(1f,.7f,.95f)},
            {"rope_coils",(1f,.4f,1.9f)},{"disguises",(1.1f,.35f,1.9f)}
        };
        // Against the walls, then free-standing in the quarters. Listed in the order they claim space.
        private static (string Walls,string Middle) Kit(RoomUse use)=>use switch
        {
            RoomUse.Kitchen=>("hearth,preparation_table,shelves,barrel,cassone,shelves,barrel,sacks,preparation_table,crate","kitchen_table,kitchen_table"),
            RoomUse.Pantry=>("shelves,shelves,barrel,sacks,shelves,barrel,chest,sacks,shelves,barrel","crate,crate"),
            RoomUse.PorterLodge=>("desk,weapon_rack,cot,cassone,bench,barrel,chest,candelabrum","table"),
            RoomUse.Archive=>("bookcase,shelves,bookcase,chest,desk,shelves,bookcase,cassone,lectern","desk,desk"),
            RoomUse.Stable=>("manger,manger,hay,barrel,manger,hay,sacks,crate","hay,hay"),
            RoomUse.CarriageHouse=>("shelves,barrel,crate,chest,barrel,weapon_rack,sacks","carriage,carriage"),
            RoomUse.ServiceRoom=>("shelves,washtub,cassone,bench,barrel,shelves,chest,drying_rack","table,table"),
            RoomUse.WaitingRoom=>("bench,bench,cassone,statue,bench,bench,candelabrum,planter,chest","table"),
            RoomUse.BanquetHall=>("hearth,serving_shelf,cassone,serving_shelf,statue,cassone,candelabrum,candelabrum","banquet_table,banquet_table,banquet_table,banquet_table"),
            RoomUse.GreatHall=>("hearth,settle,cassone,weapon_rack,statue,cassone,bench,candelabrum,weapon_rack,statue,bench","table_long,table_long,statue,statue"),
            RoomUse.Study=>("bookcase,desk,bookcase,chest,lectern,bookcase,cassone,candelabrum","desk,desk"),
            RoomUse.AudienceHall=>("throne,bench,bench,statue,cassone,bench,bench,statue,candelabrum,candelabrum","statue,statue,table"),
            RoomUse.MusicRoom=>("settle,lute_stand,bench,cassone,lute_stand,bench,candelabrum","harpsichord,harpsichord,chair,chair"),
            RoomUse.Library=>("bookcase,bookcase,bookcase,lectern,bookcase,bookcase,lectern,bookcase,bookcase,cassone","desk,desk,lectern"),
            RoomUse.EmbroideryRoom=>("loom,cloth_rack,bench,loom,cloth_rack,chest,shelves","cutting_table,chair,chair"),
            RoomUse.Bedroom=>("bed,wardrobe,cassone,chest,washstand,bench,prie_dieu,mirror","table,chair"),
            RoomUse.GuestRoom=>("bed,bed,wardrobe,chest,washstand,cassone,bench","table"),
            RoomUse.ServantRoom=>("cot,cot,chest,cot,shelves,chest,cot,washstand","table"),
            RoomUse.Wardrobe=>("wardrobe,wardrobe,wardrobe,cloth_rack,wardrobe,chest,wardrobe,cloth_rack,mirror","cassone,cassone"),
            RoomUse.DressingRoom=>("wardrobe,mirror,washstand,wardrobe,cassone,cloth_rack,wardrobe","chair,cassone"),
            RoomUse.ReadingRoom=>("bookcase,desk,bookcase,lectern,bench,bookcase,candelabrum","table,chair"),
            RoomUse.PrivateRoom=>("bed,desk,cassone,prie_dieu,wardrobe,chest,candelabrum","chair"),
            RoomUse.Parlour=>("hearth,settle,cassone,bench,serving_shelf,bench,candelabrum","table,table"),
            RoomUse.WineRoom=>("tavern_barrel,tavern_barrel,tavern_barrel,shelves,tavern_barrel,tavern_barrel,shelves,barrel","barrel,barrel,table"),
            RoomUse.LivingRoom=>("hearth,settle,cassone,shelves,cassone,bench,serving_shelf,candelabrum","table,chair,chair"),
            RoomUse.DiningRoom=>("serving_shelf,cassone,shelves,hearth,bench,candelabrum","table_long,table_long,table_long,table_long"),
            RoomUse.CommonRoom=>("hearth,settle,loom,cassone,shelves,bench,barrel","table,table"),
            RoomUse.Washhouse=>("washtub,washtub,drying_rack,barrel,washtub,drying_rack,barrel,shelves","washtub,washtub"),
            RoomUse.Storeroom=>("shelves,crate,barrel,sacks,shelves,crate,barrel,sacks,shelves,crate","crate,crate,sacks"),
            RoomUse.Attic=>("chest,crate,sacks,drying_rack,chest,crate,barrel,shelves","crate,sacks"),
            RoomUse.Cellar=>("tavern_barrel,tavern_barrel,tavern_barrel,tavern_barrel,crate,sacks,tavern_barrel,shelves","barrel,barrel,crate"),
            RoomUse.Dormitory=>("cot,cot,cot,chest,cot,cot,chest,cot,washstand,cot","cot,cot"),
            RoomUse.MoneyChanger=>("shelves,chest,desk,chest,bench,shelves,cassone,candelabrum","counter,desk"),
            RoomUse.Cashbox=>("chest,chest,shelves,chest,desk,chest,shelves,chest","table"),
            RoomUse.FabricShop=>("cloth_rack,cloth_rack,shelves,cloth_rack,shelves,cloth_rack,chest","cutting_table,counter"),
            RoomUse.Warehouse=>("crate,barrel,sacks,crate,barrel,sacks,crate,shelves,crate,barrel","crate,crate,sacks,crate"),
            RoomUse.BackShop=>("shelves,cassone,barrel,shelves,crate,chest,sacks","table"),
            RoomUse.Entrance=>("bench,statue,cassone,bench,planter,statue,candelabrum,weapon_rack","planter"),
            RoomUse.Tavern=>("hearth,tavern_barrel,bench,tavern_barrel,serving_shelf,tavern_barrel,bench","communal_table,communal_table,communal_table,communal_table"),
            RoomUse.TavernCounter=>("tavern_barrel,serving_shelf,tavern_barrel,serving_shelf,tavern_barrel,shelves,barrel","counter,table"),
            RoomUse.TavernTables=>("bench,barrel,bench,tavern_barrel,serving_shelf,bench","communal_table,communal_table,communal_table,communal_table"),
            RoomUse.Bakery=>("kiln,sacks,shelves,preparation_table,sacks,shelves,sacks,barrel","preparation_table,preparation_table"),
            RoomUse.DyeWorks=>("drying_rack,barrel,shelves,drying_rack,barrel,cloth_rack,barrel","dye_vat,dye_vat,dye_vat,dye_vat"),
            RoomUse.WorkYard=>("crate,barrel,cart,drying_rack,crate,barrel,hay","well,dye_vat,cart"),
            RoomUse.Shop=>("shelves,shelves,crate,barrel,shelves,chest,sacks","counter,table"),
            RoomUse.Tailor=>("cloth_rack,shelves,cloth_rack,wardrobe,mirror,cloth_rack,bench","cutting_table,cutting_table"),
            RoomUse.Loom=>("loom,loom,loom,shelves,loom,cloth_rack","loom,loom"),
            RoomUse.DryingRoom=>("drying_rack,drying_rack,drying_rack,washtub,drying_rack,drying_rack","drying_rack,drying_rack"),
            RoomUse.Apothecary=>("apothecary_cabinet,apothecary_cabinet,herb_rack,apothecary_cabinet,herb_rack,apothecary_cabinet,shelves","counter,preparation_table"),
            RoomUse.Goldsmith=>("desk,chest,shelves,kiln,desk,chest,shelves","counter,desk"),
            RoomUse.Barber=>("washstand,shelves,bench,washstand,mirror,bench,cassone","chair,chair,chair"),
            RoomUse.GuildHall=>("settle,weapon_rack,statue,cassone,bench,candelabrum,bench,lectern","table_long,table_long,table_long,table_long"),
            RoomUse.Laboratory=>("apothecary_cabinet,desk,kiln,herb_rack,apothecary_cabinet,shelves,barrel","preparation_table,preparation_table"),
            RoomUse.Bookshop=>("bookcase,bookcase,bookcase,lectern,bookcase,bookcase,bookcase,bookcase","counter,desk"),
            RoomUse.Cobbler=>("shelves,desk,shelves,bench,chest,desk,barrel","counter,table"),
            RoomUse.Courtyard=>("planter,bench,planter,bench,planter,statue,planter,bench","well,planter,statue,planter"),
            RoomUse.Garden=>("planter,bench,planter,bench,planter,planter,statue,planter,bench","tree,tree,tree,tree"),
            RoomUse.Gallery=>("statue,bench,planter,cassone,statue,bench,candelabrum","statue,planter"),
            RoomUse.Portico=>("bench,planter,crate,barrel,bench,planter","planter"),
            RoomUse.Loggia=>("bench,planter,bench,planter,candelabrum","chair"),
            RoomUse.Balcony=>("planter,bench,planter,planter",""),
            RoomUse.Corridor=>("cassone,bench,candelabrum,cassone,statue,candelabrum,bench",""),
            RoomUse.Passage=>("bench,barrel,crate,candelabrum,sacks,shelves,planter,chest","planter,statue"),
            // What the whole landing keeps outside its doors.
            RoomUse.Landing=>("firewood,barrel,crate,sacks,bench,lye_jar,shelves,barrel,candelabrum,crate",""),
            // Stair halls keep their other half for stores.
            _=>("barrel,chest,crate,sacks,barrel,shelves,bench,candelabrum","crate,sacks")
        };
        // A home holds exactly these, the most telling first: there is no room for two of anything more.
        // A table ("desco" or "loot_table") takes the middle of its room if it can.
        private static (string Work,string Sala,string Camera) HomeKit(HomeTrade trade)=>trade switch
        {
            HomeTrade.Baker=>("bread_rack,peels,madia,sacks,firewood,stool,sacks",
                "cooking_hearth,desco,stool,stool,acquaio,shelves,barrel",
                "bed,cassone,prie_dieu,chest,shelves,sacks,stool"),
            HomeTrade.Weaver=>("loom,wool_basket,skeins,shelves,wool_basket,chest,stool",
                "cooking_hearth,desco,stool,stool,acquaio,shelves,barrel",
                "bed,cassone,chest,skeins,wool_basket,stool"),
            HomeTrade.Spinner=>("spinning_wheel,wool_basket,skeins,stool,wool_basket,chest,shelves",
                "cooking_hearth,desco,stool,prie_dieu,acquaio,shelves,barrel",
                "cot,cassone,prie_dieu,chest,wool_basket,stool"),
            HomeTrade.Dyer=>("cauldron,dye_jars,skeins,washtub,barrel,skeins,sacks",
                "cooking_hearth,desco,stool,stool,acquaio,shelves,sacks",
                "bed,cassone,chest,barrel,shelves,stool"),
            HomeTrade.Porter=>("porter_gear,sacks,barrel,crate,porter_gear,sacks,crate",
                "cooking_hearth,desco,stool,stool,acquaio,shelves,barrel",
                "bed,cradle,cot,cassone,cot,stool"),
            HomeTrade.Carpenter=>("workbench,planks,planks,crate,shelves,stool,crate",
                "cooking_hearth,desco,stool,stool,acquaio,shelves,barrel",
                "bed,cassone,chest,crate,shelves,stool"),
            HomeTrade.Washerwoman=>("drying_rack,lye_jar,washtub,linen_basket,stool,linen_basket,washtub",
                "cooking_hearth,desco,stool,stool,acquaio,shelves,barrel",
                "cot,cot,cassone,chest,linen_basket,stool"),
            HomeTrade.Cobbler=>("cobbler_bench,lasts,hides,barrel,stool,lasts,hides",
                "cooking_hearth,desco,stool,stool,acquaio,shelves,sacks",
                "bed,cassone,chest,shelves,prie_dieu,stool"),
            HomeTrade.Cutpurse=>("disguises,loot_heap,crate,barrel,disguises,chest,stool",
                "loot_table,stool,stool,cooking_hearth,barrel,shelves,chest",
                "cot,safe,loot_heap,chest,cassone,disguises"),
            HomeTrade.Burglar=>("rope_coils,loot_heap,crate,planks,rope_coils,chest,stool",
                "loot_table,stool,stool,cooking_hearth,barrel,shelves,acquaio",
                "cot,safe,loot_heap,chest,crate,rope_coils,stool"),
            _=>("","","")
        };
        internal static VerticalActivity? Use(string kind)=>kind switch
        {
            "loom" or "cutting_table" or "preparation_table" or "kitchen_table" or "desk" or "counter" or "dye_vat" or
                "washtub" or "manger" or "washstand" or "harpsichord" or "lute_stand" or "cart" or "carriage" or "crate" or
                "acquaio" or "madia" or "spinning_wheel" or "cobbler_bench" or "workbench"=>VerticalActivity.Work,
            "drying_rack" or "cloth_rack" or "herb_rack" or "apothecary_cabinet" or "serving_shelf" or "shelves" or "bookcase" or
                "lectern" or "wardrobe" or "weapon_rack" or "stall" or "statue" or "planter" or "mirror" or
                "bread_rack" or "peels" or "skeins" or "dye_jars" or "lasts" or "hides" or "porter_gear" or "planks" or
                "disguises" or "rope_coils"=>VerticalActivity.Browse,
            "kiln" or "tavern_barrel" or "barrel" or "chest" or "cassone" or "hearth" or "sacks" or "hay" or
                "prie_dieu" or "shrine" or "safe" or "cooking_hearth" or "firewood" or "wool_basket" or "cauldron" or
                "linen_basket" or "lye_jar" or "cradle" or "loot_heap"=>VerticalActivity.Kneel,
            "table" or "table_long" or "communal_table" or "banquet_table" or "fountain" or "well" or
                "desco" or "loot_table"=>VerticalActivity.Drink,
            "bench" or "settle" or "throne" or "stool"=>VerticalActivity.Sit,
            "bed" or "cot"=>VerticalActivity.Sleep,
            _=>null
        };

        // Ground that furniture must leave alone, on one walk surface.
        private readonly List<(int Surface,float X0,float X1,float Z0,float Z1)> keep=new();
        private void Keep(int surface,float x0,float x1,float z0,float z1)=>
            keep.Add((surface,Math.Min(x0,x1),Math.Max(x0,x1),Math.Min(z0,z1),Math.Max(z0,z1)));
        private bool Kept(int surface,float x0,float x1,float z0,float z1)
        {
            foreach(var k in keep)
                if(k.Surface==surface&&x0<k.X1&&x1>k.X0&&z0<k.Z1&&z1>k.Z0)return true;
            return false;
        }
        private float Floor(int surface)=>surfaces.First(s=>s.Id==surface).Height;
        // Nothing solid may already stand in the volume, with a margin around it.
        private bool Empty(float x0,float x1,float z0,float z1,float height,float tall,float margin)
        {
            foreach(var box in boxes)
            {
                var c=box.Center;var s=box.Size;
                if(x0-margin<c.X+s.X/2-.001f&&x1+margin>c.X-s.X/2+.001f&&z0-margin<c.Z+s.Z/2-.001f&&z1+margin>c.Z-s.Z/2+.001f&&
                   height<c.Height+s.Height/2-.001f&&height+tall>c.Height-s.Height/2+.001f)return false;
            }
            return true;
        }
        private bool Stands(SpatialPoint p)
        {
            foreach(var box in boxes)
                if(SpatialBlockoutWorld.Segment(p,p,box,Berth,SpatialBlockoutWorld.Height))return false;
            return true;
        }

        // Room for a body with nothing to spare.
        private bool Fits(SpatialPoint p)
        {
            foreach(var box in boxes)
                if(SpatialBlockoutWorld.Segment(p,p,box,SpatialBlockoutWorld.Radius+.01f,SpatialBlockoutWorld.Height))return false;
            return true;
        }

        private void Reservations()
        {
            foreach(var o in plan.Openings)
            {
                // Nothing stands in a window's light; beside a doorway a little more is left.
                float half=o.Width/2+(o.Kind=="window"?0:.15f),
                    clear=o.Kind=="inner"?InnerClear:o.Kind=="front"?FrontClear:o.Kind=="window"?WindowClear:DoorClear;
                int surface=Surface(o.Building,o.Floor);
                if(o.AlongX)Keep(surface,o.X-half,o.X+half,o.Z-clear,o.Z+clear);
                else Keep(surface,o.X-clear,o.X+clear,o.Z-half,o.Z+half);
            }
            foreach(var flight in plan.Flights)
            {
                var b=PiazzaAtlas.Buildings[flight.Building];
                var frame=Frame(b,flight.Cell);
                var r=frame.Rect(0,frame.Length,-Outer,2*Strip+StripGap+.35f);
                Keep(Surface(flight.Building,flight.Floor),r.X0,r.X1,r.Z0,r.Z1);
                Keep(Surface(flight.Building,flight.Floor+1),r.X0,r.X1,r.Z0,r.Z1);
            }
            foreach(var link in links.Concat(plan.Pulleys.Select(p=>p.Ride)))
            {
                Keep(link.From,link.Entry.X-1,link.Entry.X+1,link.Entry.Z-1,link.Entry.Z+1);
                Keep(link.To,link.Exit.X-1,link.Exit.X+1,link.Exit.Z-1,link.Exit.Z+1);
            }
        }
        // The ways across a room from each of its doors, sides open to the next room and other ways in.
        private void Aisles(PiazzaRoom room)
        {
            var b=PiazzaAtlas.Buildings[room.Building];var floor=b.Floors[room.Floor];
            var ways=new List<(float X,float Z,bool AlongX)>();
            bool Within(float x,float z)=>x>room.MinX-.6f&&x<room.MaxX+.6f&&z>room.MinZ-.6f&&z<room.MaxZ+.6f;
            foreach(var o in plan.Openings)
                if(o.Building==room.Building&&o.Floor==room.Floor&&o.Bottom<=0&&Within(o.X,o.Z))ways.Add((o.X,o.Z,o.AlongX));
            foreach(var (a,c) in floor.Open)
            {
                if(a!=room.Cell&&c!=room.Cell)continue;
                bool alongX=Math.Abs(c-a)==3;
                float line=alongX?(Cell(b,Math.Min(a,c)).Z0):(Cell(b,Math.Min(a,c)).X1);
                ways.Add((alongX?room.CentreX:line,alongX?line:room.CentreZ,alongX));
            }
            foreach(var link in links)
                foreach(var (surface,p) in new[]{(link.From,link.Entry),(link.To,link.Exit)})
                    if(surface==room.Surface&&Math.Abs(p.Height-room.Height)<.05f&&
                       p.X>room.MinX&&p.X<room.MaxX&&p.Z>room.MinZ&&p.Z<room.MaxZ)
                        ways.Add((p.X,p.Z,Math.Abs(p.Z-room.CentreZ)>Math.Abs(p.X-room.CentreX)));
            foreach(var (x,z,alongX) in ways)
            {
                float cx=room.CentreX,cz=room.CentreZ;
                if(alongX)
                {
                    Keep(room.Surface,x-Walk,x+Walk,z,cz);
                    Keep(room.Surface,x,cx,cz-Walk,cz+Walk);
                }
                else
                {
                    Keep(room.Surface,x,cx,z-Walk,z+Walk);
                    Keep(room.Surface,cx-Walk,cx+Walk,z,cz);
                }
            }
            Keep(room.Surface,room.CentreX-Walk,room.CentreX+Walk,room.CentreZ-Walk,room.CentreZ+Walk);
        }

        // Places a body can stand, one every step, and the ways that must stay joined through them.
        private sealed class Lattice
        {
            public readonly float Step,X0,Z0;
            public readonly int Width,Depth;
            private readonly float height,berth;
            private readonly List<int> ways=new();
            public bool[] Blocked{get;private set;}
            public Lattice(float x0,float z0,float sizeX,float sizeZ,float step,float berth,float height,
                List<SpatialBox> boxes,SolidStairFlight[] flights,SpatialPoint[] targets)
            {
                Step=step;X0=x0;Z0=z0;this.height=height;this.berth=berth;
                Width=(int)(sizeX/step)+1;Depth=(int)(sizeZ/step)+1;
                Blocked=new bool[Width*Depth];
                foreach(var box in boxes)Mark(Blocked,box);
                for(int i=0;i<Blocked.Length;i++)
                {
                    var p=Point(i);
                    foreach(var flight in flights)if(flight.Blocks(p,p)){Blocked[i]=true;break;}
                }
                var found=targets.Select(Nearest).Where(i=>i>=0).ToArray();
                if(found.Length==0)return;
                var reached=Flood(Blocked,found[0]);
                ways.AddRange(found.Where(i=>reached[i]));
            }
            public bool Joined=>ways.Count>0;
            public int First=>ways[0];
            public SpatialPoint Point(int i)=>new(X0+i%Width*Step,Z0+i/Width*Step,height);
            private void Mark(bool[] grid,SpatialBox box)
            {
                var c=box.Center;var s=box.Size;
                if(c.Height+s.Height/2<=height+.001f||c.Height-s.Height/2>=height+SpatialBlockoutWorld.Height)return;
                float r=berth;
                int a=Math.Max(0,(int)Math.Floor((c.X-s.X/2-r-X0)/Step)+1),b=Math.Min(Width-1,(int)Math.Ceiling((c.X+s.X/2+r-X0)/Step)-1);
                int e=Math.Max(0,(int)Math.Floor((c.Z-s.Z/2-r-Z0)/Step)+1),f=Math.Min(Depth-1,(int)Math.Ceiling((c.Z+s.Z/2+r-Z0)/Step)-1);
                for(int z=e;z<=f;z++)for(int x=a;x<=b;x++)grid[z*Width+x]=true;
            }
            private int Nearest(SpatialPoint p)
            {
                int cx=(int)Math.Round((p.X-X0)/Step),cz=(int)Math.Round((p.Z-Z0)/Step);
                for(int reach=0;reach<=2;reach++)
                    for(int z=cz-reach;z<=cz+reach;z++)
                        for(int x=cx-reach;x<=cx+reach;x++)
                            if(x>=0&&x<Width&&z>=0&&z<Depth&&!Blocked[z*Width+x])return z*Width+x;
                return -1;
            }
            public bool[] Flood(bool[] grid,int start)
            {
                var seen=new bool[grid.Length];var queue=new int[grid.Length];
                int head=0,tail=0;seen[start]=true;queue[tail++]=start;
                while(head<tail)
                {
                    int c=queue[head++],x=c%Width,z=c/Width;
                    if(x>0)Visit(c-1);if(x+1<Width)Visit(c+1);
                    if(z>0)Visit(c-Width);if(z+1<Depth)Visit(c+Width);
                }
                return seen;
                void Visit(int n){if(!grid[n]&&!seen[n]){seen[n]=true;queue[tail++]=n;}}
            }
            // The lattice with one more piece in it, or null when that would cut a way off.
            public bool[]? With(SpatialBox box)
            {
                var next=(bool[])Blocked.Clone();Mark(next,box);
                if(ways.Count>0)
                {
                    if(next[ways[0]])return null;
                    var reached=Flood(next,ways[0]);
                    foreach(int way in ways)if(!reached[way])return null;
                }
                return next;
            }
            public void Take(bool[] next)=>Blocked=next;
        }

        // Where a body can stand in one room, kept up to date as furniture goes in, so that no
        // piece ever cuts a door, a stair or any other way in off from the rest.
        private sealed class RoomGrid
        {
            // Wider than a body, so ways stay comfortable and easy for townsfolk to find.
            private const float Step=.25f;
            private readonly float height;
            // Ways too narrow to be comfortable, such as past the foot of a stair, are also kept
            // on the very steps townsfolk walk by, or a single piece shuts them in.
            private readonly Lattice comfortable,walked;
            public RoomGrid(PiazzaRoom room,List<SpatialBox> boxes,SolidStairFlight[] flights,IEnumerable<SpatialPoint> targets,
                float originX,float originZ)
            {
                height=room.Height;solids=boxes.ToList();
                var wanted=targets.ToArray();
                float x0=room.MinX-.3f,z0=room.MinZ-.3f,sizeX=room.MaxX-room.MinX+.6f,sizeZ=room.MaxZ-room.MinZ+.6f;
                comfortable=new Lattice(x0,z0,sizeX,sizeZ,Step,Berth,height,boxes,flights,wanted);
                const float stride=.5f;
                walked=new Lattice(originX+(float)Math.Floor((x0-originX)/stride)*stride,originZ+(float)Math.Floor((z0-originZ)/stride)*stride,
                    sizeX+stride,sizeZ+stride,stride,SpatialBlockoutWorld.Radius+.001f,height,boxes,flights,wanted);
            }
            // Takes the piece into account if every way stays joined to the others.
            public bool TryAdd(SpatialBox box)
            {
                var roomy=comfortable.With(box);var tight=walked.With(box);
                if(roomy==null||tight==null)return false;
                comfortable.Take(roomy);walked.Take(tight);solids.Add(box);return true;
            }
            private readonly List<SpatialBox> solids;
            private bool[]? walkable;
            private bool Clear(SpatialPoint a,SpatialPoint b)
            {
                foreach(var box in solids)
                    if(SpatialBlockoutWorld.Segment(a,b,box,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height))return false;
                return true;
            }
            // The reachable place nearest each quarter of the room.
            public IEnumerable<SpatialPoint> Quarters(PiazzaRoom room)
            {
                if(!comfortable.Joined)yield break;
                walkable??=comfortable.Flood(comfortable.Blocked,comfortable.First);
                foreach(var (u,v) in new[]{(.3f,.3f),(.7f,.7f),(.3f,.7f),(.7f,.3f)})
                {
                    float x=room.MinX+(room.MaxX-room.MinX)*u,z=room.MinZ+(room.MaxZ-room.MinZ)*v;
                    int best=-1;float distance=float.MaxValue;
                    for(int i=0;i<walkable.Length;i++)
                    {
                        if(!walkable[i])continue;
                        var p=comfortable.Point(i);
                        float d=(p.X-x)*(p.X-x)+(p.Z-z)*(p.Z-z);
                        if(d<distance&&p.X>room.MinX&&p.X<room.MaxX&&p.Z>room.MinZ&&p.Z<room.MaxZ){distance=d;best=i;}
                    }
                    if(best>=0)yield return comfortable.Point(best);
                }
            }
            // A step or two from the ways through the room.
            public bool Reaches(SpatialPoint p)
            {
                if(!comfortable.Joined)return false;
                walkable??=comfortable.Flood(comfortable.Blocked,comfortable.First);
                int width=comfortable.Width,depth=comfortable.Depth;
                int cx=(int)Math.Round((p.X-comfortable.X0)/Step),cz=(int)Math.Round((p.Z-comfortable.Z0)/Step);
                for(int z=Math.Max(0,cz-2);z<=Math.Min(depth-1,cz+2);z++)
                    for(int x=Math.Max(0,cx-2);x<=Math.Min(width-1,cx+2);x++)
                        if(walkable[z*width+x]&&Clear(comfortable.Point(z*width+x),p))return true;
                return false;
            }
        }
        private readonly Dictionary<int,RoomGrid> grids=new();
        private void Grids()
        {
            var flights=links.Where(l=>l.IsStair&&l.Exit.Height>l.Entry.Height).Select(l=>new SolidStairFlight(l,false)).ToArray();
            for(int i=0;i<plan.Rooms.Count;i++)
            {
                var room=plan.Rooms[i];
                bool Within(SpatialPoint p)=>Math.Abs(p.Height-room.Height)<.05f&&p.X>room.MinX&&p.X<room.MaxX&&p.Z>room.MinZ&&p.Z<room.MaxZ;
                var targets=new List<SpatialPoint>();
                foreach(var o in plan.Openings)
                {
                    if(o.Building!=room.Building||o.Floor!=room.Floor||o.Bottom>0)continue;
                    float inward=o.AlongX?Math.Sign(room.CentreZ-o.Z):Math.Sign(room.CentreX-o.X);
                    var p=new SpatialPoint(o.X+(o.AlongX?0:inward*.7f),o.Z+(o.AlongX?inward*.7f:0),room.Height);
                    if(Within(p))targets.Add(p);
                }
                var floor=PiazzaAtlas.Buildings[room.Building].Floors[room.Floor];
                foreach(var (a,c) in floor.Open)
                {
                    if(a!=room.Cell&&c!=room.Cell)continue;
                    int other=a==room.Cell?c:a;
                    bool alongX=Math.Abs(c-a)==3;
                    targets.Add(alongX?new SpatialPoint(room.CentreX,other<room.Cell?room.MaxZ-.5f:room.MinZ+.5f,room.Height):
                        new SpatialPoint(other<room.Cell?room.MinX+.5f:room.MaxX-.5f,room.CentreZ,room.Height));
                }
                foreach(var link in links.Concat(plan.Pulleys.Select(p=>p.Ride)))
                {
                    if(link.From==room.Surface&&Within(link.Entry))targets.Add(link.Entry);
                    if(link.To==room.Surface&&Within(link.Exit))targets.Add(link.Exit);
                }
                var near=boxes.Where(b=>b.Center.X+b.Size.X/2>room.MinX-1&&b.Center.X-b.Size.X/2<room.MaxX+1&&
                    b.Center.Z+b.Size.Z/2>room.MinZ-1&&b.Center.Z-b.Size.Z/2<room.MaxZ+1).ToList();
                // The townsfolk's steps start at the corner of the ground or floor they walk on.
                var house=PiazzaAtlas.Buildings[room.Building];float inset=room.Floor==0?0:Outer;
                grids.Add(i,new RoomGrid(room,near,flights,targets,WX(house.X)+inset,WZ(house.Y+house.Depth)+inset));
            }
        }

        private bool Put(string kind,int surface,float x,float z,float height,float sizeX,float sizeZ,float sizeY,float faceX,float faceZ,int room)
        {
            var shape=new SpatialBox(new SpatialPoint(x,z,height+sizeY/2),new SpatialPoint(sizeX,sizeZ,sizeY));
            if(grids.TryGetValue(room,out var grid)&&!grid.TryAdd(shape))return false;
            int box=Box("furniture:"+kind,x-sizeX/2,x+sizeX/2,z-sizeZ/2,z+sizeZ/2,height,height+sizeY);
            plan.Furniture.Add(new PiazzaFurniture(kind,surface,x,z,height,sizeX,sizeZ,sizeY,faceX,faceZ,room,box));
            return true;
        }
        // Slides a piece along the walls of a room until it finds free ground.
        private bool AgainstWall(int index,string kind,int turn)
        {
            if(!Sizes.TryGetValue(kind,out var size))return false;
            var room=plan.Rooms[index];
            var floor=PiazzaAtlas.Buildings[room.Building].Floors[room.Floor];
            for(int s=0;s<4;s++)
            {
                int side=(s+turn)%4;
                // 0 north, 1 south, 2 west, 3 east.
                int neighbour=side==0?room.Cell-3:side==1?room.Cell+3:side==2?(room.Cell%3==0?-1:room.Cell-1):(room.Cell%3==2?-1:room.Cell+1);
                if(floor.Open.Any(o=>o.A==room.Cell&&o.B==neighbour||o.B==room.Cell&&o.A==neighbour))continue;
                bool alongX=side<2;
                float from=alongX?room.MinX:room.MinZ,to=alongX?room.MaxX:room.MaxZ;
                for(float u=from+size.W/2+.05f;u<=to-size.W/2-.05f;u+=.25f)
                {
                    float at=turn%2==0?u:from+to-u;
                    float depth=size.D/2+.06f;
                    float x=alongX?at:side==2?room.MinX+depth:room.MaxX-depth;
                    float z=!alongX?at:side==0?room.MaxZ-depth:room.MinZ+depth;
                    float sx=alongX?size.W:size.D,sz=alongX?size.D:size.W;
                    float fx=side==2?1:side==3?-1:0,fz=side==0?-1:side==1?1:0;
                    if(Kept(room.Surface,x-sx/2,x+sx/2,z-sz/2,z+sz/2)||
                       !Empty(x-sx/2,x+sx/2,z-sz/2,z+sz/2,room.Height,size.H,.05f)||
                       !Put(kind,room.Surface,x,z,room.Height,sx,sz,Math.Min(size.H,room.Ceiling-room.Height-.1f),fx,fz,index))continue;
                    // Room to stand in front of what is used.
                    if(Use(kind)!=null)
                    {
                        float ax=x+fx*(sx/2+Reach),az=z+fz*(sz/2+Reach);
                        Keep(room.Surface,ax-.36f,ax+.36f,az-.36f,az+.36f);
                    }
                    return true;
                }
            }
            return false;
        }
        private bool InQuarter(int index,string kind,int quarter)
        {
            if(!Sizes.TryGetValue(kind,out var size))return false;
            var room=plan.Rooms[index];
            bool alongX=room.MaxX-room.MinX>=room.MaxZ-room.MinZ;
            float sx=alongX?size.W:size.D,sz=alongX?size.D:size.W;
            for(int q=0;q<4;q++)
            {
                int at=(q+quarter)%4;
                float wide=room.MaxX-room.MinX,deep=room.MaxZ-room.MinZ;
                foreach(var (dx,dz) in new[]{(.25f,.25f),(.3f,.2f),(.2f,.3f),(.3f,.3f),(.2f,.2f)})
                {
                    float x=room.CentreX+(at%2==0?-1:1)*wide*dx,z=room.CentreZ+(at<2?-1:1)*deep*dz;
                    if(x-sx/2<room.MinX+.8f||x+sx/2>room.MaxX-.8f||z-sz/2<room.MinZ+.8f||z+sz/2>room.MaxZ-.8f)continue;
                    if(Kept(room.Surface,x-sx/2,x+sx/2,z-sz/2,z+sz/2)||
                       !Empty(x-sx/2,x+sx/2,z-sz/2,z+sz/2,room.Height,size.H,.7f)||
                       !Put(kind,room.Surface,x,z,room.Height,sx,sz,Math.Min(size.H,room.Ceiling-room.Height-.1f),0,0,index))continue;
                    // Benches down both long sides of a table.
                    if(kind.EndsWith("table",StringComparison.Ordinal)||kind=="table_long")
                        foreach(int way in new[]{-1,1})
                        {
                            float bx=alongX?x:x+way*(sx/2+.3f),bz=alongX?z+way*(sz/2+.3f):z;
                            float bw=alongX?sx*.8f:.35f,bd=alongX?.35f:sz*.8f;
                            if(!Kept(room.Surface,bx-bw/2,bx+bw/2,bz-bd/2,bz+bd/2)&&
                               Empty(bx-bw/2,bx+bw/2,bz-bd/2,bz+bd/2,room.Height,.45f,.02f))
                                Put("bench",room.Surface,bx,bz,room.Height,bw,bd,.45f,alongX?0:-way,alongX?-way:0,index);
                        }
                    return true;
                }
            }
            return false;
        }

        // The table of a home stands out from the walls where the room allows it.
        private (float X,float Z)? InMiddle(int index,string kind)
        {
            var size=Sizes[kind];var room=plan.Rooms[index];
            foreach(var (dx,dz) in new[]{(0f,0f),(-.6f,0f),(.6f,0f),(0f,-.5f),(0f,.5f),(-.9f,.4f),(.9f,-.4f),(-.9f,-.4f),(.9f,.4f)})
            {
                float x=room.CentreX+dx,z=room.CentreZ+dz;
                if(!Kept(room.Surface,x-size.W/2,x+size.W/2,z-size.D/2,z+size.D/2)&&
                   Empty(x-size.W/2,x+size.W/2,z-size.D/2,z+size.D/2,room.Height,size.H,.55f)&&
                   Put(kind,room.Surface,x,z,room.Height,size.W,size.D,size.H,0,0,index))return (x,z);
            }
            return null;
        }
        // Drawn up at one end of the table, or the other.
        private bool AtTable(int index,(float X,float Z) table,string top,int way)
        {
            var room=plan.Rooms[index];var size=Sizes["stool"];
            float x=table.X+way*(Sizes[top].W/2+size.W/2+.05f);
            return !Kept(room.Surface,x-size.W/2,x+size.W/2,table.Z-size.D/2,table.Z+size.D/2)&&
                Empty(x-size.W/2,x+size.W/2,table.Z-size.D/2,table.Z+size.D/2,room.Height,size.H,.02f)&&
                Put("stool",room.Surface,x,table.Z,room.Height,size.W,size.D,size.H,0-way,0,index);
        }
        // Small rooms keep no broad ways across: the doorways stay clear and every door stays joined.
        private void FurnishHome(int index)
        {
            var room=plan.Rooms[index];
            var (work,sala,camera)=HomeKit(room.Trade);
            // In the camera the bed goes along the wall away from the doorways (see Partitions).
            bool doorEast=plan.Openings.Any(o=>o.Kind=="inner"&&o.Building==room.Building&&o.Floor==room.Floor&&
                o.X>room.CentreX&&o.X<room.MaxX&&o.Z>room.MinZ-.3f&&o.Z<room.MaxZ+.3f);
            int turn=room.Use==RoomUse.Chamber?doorEast?2:3:(int)room.Trade%4;
            (float X,float Z)? table=null;string top="";int way=-1;
            var list=room.Use==RoomUse.Workroom?work:room.Use==RoomUse.Dwelling?sala:camera;
            foreach(var kind in list.Split(','))
            {
                if(kind is "desco" or "loot_table"&&InMiddle(index,kind) is {} middle){table=middle;top=kind;continue;}
                if(kind=="stool"&&table is {} at&&way<=1)
                {
                    bool drawn=AtTable(index,at,top,way);way+=2;
                    if(drawn)continue;
                }
                if(AgainstWall(index,kind,turn))turn++;
            }
        }

        private bool Windowed(PiazzaRoom room)=>plan.Windows.Any(w=>w.Surface==room.Surface&&
            w.X>room.MinX-.6f&&w.X<room.MaxX+.6f&&w.Z>room.MinZ-.6f&&w.Z<room.MaxZ+.6f);

        private void Furnish()
        {
            // Homes and their narrow corridor have no room for broad ways across: only doorways are kept.
            foreach(var room in plan.Rooms)if(room.Trade==HomeTrade.None&&room.Use!=RoomUse.Landing)Aisles(room);
            Grids();
            Stacks();
            for(int i=0;i<plan.Rooms.Count;i++)
            {
                var room=plan.Rooms[i];
                if(room.Trade!=HomeTrade.None){FurnishHome(i);continue;}
                var (walls,middle)=Kit(room.Use);
                int turn=(room.Building+room.Floor+room.Cell)%4,quarter=(room.Building+room.Cell)%4;
                var centre=middle.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
                var line=walls.Split(',');
                // Where a window takes part of a wall, somewhere to sleep is settled before anything else.
                int beds=line[0] is "bed" or "cot"&&Windowed(room)&&AgainstWall(i,line[0],turn)?1:0;
                turn+=beds;
                // Every quarter of a room gets something to walk around.
                for(int n=0;n<(centre.Length==0?0:Math.Max(4,centre.Length));n++)
                    if(InQuarter(i,centre[n%centre.Length],quarter))quarter++;
                // The bigger the room the longer its walls: repeat all but the one-of-a-kind pieces.
                int wanted=(int)((room.MaxX-room.MinX+room.MaxZ-room.MinZ)*.7f);
                for(int n=0,placed=beds;n<line.Length*3&&placed<wanted;n++)
                {
                    var kind=line[n%line.Length];
                    if(n>=line.Length&&kind is "hearth" or "throne" or "kiln" or "mirror" or "prie_dieu" or "desk")continue;
                    if(AgainstWall(i,kind,turn)){turn++;placed++;}
                }
            }
            Roofs();
            Standing();
            Prune();
            Loose();
        }

        // A stack of crates to get up on inside the inn, the dyers' yard and the apothecaries' loggia.
        private void Stacks()
        {
            const float size=1.5f,height=1.1f;
            foreach(char id in new[]{'E','F','G'})
            {
                int building=Index(id);
                int index=plan.Rooms.FindIndex(r=>r.Building==building&&r.Floor==0&&r.Cell==4);
                var room=plan.Rooms[index];
                bool placed=false;
                foreach(var (dx,dz,fx) in new[]{(1f,1f,-1f),(-1f,1f,1f),(1f,-1f,-1f),(-1f,-1f,1f)})
                {
                    float x=dx>0?room.MaxX-size/2-.6f:room.MinX+size/2+.6f,z=dz>0?room.MaxZ-size/2-.6f:room.MinZ+size/2+.6f;
                    float foot=x+fx*(size/2+.6f);
                    if(Kept(room.Surface,x-size/2,x+size/2,z-size/2,z+size/2)||
                       !Empty(x-size/2,x+size/2,z-size/2,z+size/2,0,height+SpatialBlockoutWorld.Height,.05f)||
                       !Stands(new SpatialPoint(foot,z,0)))continue;
                    int surface=propSurface++;
                    Put("stack",room.Surface,x,z,0,size,size,height,fx,0,index);
                    surfaces.Add(new WalkSurface(surface,x-size/2,x+size/2,z-size/2,z+size/2,height));
                    var below=new SpatialPoint(foot,z,0);var top=new SpatialPoint(x,z,height);
                    var over=new SpatialPoint(foot,z,height+.6f);
                    links.Add(new TraversalLink(propLink++,1,surface,TraversalKind.Climb,below,top,24,over));
                    links.Add(new TraversalLink(propLink++,surface,1,TraversalKind.Drop,top,below,18,over));
                    Keep(1,foot-.6f,foot+.6f,z-.6f,z+.6f);
                    props.Add(new VerticalProp(props.Count+1,"stack",x,z,height,size,size,fx,0,surface));
                    placed=true;break;
                }
                if(!placed)throw new InvalidOperationException($"No room for the stack in building {id}.");
            }
        }

        // Roofs are lived in too: chimneys on the tiles, plants and washing on the terraces.
        private void Roofs()
        {
            for(int index=0;index<PiazzaAtlas.Buildings.Length;index++)
            {
                var b=PiazzaAtlas.Buildings[index];
                int surface=Surface(index,b.Floors.Length);float height=Height(b,b.Floors.Length);
                for(int cell=0;cell<9;cell++)
                {
                    if(Courtyard(b)&&cell==4)continue;
                    var (x0,x1,z0,z1)=Cell(b,cell);
                    string kit=b.Roof[cell] switch
                    {
                        RoofUse.Tiles=>"chimney",RoofUse.Pitch=>"chimney,dormer",RoofUse.Ridge=>"chimney,chimney",
                        RoofUse.Terrace=>"planter,bench,planter",RoofUse.Altana=>"bench,planter,drying_rack",
                        RoofUse.DryingRack=>"drying_rack,drying_rack,drying_rack",RoofUse.Pergola=>"planter,planter,bench",
                        RoofUse.Canopy=>"planter,crate",RoofUse.Platform=>"crate,crate,barrel",RoofUse.Dormer=>"dormer",
                        RoofUse.Gallery=>"bench,planter",RoofUse.OpenCourt=>"dovecote",_=>""
                    };
                    int n=0;
                    foreach(var kind in kit.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries))
                    {
                        var size=Sizes[kind];
                        // Spread over the cell, away from the edges so the leaps stay open.
                        foreach(var (u,v) in new[]{(.28f,.3f),(.7f,.68f),(.3f,.72f),(.72f,.28f),(.5f,.5f)}.Skip(n%5))
                        {
                            float x=x0+(x1-x0)*u,z=z0+(z1-z0)*v;
                            if(Kept(surface,x-size.W/2,x+size.W/2,z-size.D/2,z+size.D/2)||
                               !Empty(x-size.W/2,x+size.W/2,z-size.D/2,z+size.D/2,height,size.H,.9f))continue;
                            Put(kind,surface,x,z,height,size.W,size.D,size.H,0,u<.5f?1:-1,-1);
                            break;
                        }
                        n++;
                    }
                }
            }
        }

        // A bed is taken from its open side and lain in along its length, the head at the piece's
        // right hand, where the dressing puts the pillows. A wide one takes two, side by side.
        private void Beds(PiazzaFurniture f)
        {
            float nx=f.FaceX,nz=f.FaceZ,headX=nz,headZ=0-nx;
            float depth=nx!=0?f.SizeX:f.SizeZ,reach=depth/2+SpatialBlockoutWorld.Radius+.03f;
            var places=depth>=1.4f?new[]{(Along:-.5f,Out:.42f),(Along:.5f,Out:-.42f)}:new[]{(Along:0f,Out:0f)};
            var region=surfaces.First(s=>s.Id==f.Surface);
            foreach(var (along,outward) in places)
            {
                var stand=new SpatialPoint(f.X+nx*reach+headX*along,f.Z+nz*reach+headZ*along,f.Height);
                if(!region.Contains(stand)||!Fits(stand))continue;
                plan.Spots.Add(new VerticalActivitySpot(f.Surface,stand,nx,nz,VerticalActivity.Sleep,
                    f.X+nx*outward,f.Z+nz*outward,headX,headZ));
            }
        }

        // Where people can stand to use what was placed.
        private void Standing()
        {
            foreach(var f in plan.Furniture)
            {
                var use=Use(f.Kind);
                if(use==null)continue;
                bool free=f.FaceX==0&&f.FaceZ==0;
                var sides=free?new[]{(0f,1f),(0f,-1f),(1f,0f),(-1f,0f)}:new[]{(f.FaceX,f.FaceZ)};
                if(use==VerticalActivity.Sleep){if(!free)Beds(f);continue;}
                bool seat=use==VerticalActivity.Sit;
                foreach(var (nx,nz) in sides)
                {
                    // A seat is taken from just in front of it; the client draws the hips back on it.
                    float reach=(nx!=0?f.SizeX:f.SizeZ)/2+(seat?SpatialBlockoutWorld.Radius+.03f:Reach);
                    float along=nx!=0?f.SizeZ:f.SizeX;
                    // Wide things take several people side by side.
                    var places=seat?f.Kind=="throne"?new[]{0f}:along>=2.4f?new[]{-.84f,0f,.84f}:along>=1.4f?new[]{-.42f,.42f}:new[]{0f}:
                        along>=5?new[]{-2.2f,0f,2.2f}:along>=2.4f?new[]{-.6f,.6f}:new[]{0f};
                    foreach(float offset in places)
                    {
                        var stand=new SpatialPoint(f.X+nx*reach+(nz!=0?offset:0),f.Z+nz*reach+(nx!=0?offset:0),f.Height);
                        var region=surfaces.First(s=>s.Id==f.Surface);
                        if(!region.Contains(stand)||!(seat?Fits(stand):Stands(stand)))continue;
                        // One sits looking away from the seat, and works looking at the piece.
                        plan.Spots.Add(new VerticalActivitySpot(f.Surface,stand,seat?nx:0-nx,seat?nz:0-nz,use.Value));
                    }
                }
            }
        }

        // Furniture can close a corner off: forget the places no one can walk to.
        private void Prune()
        {
            var lost=new HashSet<int>();
            for(int i=0;i<plan.Spots.Count;i++)
            {
                var spot=plan.Spots[i];var p=spot.Stand;
                for(int r=0;r<plan.Rooms.Count;r++)
                {
                    var room=plan.Rooms[r];
                    if(room.Surface!=spot.Surface||Math.Abs(p.Height-room.Height)>.05f||
                       p.X<room.MinX||p.X>room.MaxX||p.Z<room.MinZ||p.Z>room.MaxZ)continue;
                    if(!grids[r].Reaches(p))lost.Add(i);
                    break;
                }
            }
            for(int r=0;r<plan.Rooms.Count;r++)
                foreach(var point in grids[r].Quarters(plan.Rooms[r]).Distinct())plan.Walkable.Add((plan.Rooms[r].Surface,point));
            // Roofs are flooded from the ways up to them.
            const float step=.25f;
            var index=new BoxIndex(boxes);
            bool Clear(SpatialPoint a,SpatialPoint b)
            {
                foreach(var box in index.Along(a,b,SpatialBlockoutWorld.Radius+.01f))
                    if(SpatialBlockoutWorld.Segment(a,b,box,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height))return false;
                return true;
            }
            for(int i=0;i<PiazzaAtlas.Buildings.Length;i++)
            {
                var b=PiazzaAtlas.Buildings[i];
                int surface=Surface(i,b.Floors.Length);float height=Height(b,b.Floors.Length);
                float x0=WX(b.X),x1=WX(b.X+b.Width),z0=WZ(b.Y+b.Depth),z1=WZ(b.Y);
                SpatialPoint At((int X,int Z) c)=>new(c.X*step,c.Z*step,height);
                var seen=new HashSet<(int,int)>();var queue=new Queue<(int X,int Z)>();
                foreach(var link in links.Concat(plan.Pulleys.Select(p=>p.Ride)).Where(l=>l.To==surface))
                {
                    var c=((int)Math.Round(link.Exit.X/step),(int)Math.Round(link.Exit.Z/step));
                    if(Clear(At(c),At(c))&&seen.Add(c))queue.Enqueue(c);
                }
                while(queue.Count>0)
                {
                    var c=queue.Dequeue();var from=At(c);
                    foreach(var next in new[]{(c.X+1,c.Z),(c.X-1,c.Z),(c.X,c.Z+1),(c.X,c.Z-1)})
                    {
                        if(seen.Contains(next))continue;
                        var to=At(next);
                        if(to.X<x0||to.X>x1||to.Z<z0||to.Z>z1||!Clear(from,to))continue;
                        seen.Add(next);queue.Enqueue(next);
                    }
                }
                var reached=seen.OrderBy(c=>c.Item1).ThenBy(c=>c.Item2).ToArray();
                for(int k=0;k<8&&reached.Length>0;k++)plan.Walkable.Add((surface,At(reached[(2*k+1)*reached.Length/16])));
                for(int n=0;n<plan.Spots.Count;n++)
                    if(plan.Spots[n].Surface==surface&&
                       !seen.Contains(((int)Math.Round(plan.Spots[n].Stand.X/step),(int)Math.Round(plan.Spots[n].Stand.Z/step))))lost.Add(n);
            }
            for(int i=plan.Spots.Count-1;i>=0;i--)if(lost.Contains(i))plan.Spots.RemoveAt(i);
        }

        // Things to pick up and throw, in the market, the alleys and the stores.
        private void Loose()
        {
            void Try(MovableKind kind,float x,float z)
            {
                var p=new SpatialPoint(x,z,0);
                if(plan.Movables.Count<40&&Stands(p)&&!Kept(1,x-.3f,x+.3f,z-.3f,z+.3f)&&
                   plan.Movables.All(m=>Math.Abs(m.X-x)>.8f||Math.Abs(m.Z-z)>.8f))
                    plan.Movables.Add(new VerticalMovableSpawn(kind,x,z));
            }
            var kinds=new[]{MovableKind.Crate,MovableKind.Barrel,MovableKind.Jug,MovableKind.Basket};
            for(int i=0;i<PiazzaAtlas.Stalls.Length;i++)
            {
                var (x,y)=PiazzaAtlas.Stalls[i];
                Try(kinds[i%4],WX(x-4.2f),WZ(y));
                Try(kinds[(i+2)%4],WX(x+2.2f),WZ(y));
            }
            int n=0;
            foreach(var room in plan.Rooms)
                if(room.Floor==0&&(room.Use==RoomUse.Storeroom||room.Use==RoomUse.Warehouse||room.Use==RoomUse.Cellar||
                   room.Use==RoomUse.WorkYard||room.Use==RoomUse.Pantry))
                    Try(kinds[n++%4],room.CentreX+1.2f,room.CentreZ+1.2f);
        }
    }
}
