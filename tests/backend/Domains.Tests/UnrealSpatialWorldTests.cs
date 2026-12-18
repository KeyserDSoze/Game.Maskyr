using Game.Maskyr.UnrealWorker;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;
public sealed class UnrealSpatialWorldTests
{
    private sealed class Api:IUnrealSpatialApi
    {
        public int Version{get;set;}=1;
        public int Boxes,Ends,Sweeps;
        public int Status;
        public int Begin()=>0;
        public int End(){Ends++;return 0;}
        public int AddBox(SpatialBox box){Boxes++;return Status;}
        public int Register(int id,SpatialPoint p)=>Status;
        public int Place(int id,SpatialPoint p)=>Status;
        public int Sweep(int id,SpatialPoint a,SpatialPoint b){Sweeps++;return Status;}
        public int Support(int id,SpatialPoint p)=>Status;
        public int Visible(int id,bool v)=>Status;
        public int Line(int a,int b,SpatialPoint p,SpatialPoint q)=>Status;
    }
    [Fact]
    public void NativeWorldLoadsCanonicalBoxesAndDistinguishesBlockedFromFault()
    {
        var d=VerticalDistrict.Create();var api=new Api();
        using(var world=new UnrealSpatialWorld(api,d))
        {
            Assert.Equal(d.Boxes.Count,api.Boxes);
            Assert.True(world.Register(1,new(0,0,0)));
            Assert.True(world.TrySweep(1,new(0,0,0),new(0,0,1)));
            api.Status=1;
            Assert.False(world.TrySweep(1,new(0,0,1),new(0,0,2)));
            Assert.False(world.HasSupport(1,new(0,0,2)));
            api.Status=-1;
            Assert.Throws<InvalidOperationException>(()=>world.TrySweep(1,new(0,0,1),new(0,0,2)));
            Assert.Throws<ArgumentOutOfRangeException>(()=>world.TrySweep(1,new(0,0,1),new(0,0,100)));
            api.Status=0;
        }
        Assert.Equal(1,api.Ends);
    }
    [Fact]
    public void MissingAbiOrFaultedGeometryCannotFallBack()
    {
        var d=VerticalDistrict.Create();var api=new Api{Version=2};
        Assert.Throws<NotSupportedException>(()=>new UnrealSpatialWorld(api,d));
        Assert.Equal(0,api.Boxes);
        api.Version=1;api.Status=-1;
        Assert.Throws<InvalidOperationException>(()=>new UnrealSpatialWorld(api,d));
        Assert.Equal(1,api.Ends);
    }
}
