using System.IO;
using Maskyr.Networking;
using Maskyr.Rules;
using NUnit.Framework;

namespace Maskyr.Tests
{
    public sealed class SnapshotValidationTests
    {
        [Test] public void UnknownMapCannotSilentlyUseFlatPresentation()
        {
            Assert.AreEqual(ArenaLayout.Flat,SnapshotValidation.Map(null));
            Assert.AreEqual(ArenaLayout.Courtyard,SnapshotValidation.Map(ArenaLayout.Courtyard));
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.Map("future-map"));
        }

        [Test] public void EffectCountAndEntityPopulationAreBounded()
        {
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateEffects(new SnapshotMessage{smoke=new SmokeMessage[5]}));
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateEffects(new SnapshotMessage{entities=new EntityMessage[309]}));
        }

        [Test] public void SmokeRequiresUniqueIdsFinitePositionsAndExpectedRadius()
        {
            var a=new SmokeMessage{effectId=1,x=0,z=0,radius=3,endsAtMs=3000};
            var b=new SmokeMessage{effectId=2,x=1,z=1,radius=3,endsAtMs=3000};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateEffects(new SnapshotMessage{smoke=new[]{a,b}}));
            b.effectId=1;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateEffects(new SnapshotMessage{smoke=new[]{a,b}}));
            b.effectId=2;b.x=float.NaN;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateEffects(new SnapshotMessage{smoke=new[]{a,b}}));
        }
    }
}
