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

        [Test] public void ModeAndContractHintMustMatchTheAdmission()
        {
            var frame=new SnapshotMessage{mode=PracticeModeCatalog.Assassinate,self=new PrivateMessage{targetAppearance=-1}};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateMode(frame,PracticeModeCatalog.Assassinate));
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateMode(frame,PracticeModeCatalog.Deathmatch));
            frame.self.targetAppearance=0;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateMode(frame,PracticeModeCatalog.Assassinate));
            frame.mode=PracticeModeCatalog.Wanted;frame.self.contractRemainingMs=30001;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateMode(frame,PracticeModeCatalog.Wanted));
        }

        [Test] public void TeamFieldsArePrivateAndModeSpecific()
        {
            var frame=new SnapshotMessage{mode=PracticeModeCatalog.Manhunt,self=new PrivateMessage{
                targetAppearance=-1,team=2,round=1,hunter=false,roundRemainingMs=240000}};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateMode(frame,PracticeModeCatalog.Manhunt));
            frame.self.hunter=true;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateMode(frame,PracticeModeCatalog.Manhunt));
            frame.mode=PracticeModeCatalog.Assassinate;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateMode(frame,PracticeModeCatalog.Assassinate));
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
