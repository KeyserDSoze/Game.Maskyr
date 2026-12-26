#nullable enable
using System.Collections.Generic;

namespace Maskyr.Rules
{
    // What a room is for. It decides its furniture, its light and who works there.
    public enum RoomUse
    {
        Stair,Passage,Courtyard,Garden,Void,Loggia,Portico,Gallery,Balcony,Corridor,
        Kitchen,Pantry,PorterLodge,Archive,Stable,CarriageHouse,ServiceRoom,WaitingRoom,
        BanquetHall,GreatHall,Study,AudienceHall,MusicRoom,Library,EmbroideryRoom,
        Bedroom,GuestRoom,ServantRoom,Wardrobe,DressingRoom,ReadingRoom,PrivateRoom,Parlour,WineRoom,
        LivingRoom,DiningRoom,CommonRoom,Washhouse,Storeroom,Attic,Cellar,Dormitory,
        MoneyChanger,Cashbox,FabricShop,Warehouse,BackShop,Entrance,
        Tavern,TavernCounter,TavernTables,
        Bakery,DyeWorks,WorkYard,Shop,Tailor,Loom,DryingRoom,
        Apothecary,Goldsmith,Barber,GuildHall,Laboratory,Bookshop,Cobbler,
        // A tenement home off a common corridor, one room behind the other: the sala where the household
        // lives and cooks, the camera where it sleeps, and before them the room of its trade.
        Dwelling,Chamber,Workroom,Landing
    }
    // Whose home it is: it decides what its rooms hold.
    public enum HomeTrade {None,Baker,Weaver,Spinner,Dyer,Porter,Cutpurse,Carpenter,Washerwoman,Burglar,Cobbler}
    public enum RoofUse {Hatch,Tiles,Pitch,Ridge,Terrace,OpenCourt,Altana,Gallery,Dormer,Pergola,Canopy,DryingRack,Platform}

    public sealed class AtlasFloor
    {
        public readonly RoomUse[] Rooms;
        public readonly (int A,int B)[] Doors,Open;
        public readonly (char Side,int Cell)[] Entrances;
        // A cell of the north or south row shared out among households side by side, west to east. Their
        // homes reach across the middle row to a corridor of this width, each with its own front door.
        public readonly (int Cell,HomeTrade[] Trades)[] Homes;
        public readonly float Corridor;
        public AtlasFloor(RoomUse[] rooms,(int,int)[] doors,(int,int)[]? open=null,(char,int)[]? entrances=null,
            (int,HomeTrade[])[]? homes=null,float corridor=0)
        {Rooms=rooms;Doors=doors;Open=open??new (int,int)[0];Entrances=entrances??new (char,int)[0];Homes=homes??new (int,HomeTrade[])[0];
            Corridor=corridor;}
    }
    public sealed class AtlasBuilding
    {
        public readonly char Id;
        public readonly string Name;
        public readonly float X,Y,Width,Depth;
        public readonly float[] AxisX,AxisY,Heights;
        public readonly int[] Stairs;
        public readonly AtlasFloor[] Floors;
        public readonly RoofUse[] Roof;
        public AtlasBuilding(char id,string name,float x,float y,float width,float depth,float[] axisX,float[] axisY,
            float[] heights,int[] stairs,RoofUse[] roof,params AtlasFloor[] floors)
        {Id=id;Name=name;X=x;Y=y;Width=width;Depth=depth;AxisX=axisX;AxisY=axisY;Heights=heights;Stairs=stairs;Roof=roof;Floors=floors;}
    }
    public readonly struct AtlasSpan
    {
        public readonly string Id;
        public readonly char From,To;
        public readonly float X0,Y0,X1,Y1,Z0,Z1,Width;
        public readonly int FromCell,ToCell;
        public AtlasSpan(string id,char from,char to,float x0,float y0,float x1,float y1,float z0,float z1,float width,int fromCell,int toCell)
        {Id=id;From=from;To=to;X0=x0;Y0=y0;X1=x1;Y1=y1;Z0=z0;Z1=z1;Width=width;FromCell=fromCell;ToCell=toCell;}
    }

    // Piazza del Pavone, revision 1: the owner's level design atlas (#312). Coordinates are the atlas's
    // own: metres from the north-west corner, x east, y south. Cells run 0-8, rows north to south.
    public static class PiazzaAtlas
    {
        public const float Width=160,Depth=128,DoorWidth=1.6f,DoorHeight=2.6f,PortalWidth=2.4f;
        // Between two homes, and between one room of a home and the next, with how deep the rooms
        // at its two ends are. The sala between them takes what is left.
        public const float PartyWall=.2f,Screen=.16f,InnerDoor=1.4f,WorkroomDepth=2.8f,CameraDepth=3.3f;

        private static readonly (int,int)[] Ring={(0,1),(1,2),(2,5),(5,8),(8,7),(7,6),(6,3),(3,0)};
        private static (int,int)[] With(params (int,int)[] more)
        {
            var doors=new List<(int,int)>(Ring);doors.AddRange(more);return doors.ToArray();
        }
        // The two ways the atlas joins the middle cell to the rest.
        private static (int,int)[] Cross=>With((1,4),(4,7),(3,4));
        private static (int,int)[] FullCross=>With((1,4),(4,7),(3,4),(4,5));
        private static (int,int)[] WestCross=>With((3,4),(4,5),(4,7));
        // A tenement floor: the stairs give onto the common corridor, and each home has one door off it.
        private static (int,int)[] Tenement=>new[]{(0,3),(3,4),(4,5),(5,8),(1,4),(4,7),(2,5),(3,6)};

        public static readonly AtlasBuilding[] Buildings=
        {
            new AtlasBuilding('A',"Palazzo dei Velluti",13,12,38,30,new[]{0,.29f,.68f,1},new[]{0,.31f,.67f,1},
                new[]{0,4.2f,8f,11.5f},new[]{0,8},
                new[]{RoofUse.Hatch,RoofUse.Tiles,RoofUse.Tiles,RoofUse.Tiles,RoofUse.OpenCourt,RoofUse.Terrace,RoofUse.Tiles,RoofUse.Tiles,RoofUse.Hatch},
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.Kitchen,RoomUse.Pantry,RoomUse.PorterLodge,RoomUse.Courtyard,RoomUse.Archive,RoomUse.Stable,RoomUse.Passage,RoomUse.Stair},
                    FullCross,entrances:new[]{('S',7),('E',5)}),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.BanquetHall,RoomUse.Study,RoomUse.Loggia,RoomUse.Void,RoomUse.Loggia,RoomUse.Passage,RoomUse.GreatHall,RoomUse.Stair},
                    Ring,open:new[]{(6,7)}),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.Bedroom,RoomUse.Wardrobe,RoomUse.Loggia,RoomUse.Void,RoomUse.Loggia,RoomUse.GuestRoom,RoomUse.ServantRoom,RoomUse.Stair},
                    Ring)),
            new AtlasBuilding('B',"Villa degli Aironi",61,12,47,30,new[]{0,.31f,.65f,1},new[]{0,.3f,.68f,1},
                new[]{0,4.2f,8f,10.2f},new[]{0,8},
                new[]{RoofUse.Hatch,RoofUse.Tiles,RoofUse.Tiles,RoofUse.Altana,RoofUse.OpenCourt,RoofUse.Tiles,RoofUse.Tiles,RoofUse.Tiles,RoofUse.Hatch},
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.CarriageHouse,RoomUse.Kitchen,RoomUse.ServiceRoom,RoomUse.Garden,RoomUse.Pantry,RoomUse.WaitingRoom,RoomUse.Portico,RoomUse.Stair},
                    FullCross,entrances:new[]{('S',7),('W',3)}),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.AudienceHall,RoomUse.Bedroom,RoomUse.Loggia,RoomUse.Void,RoomUse.Gallery,RoomUse.MusicRoom,RoomUse.Library,RoomUse.Stair},
                    Ring,open:new[]{(7,6)}),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.GuestRoom,RoomUse.Wardrobe,RoomUse.Gallery,RoomUse.Void,RoomUse.Gallery,RoomUse.ServantRoom,RoomUse.EmbroideryRoom,RoomUse.Stair},
                    Ring)),
            new AtlasBuilding('C',"Casa del Cambio",119,12,28,34,new[]{0,.33f,.68f,1},new[]{0,.28f,.66f,1},
                new[]{0,4.2f,8f,11.5f},new[]{0,8},
                new[]{RoofUse.Hatch,RoofUse.Pitch,RoofUse.Pitch,RoofUse.Pitch,RoofUse.Ridge,RoofUse.Pitch,RoofUse.Pitch,RoofUse.Terrace,RoofUse.Hatch},
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.MoneyChanger,RoomUse.Cashbox,RoomUse.FabricShop,RoomUse.Passage,RoomUse.Warehouse,RoomUse.BackShop,RoomUse.Entrance,RoomUse.Stair},
                    Cross,entrances:new[]{('W',3),('S',7)}),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.LivingRoom,RoomUse.Bedroom,RoomUse.Study,RoomUse.Corridor,RoomUse.Kitchen,RoomUse.Bedroom,RoomUse.DiningRoom,RoomUse.Stair},
                    Cross,open:new[]{(4,7)}),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.Bedroom,RoomUse.Bedroom,RoomUse.Washhouse,RoomUse.Corridor,RoomUse.Storeroom,RoomUse.Study,RoomUse.Bedroom,RoomUse.Stair},
                    Cross)),
            new AtlasBuilding('D',"Casa della Lanterna",119,55,28,26,new[]{0,.3f,.69f,1},new[]{0,.31f,.65f,1},
                new[]{0,4.2f,8f,11.5f},new[]{2,6},
                new[]{RoofUse.Pitch,RoofUse.Tiles,RoofUse.Hatch,RoofUse.Tiles,RoofUse.Ridge,RoofUse.Altana,RoofUse.Hatch,RoofUse.Terrace,RoofUse.Terrace},
                new AtlasFloor(new[]{RoomUse.Wardrobe,RoomUse.WineRoom,RoomUse.Stair,RoomUse.Entrance,RoomUse.Parlour,RoomUse.ServiceRoom,RoomUse.Stair,RoomUse.Kitchen,RoomUse.BackShop},
                    WestCross,entrances:new[]{('W',3),('E',5)}),
                new AtlasFloor(new[]{RoomUse.PrivateRoom,RoomUse.Parlour,RoomUse.Stair,RoomUse.Corridor,RoomUse.GreatHall,RoomUse.Balcony,RoomUse.Stair,RoomUse.Bedroom,RoomUse.PrivateRoom},
                    WestCross,open:new[]{(4,5)}),
                new AtlasFloor(new[]{RoomUse.Bedroom,RoomUse.DressingRoom,RoomUse.Stair,RoomUse.Bedroom,RoomUse.Corridor,RoomUse.Wardrobe,RoomUse.Stair,RoomUse.Bedroom,RoomUse.ReadingRoom},
                    WestCross)),
            new AtlasBuilding('E',"Locanda del Gallo",119,90,28,26,new[]{0,.31f,.68f,1},new[]{0,.33f,.67f,1},
                new[]{0,4.2f,8f,11.2f},new[]{0,8},
                new[]{RoofUse.Hatch,RoofUse.Pitch,RoofUse.Pitch,RoofUse.Gallery,RoofUse.Ridge,RoofUse.Pitch,RoofUse.Pitch,RoofUse.Dormer,RoofUse.Hatch},
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.Entrance,RoomUse.Kitchen,RoomUse.Entrance,RoomUse.Tavern,RoomUse.TavernCounter,RoomUse.Cellar,RoomUse.TavernTables,RoomUse.Stair},
                    Cross,open:new[]{(4,7)},entrances:new[]{('W',3),('N',1)}),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.GuestRoom,RoomUse.GuestRoom,RoomUse.Gallery,RoomUse.Corridor,RoomUse.GuestRoom,RoomUse.GuestRoom,RoomUse.Washhouse,RoomUse.Stair},
                    Cross),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.Dormitory,RoomUse.Dormitory,RoomUse.Attic,RoomUse.Corridor,RoomUse.Storeroom,RoomUse.Bedroom,RoomUse.Pantry,RoomUse.Stair},
                    Cross)),
            new AtlasBuilding('F',"Corte dei Tintori",65,92,43,24,new[]{0,.3f,.66f,1},new[]{0,.32f,.67f,1},
                new[]{0,4f,8.4f},new[]{0,8},
                new[]{RoofUse.Hatch,RoofUse.Terrace,RoofUse.Tiles,RoofUse.Platform,RoofUse.DryingRack,RoofUse.Platform,RoofUse.Pitch,RoofUse.Pitch,RoofUse.Hatch},
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.Entrance,RoomUse.Bakery,RoomUse.DyeWorks,RoomUse.WorkYard,RoomUse.Shop,RoomUse.Storeroom,RoomUse.Passage,RoomUse.Stair},
                    WestCross,open:new[]{(3,4)},entrances:new[]{('N',1),('S',7),('E',5)}),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.Dwelling,RoomUse.Dwelling,RoomUse.Landing,RoomUse.Landing,RoomUse.Landing,RoomUse.Dwelling,RoomUse.Dwelling,RoomUse.Stair},
                    Tenement,homes:new[]
                    {
                        (1,new[]{HomeTrade.Baker,HomeTrade.Weaver,HomeTrade.Spinner}),(2,new[]{HomeTrade.Dyer,HomeTrade.Porter}),
                        (6,new[]{HomeTrade.Cutpurse,HomeTrade.Carpenter}),(7,new[]{HomeTrade.Washerwoman,HomeTrade.Burglar,HomeTrade.Cobbler})
                    },corridor:2.4f)),
            new AtlasBuilding('G',"Loggia degli Speziali",13,92,41,24,new[]{0,.3f,.68f,1},new[]{0,.34f,.65f,1},
                new[]{0,4f,8.4f},new[]{0,8},
                new[]{RoofUse.Hatch,RoofUse.Canopy,RoofUse.Terrace,RoofUse.Pergola,RoofUse.Terrace,RoofUse.Platform,RoofUse.Terrace,RoofUse.Canopy,RoofUse.Hatch},
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.Gallery,RoomUse.Apothecary,RoomUse.Portico,RoomUse.Gallery,RoomUse.Goldsmith,RoomUse.Warehouse,RoomUse.Barber,RoomUse.Stair},
                    Cross,open:new[]{(3,4)},entrances:new[]{('W',3),('N',1),('E',5),('S',7)}),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.GuildHall,RoomUse.Archive,RoomUse.Storeroom,RoomUse.Gallery,RoomUse.Laboratory,RoomUse.Study,RoomUse.ServantRoom,RoomUse.Stair},
                    Cross)),
            new AtlasBuilding('H',"Casa dei Tessitori",13,52,38,28,new[]{0,.3f,.66f,1},new[]{0,.32f,.65f,1},
                new[]{0,4.2f,8f,11f},new[]{0,8},
                new[]{RoofUse.Hatch,RoofUse.Pitch,RoofUse.Pitch,RoofUse.Ridge,RoofUse.Pitch,RoofUse.Terrace,RoofUse.Pitch,RoofUse.Dormer,RoofUse.Hatch},
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.Bookshop,RoomUse.Storeroom,RoomUse.Entrance,RoomUse.Passage,RoomUse.Cobbler,RoomUse.Storeroom,RoomUse.Entrance,RoomUse.Stair},
                    WestCross,entrances:new[]{('W',3),('E',5),('S',7)}),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.LivingRoom,RoomUse.Bedroom,RoomUse.Kitchen,RoomUse.Corridor,RoomUse.Kitchen,RoomUse.Bedroom,RoomUse.DiningRoom,RoomUse.Stair},
                    WestCross,open:new[]{(4,7)}),
                new AtlasFloor(new[]{RoomUse.Stair,RoomUse.Bedroom,RoomUse.Study,RoomUse.Washhouse,RoomUse.Corridor,RoomUse.Bedroom,RoomUse.Attic,RoomUse.CommonRoom,RoomUse.Stair},
                    WestCross))
        };

        // What a street door is: the loggias and the bankers', the inn's and the workshops' stand open for trade,
        // a guard keeps the main portal of the two great palaces and every other is kept shut.
        public static DoorKind Portal(AtlasBuilding b,char side,int cell)
        {
            if(b.Id=='A'||b.Id=='B')return side=='S'&&cell==7?DoorKind.Guarded:DoorKind.House;
            if(b.Id=='D')return DoorKind.House;
            if(b.Id=='C'||b.Id=='E'||b.Id=='G')return DoorKind.Shop;
            var use=b.Floors[0].Rooms[cell];
            return use==RoomUse.Shop||use==RoomUse.Cobbler?DoorKind.Shop:DoorKind.House;
        }
        // When the evening comes the shops close, and so do the villa and the house of the lantern.
        public static bool ShutsAtNight(AtlasBuilding b,DoorKind kind)=>
            kind!=DoorKind.Guarded&&(kind==DoorKind.Shop||b.Id=='A'||b.Id=='B'||b.Id=='D');

        // Covered bridges at the first floor.
        public static readonly AtlasSpan[] Bridges=
        {
            new AtlasSpan("P1",'A','H',22,42,22,52,4.2f,4.2f,2.8f,6,0),
            new AtlasSpan("P2",'C','D',140,46,140,55,4.2f,4.2f,2.4f,8,2)
        };
        // Service links between roofs: platforms with a short jump, a beam, a stepped scaffold.
        public static readonly AtlasSpan[] RoofLinks=
        {
            new AtlasSpan("R1",'A','B',51,27,61,27,11.5f,10.2f,2.4f,5,3),
            new AtlasSpan("R2",'G','F',54,104,65,104,8.4f,8.4f,1.5f,5,3),
            new AtlasSpan("R3",'F','E',108,103,119,103,8.4f,11.2f,1.6f,5,3)
        };
        // Hoists: building, facade point and roof height.
        public static readonly (string Id,char Building,float X,float Y,float Z)[] Pulleys=
        {
            ("C1",'A',51,29,11.5f),("C2",'D',147,69,11.5f),("C3",'F',86,92,8.4f)
        };
        public static readonly (float X,float Y)[] Spawns=
        {
            (7,46),(55,7),(113,7),(153,49),(153,85),(113,121),(59,121),(7,85)
        };
        // Facades beyond the streets that close the quarter: x0, x1, y0, y1.
        public static readonly (float X0,float X1,float Y0,float Y1)[] Backdrop=
        {
            (0,10,0,9),(16,48,0,8),(65,101,0,7),(125,160,0,7),
            (0,7,15,38),(0,7,58,78),(0,7,96,118),
            (151,160,16,40),(152,160,59,78),(153,160,96,116),
            (0,40,121,128),(69,105,121,128),(123,160,121,128)
        };
        public const float FountainX=88,FountainY=68,LoggiaX=75,LoggiaY=53,WellX=111,WellY=87,ShrineX=112,ShrineY=51;
        // Six market stalls, 7 x 3 m, in two rows.
        public static readonly (float X,float Y)[] Stalls={(76.5f,80.5f),(85.5f,80.5f),(94.5f,80.5f),(76.5f,86.5f),(85.5f,86.5f),(94.5f,86.5f)};
        public static readonly (float X,float Y)[] Carts={(58,62.5f),(58,66.5f)};
    }
}
