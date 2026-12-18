using System.IO;
using Maskyr.Networking;
using Maskyr.Rules;
using NUnit.Framework;

namespace Maskyr.Tests
{
    public sealed class SnapshotValidationTests
    {
        private static SnapshotMessage Live(int tick=3,int ack=1,bool ranked=false)
        {
            return new SnapshotMessage{version=1,state="running",tick=tick,
                remainingMs=480000-(long)tick*1000/AuthoritativeArena.TickRate,map=ArenaLayout.Flat,
                self=new PrivateMessage{entityId=9,x=1,z=2,alive=true,acknowledgedSequence=ack,equippedMask=ranked?2:255},
                entities=new[]{new EntityMessage{entityId=9,appearance=0,x=1,z=2,facingZ=1,visible=true}}};
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ObservationChecksOwnProjectionBeforePresentation(bool ranked)
        {
            var frame=Live(ranked:ranked);
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateObservation(null,frame,ranked,1,false));
            frame.self.x=1.5f;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(null,frame,ranked,1,false));
            frame.self.x=1;frame.self.alive=false;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(null,frame,ranked,1,false));
            frame.self.alive=true;frame.entities[0].speed=float.NaN;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(null,frame,ranked,1,false));
            frame.entities[0].speed=0;frame.entities=new[]{frame.entities[0],frame.entities[0]};
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(null,frame,ranked,1,false));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ObservationAllowsDroppedAndRepeatedFramesButRejectsRegressions(bool ranked)
        {
            var previous=Live(3,4,ranked);
            var next=Live(12,5,ranked);
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateObservation(previous,next,ranked,5,false));
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateObservation(next,next,ranked,5,false));
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(next,previous,ranked,5,false));
            next.self.acknowledgedSequence=3;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(previous,next,ranked,5,false));
            next.self.acknowledgedSequence=6;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(previous,next,ranked,5,false));
            next.self.acknowledgedSequence=5;next.map=ArenaLayout.Courtyard;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(previous,next,ranked,5,false));
            next.map=ArenaLayout.Flat;next.self.entityId=10;next.entities[0].entityId=10;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(previous,next,ranked,5,false));
            next.self.entityId=9;next.entities[0].entityId=9;next.remainingMs++;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(previous,next,ranked,5,false));
        }

        [Test] public void EmptyWaitingAbortAndFirstResumeBaselineAreExplicit()
        {
            var waiting=new SnapshotMessage{version=1,state="waiting",tick=0,remainingMs=480000};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateObservation(null,waiting,false,0,false));
            var live=Live(12,75);
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(null,live,false,0,false));
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateObservation(null,live,false,0,true));
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(live,waiting,false,75,true));
            var abort=new SnapshotMessage{version=1,state="aborted",tick=0,remainingMs=480000};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateObservation(live,abort,true,75,false));
            var missing=Live();missing.self=null;missing.entities=null;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(null,missing,false,1,false));
            var finished=Live(14400,75);finished.state="finished";finished.outcome="draw";
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateObservation(live,finished,false,75,false));
            finished.outcome=null;
            Assert.Throws<InvalidDataException>(()=>SnapshotValidation.ValidateObservation(live,finished,false,75,false));
        }

        [Test] public void InputWindowNeverAdvancesBeyondActualAcknowledgement()
        {
            var last=SnapshotValidation.NextInput(1023,0,1,0,true,2);
            Assert.AreEqual(1024,last.sequence);Assert.IsTrue(last.strike);Assert.AreEqual(2,last.ability);
            var retry=SnapshotValidation.NextInput(1024,0,1,1,true,2);
            Assert.AreEqual(1024,retry.sequence);Assert.AreEqual(0,retry.x);Assert.AreEqual(0,retry.z);
            Assert.IsFalse(retry.strike);Assert.AreEqual(0,retry.ability);
            var recovered=SnapshotValidation.NextInput(1024,1,0,1,false,3);
            Assert.AreEqual(1025,recovered.sequence);Assert.AreEqual(3,recovered.ability);
            Assert.IsNull(SnapshotValidation.NextInput(1025,0,0,0,false,0));
            Assert.IsNull(SnapshotValidation.NextInput(int.MaxValue,int.MaxValue,0,0,false,0));
            Assert.AreEqual(int.MaxValue,SnapshotValidation.NextInput(int.MaxValue-1,int.MaxValue-1,0,0,false,0).sequence);
        }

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
