using Maskyr.Networking;
using NUnit.Framework;
using UnityEngine;

namespace Maskyr.Tests
{
    public sealed class ProfileWireTests
    {
        [Test] public void RatingHistoryWireRejectsInvalidOrderCursorAndDuplicateMatch()
        {
            RankedRatingHistoryItemMessage Item(long played,int before,int after)=>new RankedRatingHistoryItemMessage{
                matchId=System.Guid.NewGuid().ToString("D"),policyVersion="elo-v1",before=before,after=after,
                playedAfter=played,delta=after-before,closedAt="2026-12-14T12:00:00Z"};
            var page=new RankedRatingHistoryMessage{items=new[]{Item(3,1016,1020),Item(2,1000,1016)},hasMore=true,nextBeforePlayed=2};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRatingHistory(page,2));
            page.nextBeforePlayed=3;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRatingHistory(page,2));
            page.nextBeforePlayed=2;page.items[1].matchId=page.items[0].matchId;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRatingHistory(page,2));
            page.items[1]=Item(4,1000,1016);
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRatingHistory(page,2));
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRatingHistory(new RankedRatingHistoryMessage{items=new RankedRatingHistoryItemMessage[0]},20));
        }

        [Test] public void RatingStandingWireRequiresPlacementAndValidRank()
        {
            var standing=new RankedRatingStandingMessage{policyVersion="elo-v1",rating=1000,played=0,tier="provisional",peakRating=1000,participants=12};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRatingStanding(standing));
            standing.hasPosition=true;standing.position=1;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRatingStanding(standing));
            standing.played=10;standing.tier="silver";
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRatingStanding(standing));
            standing.position=13;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRatingStanding(standing));
            standing.position=1;standing.peakRating=999;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRatingStanding(standing));
        }

        [Test] public void RankedResumeTicketIsShortLivedAndExactMatchOnly()
        {
            var now=new System.DateTimeOffset(2026,12,14,12,0,0,System.TimeSpan.Zero);
            var match=System.Guid.NewGuid();
            var ticket=new TicketMessage{matchId=match.ToString("D"),token=new string('A',64),expiresAt=now.AddSeconds(10).ToString("O")};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRankedResumeTicket(ticket,match,now));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedResumeTicket(ticket,System.Guid.NewGuid(),now));
            ticket.expiresAt=now.AddSeconds(16).ToString("O");
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedResumeTicket(ticket,match,now));
            ticket.expiresAt=now.ToString("O");
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedResumeTicket(ticket,match,now));
        }

        [Test] public void PrivateRatingWireValidatesTierBoundsAndExactReceipt()
        {
            var rating=new RankedRatingMessage{policyVersion="elo-v1",rating=1000,played=0,tier="provisional"};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRating(rating));
            rating.rating=1016;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRating(rating));
            rating.played=10;rating.tier="silver";
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRating(rating));
            rating.tier="gold";
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRating(rating));
            var match=System.Guid.NewGuid();
            var receipt=new RankedRatingChangeMessage{matchId=match.ToString("D"),policyVersion="elo-v1",before=1000,after=1016,playedAfter=1,delta=16};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRatingChange(receipt,match));
            receipt.delta=99;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRatingChange(receipt,match));
            receipt.delta=16;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRatingChange(receipt,System.Guid.NewGuid()));
            receipt.after=1033;receipt.delta=33;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRatingChange(receipt,match));
            Assert.IsNull(typeof(RankedRatingMessage).GetField("players"));
        }

        [Test] public void AutomaticRankedTicketIsBoundedAndNeverIncludesRosterOrGrant()
        {
            var now=new System.DateTimeOffset(2026,12,14,12,0,0,System.TimeSpan.Zero);
            var ticket=new TicketMessage{matchId=System.Guid.NewGuid().ToString("D"),token=new string('A',64),expiresAt=now.AddSeconds(45).ToString("O")};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRankedTicket(ticket,now));
            ticket.expiresAt=now.ToString("O");
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedTicket(ticket,now));
            ticket.expiresAt=now.AddMinutes(2).ToString("O");
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedTicket(ticket,now));
            ticket.expiresAt=now.AddSeconds(45).ToString("O");ticket.token=new string('Z',64);
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedTicket(ticket,now));
            Assert.IsNull(typeof(TicketMessage).GetField("runToken"));
            Assert.IsNull(typeof(TicketMessage).GetField("players"));
        }

        [Test] public void RankedQueueStatusHasOnlyOwnLeaseAndExplicitStates()
        {
            var queued=JsonUtility.FromJson<RankedQueueMessage>("{\"state\":\"queued\",\"expiresAt\":\"2026-12-14T12:00:00Z\"}");
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRankedQueue(queued));
            foreach(string state in new[]{"idle","busy","reserved","limited","full"})
                Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRankedQueue(new RankedQueueMessage{state=state}));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedQueue(new RankedQueueMessage{state="queued"}));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedQueue(new RankedQueueMessage{state="unknown"}));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedQueue(new RankedQueueMessage{state="idle",expiresAt=queued.expiresAt}));
            Assert.IsNull(typeof(RankedQueueMessage).GetField("players"));
            Assert.IsNull(typeof(RankedQueueMessage).GetField("ticket"));
        }

        [Test] public void RankedInvitationAndFrameStatesAreExplicit()
        {
            var id=System.Guid.NewGuid();
            Assert.IsTrue(SnapshotValidation.ValidRankedInvitation(id.ToString(),new string('A',64)));
            Assert.IsFalse(SnapshotValidation.ValidRankedInvitation(id.ToString(),new string('Z',64)));
            Assert.IsFalse(SnapshotValidation.ValidRankedInvitation(System.Guid.Empty.ToString(),new string('A',64)));
            var frame=new SnapshotMessage{state="settling",tick=14400,remainingMs=0,
                self=new PrivateMessage{equippedMask=2}};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateMatchState(frame,true));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateMatchState(frame,false));
            frame.state="finished";frame.outcome="draw";
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateMatchState(frame,true));
            frame.self.equippedMask=255;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateMatchState(frame,true));
            frame.self.equippedMask=2;frame.tick=14399;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateMatchState(frame,true));
            frame.state="aborted";frame.tick=0;frame.outcome=null;frame.self=null;
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateMatchState(frame,true));
        }

        [Test] public void RankedTransitionKeepsOwnIdentityMaskAndFrozenTerminalScore()
        {
            SnapshotMessage Frame(string state,int tick,long remaining,int score=40,int entity=12,int mask=2)=>
                new SnapshotMessage{state=state,tick=tick,remainingMs=remaining,self=new PrivateMessage
                {entityId=entity,equippedMask=mask,score=score}};
            var running=Frame("running",14397,100);
            var settling=Frame("settling",14400,0);
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRankedTransition(running,settling));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedTransition(running,Frame("settling",14400,0,40,13)));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedTransition(running,Frame("settling",14400,0,40,12,1)));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedTransition(settling,running));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedTransition(settling,Frame("finished",14400,0,50)));
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRankedTransition(settling,Frame("finished",14400,0)));
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRankedTransition(running,new SnapshotMessage{state="aborted"}));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateMatchState(Frame("running",14397,101),true));
        }

        [Test] public void RankedInviteAndReceiptLabelsAreAvailableInBothLanguages()
        {
            foreach(string key in new[]{"ranked-local-start","profile-ranked-save","network-ranked-invite",
                "ranked-invite-rejected","ranked-running","network-settling","network-unconfirmed",
                "ranked-earned-xp","ranked-total-xp","ranked-new-unlocks","ranked-not-equipped"})
            {
                Assert.AreNotEqual("["+key+"]",Maskyr.Localization.LocalText.Get(key,"en"));
                Assert.AreNotEqual("["+key+"]",Maskyr.Localization.LocalText.Get(key,"it"));
            }
        }

        [Test] public void ExactRankedReceiptRejectsWrongMatchPracticeAndFabricatedReward()
        {
            var id=System.Guid.NewGuid();
            var receipt=new MatchHistoryItem{matchId=id.ToString(),kind="ranked",mode="deathmatch",state="completed",
                closedAt="2026-12-14T12:00:00Z",hasScore=true,score=0,outcome="Draw"};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRankedReceipt(receipt,id));
            receipt.awardedXp=100;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedReceipt(receipt,id));
            receipt.outcome="Victory";receipt.hasTotalXpAfter=true;receipt.totalXpAfter=100;
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRankedReceipt(receipt,id));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedReceipt(receipt,System.Guid.NewGuid()));
            receipt.kind="practice";
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateRankedReceipt(receipt,id));
            receipt.kind="ranked";receipt.state="aborted";receipt.hasScore=false;receipt.outcome=null;
            receipt.awardedXp=0;receipt.hasTotalXpAfter=false;receipt.totalXpAfter=0;
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateRankedReceipt(receipt,id));
        }

        [Test] public void MatchHistoryWireDistinguishesZeroScoreFromMissingScore()
        {
            var page=JsonUtility.FromJson<MatchHistoryMessage>("{\"items\":[{\"mode\":\"wanted\",\"state\":\"completed\",\"hasScore\":true,\"score\":0,\"outcome\":\"Draw\",\"awardedXp\":0},{\"mode\":\"deathmatch\",\"state\":\"aborted\",\"hasScore\":false,\"awardedXp\":0}]}");
            Assert.AreEqual(2,page.items.Length);
            Assert.IsTrue(page.items[0].hasScore);
            Assert.AreEqual(0,page.items[0].score);
            Assert.IsFalse(page.items[1].hasScore);
        }

        [Test] public void LobbyWireIsBoundedAndHasNoPublicRoster()
        {
            var status=JsonUtility.FromJson<LobbyStatusMessage>("{\"state\":\"lobby\",\"lobby\":{\"lobbyId\":\"00000000-0000-0000-0000-000000000001\",\"mode\":\"manhunt\",\"memberCount\":4,\"isOwner\":true,\"expiresAt\":\"2026-12-14T11:30:00Z\"}}");
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateLobby(status.lobby));
            Assert.IsTrue(status.lobby.isOwner);
            status.lobby.memberCount=5;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateLobby(status.lobby));
            Assert.IsNull(typeof(LobbyMessage).GetField("playerId"));
            Assert.IsNull(typeof(LobbyMessage).GetField("inviteCode"));
        }

        [Test] public void StatisticsDistinguishUnknownBestScoreFromActualZero()
        {
            var stats=JsonUtility.FromJson<PlayerStatisticsMessage>("{\"modes\":[{\"mode\":\"manhunt\",\"kind\":\"practice\",\"completed\":1,\"scored\":1,\"hasBestScore\":true,\"bestScore\":0},{\"mode\":\"wanted\",\"aborted\":1,\"hasBestScore\":false}]}");
            Assert.AreEqual(2,stats.modes.Length);
            Assert.IsTrue(stats.modes[0].hasBestScore);
            Assert.AreEqual(0,stats.modes[0].bestScore);
            Assert.IsFalse(stats.modes[1].hasBestScore);
        }

        [Test] public void SeasonWireDistinguishesUnrankedAndRankedPosition()
        {
            var season=JsonUtility.FromJson<RankedSeasonMessage>("{\"state\":\"active\",\"seasonKey\":\"alpha\",\"points\":3,\"hasPosition\":true,\"position\":1,\"participants\":4}");
            Assert.IsTrue(season.hasPosition);Assert.AreEqual(1,season.position);Assert.AreEqual(4,season.participants);
            var unranked=JsonUtility.FromJson<RankedSeasonMessage>("{\"state\":\"active\",\"hasPosition\":false}");
            Assert.IsFalse(unranked.hasPosition);
        }

        [Test] public void SeasonValidationRejectsContradictoryOrMalformedViews()
        {
            var season=JsonUtility.FromJson<RankedSeasonMessage>("{\"state\":\"active\",\"seasonKey\":\"alpha-1\",\"startsAt\":\"2026-12-01T00:00:00Z\",\"endsAt\":\"2027-01-01T00:00:00Z\",\"participants\":4,\"hasPosition\":false}");
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateSeason(season));
            season.played=1;season.victories=1;season.points=3;season.hasPosition=true;season.position=1;
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateSeason(season));
            season.position=5;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateSeason(season));
            season.position=1;season.endsAt="2026-11-01T00:00:00Z";
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateSeason(season));
        }

        [Test] public void InactiveSeasonAndUnrankedLabelAreExplicit()
        {
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateSeason(new RankedSeasonMessage{state="inactive"}));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateSeason(new RankedSeasonMessage{state="unknown"}));
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateSeason(new RankedSeasonMessage{state="inactive",participants=4}));
            foreach(string key in new[]{"season-unranked","season-participants"})
            {
                Assert.AreNotEqual("["+key+"]",Maskyr.Localization.LocalText.Get(key,"en"));
                Assert.AreNotEqual("["+key+"]",Maskyr.Localization.LocalText.Get(key,"it"));
            }
        }

        [Test] public void SeasonArchiveRejectsDuplicateActiveAndUnsortedRows()
        {
            RankedSeasonMessage Row(string key,string start,string end)=>new RankedSeasonMessage
            {state="closed",seasonKey=key,startsAt=start,endsAt=end,played=1,victories=1,points=3,position=1,participants=4,hasPosition=true};
            var older=Row("alpha","2026-01-01T00:00:00Z","2026-02-01T00:00:00Z");
            var newer=Row("beta","2026-02-01T00:00:00Z","2026-03-01T00:00:00Z");
            var archive=new RankedSeasonHistoryMessage{items=new[]{newer,older}};
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateSeasonHistory(archive));
            archive.items=new[]{older,newer};
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateSeasonHistory(archive));
            archive.items=new[]{newer,newer};
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateSeasonHistory(archive));
            archive.items=new[]{newer};newer.state="active";
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateSeasonHistory(archive));
            newer.state="closed";newer.played=0;newer.victories=0;newer.points=0;newer.hasPosition=false;newer.position=0;
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateSeasonHistory(archive));
        }

        [Test] public void SeasonArchiveWireAndLabelsAreBounded()
        {
            var archive=JsonUtility.FromJson<RankedSeasonHistoryMessage>("{\"items\":[]}");
            Assert.DoesNotThrow(()=>SnapshotValidation.ValidateSeasonHistory(archive));
            archive.items=new RankedSeasonMessage[13];
            Assert.Throws<System.IO.InvalidDataException>(()=>SnapshotValidation.ValidateSeasonHistory(archive));
            Assert.IsNull(typeof(RankedSeasonMessage).GetField("playerId"));
            foreach(string key in new[]{"season-history","season-history-empty","season-history-provisional"})
            {
                Assert.AreNotEqual("["+key+"]",Maskyr.Localization.LocalText.Get(key,"en"));
                Assert.AreNotEqual("["+key+"]",Maskyr.Localization.LocalText.Get(key,"it"));
            }
        }

        [Test] public void BusyQueueWireDoesNotRequirePracticeAssignmentAndHasBilingualLabel()
        {
            var busy=JsonUtility.FromJson<QueueMessage>("{\"state\":\"busy\"}");
            Assert.AreEqual("busy",busy.state);
            Assert.IsTrue(string.IsNullOrEmpty(busy.matchId));
            Assert.IsFalse(busy.admitted);
            Assert.AreNotEqual("[network-busy]",Maskyr.Localization.LocalText.Get("network-busy","en"));
            Assert.AreNotEqual("[network-busy]",Maskyr.Localization.LocalText.Get("network-busy","it"));
        }

        [Test] public void QueueWireReportsOnlyOwnAdmission()
        {
            var view=JsonUtility.FromJson<QueueMessage>("{\"state\":\"assigned\",\"mode\":\"deathmatch\",\"admitted\":true}");
            Assert.IsTrue(view.admitted);
            Assert.IsNull(typeof(QueueMessage).GetField("roster"));
        }

        [Test] public void ProfileAndSavedSelectionMatchApiFields()
        {
            var profile=JsonUtility.FromJson<ProgressionMessage>("{\"level\":1,\"totalXp\":40,\"unlockedCharacters\":[\"noble\"],\"unlockedSkills\":[\"disguise\",\"smoke\"]}");
            var selected=JsonUtility.FromJson<LoadoutMessage>("{\"characterId\":\"noble\",\"skills\":[\"smoke\"]}");
            var panel=new ProfilePanel(profile,selected);
            Assert.AreEqual(40,profile.totalXp);
            Assert.AreEqual("noble",panel.Selection.characterId);
            CollectionAssert.AreEqual(new[]{"smoke"},panel.Selection.skills);
            Assert.IsFalse(panel.Confirmed);
        }
    }
}
