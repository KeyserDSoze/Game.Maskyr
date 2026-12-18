using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class PinnedArenaLoadoutTests
{
    private static ArenaLoadout[] Pins()=>[new(1,0,2),new(2,0,1),new(3,2,4),new(4,3,128)];

    [Fact]
    public void RestrictedArenaUsesExactAppearanceAndNeverExecutesUnequippedEffects()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},24,17,60,new FlatArenaWorld(),PracticeModeCatalog.Deathmatch,Pins());
        var own=arena.PrivateFor(1);
        Assert.Equal(2,own.EquippedMask);
        Assert.Equal(0,arena.PublicSnapshot().Single(e=>e.EntityId==own.EntityId).Appearance);
        Assert.Equal(0,arena.PublicSnapshot().Single(e=>e.EntityId==arena.PrivateFor(2).EntityId).Appearance);
        Assert.True(arena.Submit(1,new ArenaInput(1,0,0,false,8)));
        arena.Step();
        Assert.Equal(own.X,arena.PrivateFor(1).X);Assert.Equal(own.Z,arena.PrivateFor(1).Z);
        Assert.Equal(0,arena.PrivateFor(1).Skills.BlinkCooldownMs);
        Assert.True(arena.Submit(1,new ArenaInput(2,0,0,false,2)));
        arena.Step();
        Assert.Single(arena.PublicSmoke());
        Assert.True(arena.PrivateFor(1).SmokeCooldownMs>0);
        Assert.Equal(1,arena.PrivateFor(2).EquippedMask);
    }

    [Fact]
    public void StableContentIdsMapToPrivateSlotCodes()
    {
        var pin=ArenaLoadout.FromIds(1,"phantom",new[]{"smoke","blink"});
        Assert.Equal(3,pin.Appearance);Assert.Equal(130,pin.EquippedMask);
        Assert.Throws<ArgumentException>(()=>ArenaLoadout.FromIds(1,"unknown",new[]{"smoke"}));
        Assert.Throws<ArgumentException>(()=>ArenaLoadout.FromIds(1,"noble",new[]{"smoke","smoke"}));
        Assert.Throws<ArgumentException>(()=>ArenaLoadout.FromIds(1,"noble",new[]{"unknown"}));
    }

    [Fact]
    public void PinsAreValidatedAndCopiedBeforeSimulation()
    {
        var pins=Pins();
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,60,new FlatArenaWorld(),PracticeModeCatalog.Deathmatch,pins);
        pins[0]=new ArenaLoadout(1,3,255);
        Assert.Equal(2,arena.PrivateFor(1).EquippedMask);
        Assert.Throws<ArgumentException>(()=>new AuthoritativeArena(new[]{1,2,3,4},0,7,60,new FlatArenaWorld(),PracticeModeCatalog.Deathmatch,pins));
        Assert.Throws<ArgumentException>(()=>new AuthoritativeArena(new[]{1,2,3,4},0,7,60,new FlatArenaWorld(),PracticeModeCatalog.Manhunt,Pins()));
        Assert.Throws<ArgumentException>(()=>new AuthoritativeArena(new[]{1,2,3,4},0,7,60,new FlatArenaWorld(),PracticeModeCatalog.Deathmatch,Pins().Take(3).ToArray()));
    }

    [Fact]
    public void PrivateWorkerStartAndSnapshotCarryPinsButPublicEntitiesDoNot()
    {
        var start=SceneBridgeCodec.DecodeStart(SceneBridgeCodec.EncodeStart(7,24,480,PracticeModeCatalog.Deathmatch,Pins()));
        Assert.Equal(Pins(),start.Loadouts);
        var arena=new AuthoritativeArena(new[]{1,2,3,4},24,start.Seed,start.Seconds,new FlatArenaWorld(),start.Mode,start.Loadouts);
        var frame=SceneBridgeCodec.DecodeSnapshot(SceneBridgeCodec.EncodeSnapshot(SceneBridgeFrame.Capture(arena)));
        Assert.Equal(new[]{2,1,4,128},frame.Private.Select(p=>p.EquippedMask));
        Assert.DoesNotContain(typeof(ArenaEntity).GetFields(),f=>f.Name.Contains("equip",StringComparison.OrdinalIgnoreCase));
        Assert.Empty(SceneBridgeCodec.DecodeStart(SceneBridgeCodec.EncodeStart(7,24,480)).Loadouts);
        Assert.Throws<InvalidDataException>(()=>SceneBridgeCodec.EncodeStart(7,24,480,PracticeModeCatalog.Manhunt,Pins()));
    }
}
