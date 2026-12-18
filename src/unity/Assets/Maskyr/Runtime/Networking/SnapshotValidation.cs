using System.Collections.Generic;
using System.IO;
using Maskyr.Rules;

namespace Maskyr.Networking
{
    // Reject malformed or unknown map snapshots before allocating presentation objects.
    public static class SnapshotValidation
    {
        public static string Map(string map)
        {
            if(string.IsNullOrEmpty(map)||map==ArenaLayout.Flat)return ArenaLayout.Flat;
            if(map==ArenaLayout.Courtyard)return ArenaLayout.Courtyard;
            throw new InvalidDataException("Unknown map version.");
        }
        public static string Mode(string mode)
        {
            if(string.IsNullOrEmpty(mode))return PracticeModeCatalog.Deathmatch;
            if(PracticeModeCatalog.Supports(mode))return mode;
            throw new InvalidDataException("Unknown practice mode.");
        }
        public static void ValidateMode(SnapshotMessage frame,string expected)
        {
            if(Mode(frame.mode)!=expected)throw new InvalidDataException("Mode differs from admission.");
            if(frame.self==null)return;
            int appearance=frame.self.targetAppearance;
            long time=frame.self.contractRemainingMs;
            if((expected==PracticeModeCatalog.Assassinate||expected==PracticeModeCatalog.Manhunt)?appearance!=-1:appearance<0||appearance>=AvatarCatalog.Count)
                throw new InvalidDataException("Invalid contract hint.");
            if(time<0||time>30000||(expected!=PracticeModeCatalog.Wanted&&time!=0))
                throw new InvalidDataException("Invalid contract timer.");
            var self=frame.self;
            if(expected==PracticeModeCatalog.Manhunt)
            {
                if(self.team<1||self.team>2||self.round<1||self.round>2||self.hunter!=(self.team==self.round)||
                    self.roundRemainingMs<0||self.roundRemainingMs>240000)
                    throw new InvalidDataException("Invalid team round.");
            }
            else if(self.team!=0||self.round!=0||self.hunter||self.roundRemainingMs!=0||self.teamScore!=0)
                throw new InvalidDataException("Unexpected team state.");
        }
        private static bool RatingValue(int value)=>value>=100&&value<=3000;
        public static void ValidateRating(RankedRatingMessage rating)
        {
            if(rating==null||rating.policyVersion!="elo-v1"||!RatingValue(rating.rating)||rating.played<0||
                (rating.played==0&&rating.rating!=1000))
                throw new InvalidDataException("Invalid competitive rating.");
            string tier=rating.played<10?"provisional":rating.rating<800?"bronze":rating.rating<1200?"silver":
                rating.rating<1600?"gold":rating.rating<2000?"platinum":"diamond";
            if(rating.tier!=tier)throw new InvalidDataException("Invalid competitive tier.");
        }

        public static void ValidateRatingStanding(RankedRatingStandingMessage standing)
        {
            if(standing==null)throw new InvalidDataException("Missing rating standing.");
            ValidateRating(new RankedRatingMessage{policyVersion=standing.policyVersion,rating=standing.rating,
                played=standing.played,tier=standing.tier});
            if(!RatingValue(standing.peakRating)||standing.peakRating<1000||standing.peakRating<standing.rating||
                (standing.played==0&&standing.peakRating!=1000)||standing.participants<0||
                standing.hasPosition!=(standing.played>=10)||
                (standing.hasPosition?(standing.position<1||standing.position>standing.participants):standing.position!=0))
                throw new InvalidDataException("Invalid private rating standing.");
        }

        public static void ValidateRatingHistory(RankedRatingHistoryMessage page,int limit,long? beforePlayed=null)
        {
            if(page==null||page.items==null||limit<1||limit>50||page.items.Length>limit||
                (beforePlayed.HasValue&&beforePlayed.Value<1)||
                (page.hasMore?(page.items.Length!=limit||page.nextBeforePlayed<=1):page.nextBeforePlayed!=0))
                throw new InvalidDataException("Invalid rating history page.");
            var matches=new HashSet<System.Guid>();
            long? previous=beforePlayed;
            foreach(var item in page.items)
            {
                if(item==null||!System.Guid.TryParse(item.matchId,out var match)||!matches.Add(match)||
                    (previous.HasValue&&item.playedAfter>=previous.Value)||
                    !System.DateTimeOffset.TryParse(item.closedAt,System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.RoundtripKind,out _))
                    throw new InvalidDataException("Invalid rating history entry.");
                ValidateRatingChange(new RankedRatingChangeMessage{matchId=item.matchId,policyVersion=item.policyVersion,
                    before=item.before,after=item.after,playedAfter=item.playedAfter,delta=item.delta},match);
                previous=item.playedAfter;
            }
            if(page.hasMore&&page.nextBeforePlayed!=previous)
                throw new InvalidDataException("Invalid rating history cursor.");
        }

        public static void ValidateRatingChange(RankedRatingChangeMessage change,System.Guid match)
        {
            if(change==null||match==System.Guid.Empty||!System.Guid.TryParse(change.matchId,out var id)||id!=match||
                change.policyVersion!="elo-v1"||!RatingValue(change.before)||!RatingValue(change.after)||
                change.playedAfter<1||(change.playedAfter==1&&change.before!=1000)||
                change.delta!=change.after-change.before||System.Math.Abs(change.delta)>32)
                throw new InvalidDataException("Invalid private rating receipt.");
        }

        public static void ValidateSeason(RankedSeasonMessage season)
        {
            if(season==null||!RankedStandingRules.ValidTotals(season.played,season.victories,season.defeats,
                season.draws,season.points,season.hasPosition,season.position,season.participants))
                throw new InvalidDataException("Invalid competitive totals.");
            if(season.state=="inactive")
            {
                if(!string.IsNullOrEmpty(season.seasonKey)||!string.IsNullOrEmpty(season.startsAt)||
                    !string.IsNullOrEmpty(season.endsAt)||season.played!=0||season.participants!=0)
                    throw new InvalidDataException("Unexpected inactive season data.");
                return;
            }
            if((season.state!="active"&&season.state!="upcoming"&&season.state!="closed")||
                !RankedStandingRules.ValidKey(season.seasonKey)||
                !System.DateTimeOffset.TryParse(season.startsAt,System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind,out var start)||
                !System.DateTimeOffset.TryParse(season.endsAt,System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind,out var end)||
                end<=start||end-start>System.TimeSpan.FromDays(180)||
                (season.state=="upcoming"&&(season.played!=0||season.participants!=0)))
                throw new InvalidDataException("Invalid competitive season.");
        }

        public static void ValidateSeasonHistory(RankedSeasonHistoryMessage history)
        {
            if(history==null||history.items==null||history.items.Length>12)
                throw new InvalidDataException("Invalid season history size.");
            var keys=new HashSet<string>();
            System.DateTimeOffset? previousStart=null;
            foreach(var season in history.items)
            {
                ValidateSeason(season);
                if(season.state!="closed"||season.played<1||!keys.Add(season.seasonKey))
                    throw new InvalidDataException("Unexpected season history entry.");
                var start=System.DateTimeOffset.Parse(season.startsAt,System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind);
                var end=System.DateTimeOffset.Parse(season.endsAt,System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind);
                if(previousStart.HasValue&&end>previousStart.Value)
                    throw new InvalidDataException("Unsorted or overlapping season history.");
                previousStart=start;
            }
        }

        public static void ValidateRankedResumeTicket(TicketMessage ticket,System.Guid match,System.DateTimeOffset now)
        {
            ValidateRankedTicket(ticket,now);
            if(match==System.Guid.Empty||!System.Guid.TryParse(ticket.matchId,out var id)||id!=match||
                !System.DateTimeOffset.TryParse(ticket.expiresAt,System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind,out var expires)||expires>now.AddSeconds(15))
                throw new InvalidDataException("Invalid ranked resume ticket.");
        }

        public static void ValidateRankedTicket(TicketMessage ticket,System.DateTimeOffset now)
        {
            if(ticket==null||!ValidRankedInvitation(ticket.matchId,ticket.token)||
                !System.DateTimeOffset.TryParse(ticket.expiresAt,System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind,out var expires)||
                expires<=now||expires>now.AddSeconds(50))
                throw new InvalidDataException("Invalid ranked admission ticket.");
        }

        public static void ValidateRankedQueue(RankedQueueMessage queue)
        {
            if(queue==null)throw new InvalidDataException("Missing ranked queue state.");
            if(queue.state=="queued")
            {
                if(!System.DateTimeOffset.TryParse(queue.expiresAt,System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind,out _))
                    throw new InvalidDataException("Invalid ranked queue lease.");
            }
            else if((queue.state!="idle"&&queue.state!="busy"&&queue.state!="reserved"&&queue.state!="limited"&&queue.state!="full")||
                !string.IsNullOrEmpty(queue.expiresAt))
                throw new InvalidDataException("Invalid ranked queue state.");
        }

        public static bool ValidRankedInvitation(string matchId,string ticket)
        {
            if(!System.Guid.TryParseExact(matchId,"D",out var id)||id==System.Guid.Empty||ticket==null||ticket.Length!=64)return false;
            foreach(char c in ticket)if(!System.Uri.IsHexDigit(c))return false;
            return true;
        }

        public static void ValidateMatchState(SnapshotMessage frame,bool ranked)
        {
            if(frame==null||frame.tick<0||frame.remainingMs<0)
                throw new InvalidDataException("Invalid match state.");
            if(frame.state!="waiting"&&frame.state!="running"&&frame.state!="finished"&&frame.state!="aborted"&&
                !(ranked&&(frame.state=="settling"||frame.state=="unconfirmed")))
                throw new InvalidDataException("Unexpected match state.");
            if(!ranked)return;
            bool terminal=frame.state=="settling"||frame.state=="finished"||frame.state=="unconfirmed";
            if(frame.tick>14400||frame.remainingMs>480000||
                (terminal&&(frame.tick!=14400||frame.remainingMs!=0))||
                (frame.state=="running"&&(frame.tick>=14400||frame.remainingMs!=480000-(long)frame.tick*1000/AuthoritativeArena.TickRate))||
                (frame.state=="waiting"&&(frame.tick!=0||frame.remainingMs!=480000))||
                ((terminal||frame.state=="running")&&(frame.self==null||frame.self.equippedMask==255||
                    !ArenaLoadout.ValidPrivateMask(frame.self.equippedMask)))||
                (frame.state=="finished"?frame.outcome!="win"&&frame.outcome!="loss"&&frame.outcome!="draw":
                    !string.IsNullOrEmpty(frame.outcome)))
                throw new InvalidDataException("Invalid ranked match state.");
        }

        // Validate the complete observation before creating actors or advancing the local input watermark.
        public static HashSet<int> ValidateObservation(SnapshotMessage previous,SnapshotMessage frame,bool ranked,
            int highestSent,bool allowInitialAcknowledgement)
        {
            ValidateMatchState(frame,ranked);
            if(frame.version!=1||frame.tick>14400||frame.remainingMs!=480000-(long)frame.tick*1000/AuthoritativeArena.TickRate||
                (frame.state=="running"&&frame.tick>=14400)||
                (frame.state=="finished"&&frame.tick!=14400)||
                (frame.state=="finished"?frame.outcome!="win"&&frame.outcome!="loss"&&frame.outcome!="draw":
                    !string.IsNullOrEmpty(frame.outcome)))
                throw new InvalidDataException("Invalid observation clock or outcome.");
            string map=Map(frame.map);
            var seen=new HashSet<int>();
            bool empty=frame.entities==null||frame.entities.Length==0;
            if(frame.state=="waiting"||frame.state=="aborted"&&empty)
            {
                if(!empty||frame.self!=null||frame.tick!=0||
                    (frame.smoke!=null&&frame.smoke.Length!=0)||(frame.state=="waiting"&&previous!=null))
                    throw new InvalidDataException("Invalid empty observation.");
                return seen;
            }
            if(empty||frame.entities.Length>SceneBridgeCodec.MaxCrowd+8||frame.self==null||
                (ranked&&frame.state=="aborted"))
                throw new InvalidDataException("Missing private observation.");
            var self=frame.self;
            if(self.entityId<=0||self.acknowledgedSequence<0||
                (!ranked&&self.equippedMask!=255)||
                (ranked&&!ArenaLoadout.ValidPrivateMask(self.equippedMask))||
                (self.acknowledgedSequence>highestSent&&!(previous==null&&allowInitialAcknowledgement)))
                throw new InvalidDataException("Invalid own acknowledgement or mask.");
            EntityMessage own=null;
            foreach(var e in frame.entities)
            {
                if(e==null||e.entityId<=0||!seen.Add(e.entityId)||e.appearance<0||e.appearance>=AvatarCatalog.Count||
                    !(e.x>=-12.01f&&e.x<=12.01f)||!(e.z>=-10.01f&&e.z<=10.01f)||
                    !Finite(e.facingX)||!Finite(e.facingZ)||!(e.speed>=0&&e.speed<=10))
                    throw new InvalidDataException("Invalid public entity.");
                if(e.entityId==self.entityId)own=e;
            }
            if(own==null||self.x!=own.x||self.z!=own.z||self.alive!=own.visible)
                throw new InvalidDataException("Inconsistent own public/private observation.");
            if(previous!=null&&(previous.self==null||frame.tick<previous.tick||
                self.entityId!=previous.self.entityId||self.equippedMask!=previous.self.equippedMask||
                self.acknowledgedSequence<previous.self.acknowledgedSequence||map!=Map(previous.map)))
                throw new InvalidDataException("Inconsistent retained observation.");
            if(ranked)ValidateRankedTransition(previous,frame);
            return seen;
        }

        // Use the server's acknowledgement, never a locally estimated one.
        // At saturation only a neutral duplicate/recovery command is eligible.
        public static InputMessage NextInput(int highestSent,int acknowledged,float x,float z,bool strike,int ability)
        {
            long gap=(long)highestSent-acknowledged;
            if(acknowledged<0||gap<0||gap>1024)return null;
            if(gap==1024)return new InputMessage{sequence=highestSent};
            if(highestSent==int.MaxValue)return null;
            return new InputMessage{sequence=highestSent+1,x=x,z=z,strike=strike,ability=ability};
        }

        private static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);

        public static void ValidateRankedTransition(SnapshotMessage previous,SnapshotMessage next)
        {
            if(next==null)throw new InvalidDataException("Missing ranked snapshot.");
            // A pre-terminal abort intentionally carries no private frame.
            if(previous==null||next.state=="aborted")return;
            if(previous.self==null||next.self==null||next.state=="waiting"||
                previous.self.entityId!=next.self.entityId||previous.self.equippedMask!=next.self.equippedMask||
                next.tick<previous.tick||next.remainingMs>previous.remainingMs||
                (previous.state=="settling"&&(next.state=="running"||next.self.score!=previous.self.score)))
                throw new InvalidDataException("Inconsistent ranked snapshot transition.");
        }

        public static void ValidateRankedReceipt(MatchHistoryItem receipt,System.Guid match)
        {
            if(receipt==null||match==System.Guid.Empty||!System.Guid.TryParse(receipt.matchId,out var id)||id!=match||
                receipt.kind!="ranked"||receipt.mode!=PracticeModeCatalog.Deathmatch||
                !System.DateTimeOffset.TryParse(receipt.closedAt,System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind,out _))
                throw new InvalidDataException("Invalid ranked receipt identity.");
            if(receipt.state=="aborted")
            {
                if(receipt.hasScore||!string.IsNullOrEmpty(receipt.outcome)||receipt.awardedXp!=0||
                    receipt.hasTotalXpAfter||receipt.totalXpAfter!=0)
                    throw new InvalidDataException("Aborted match cannot award XP.");
                return;
            }
            if(receipt.state!="completed"||!receipt.hasScore||receipt.score< -48000||receipt.score>72000)
                throw new InvalidDataException("Invalid ranked receipt score.");
            if(receipt.outcome=="Draw")
            {
                if(receipt.awardedXp!=0||receipt.hasTotalXpAfter||receipt.totalXpAfter!=0)
                    throw new InvalidDataException("Draw receipt cannot award XP.");
            }
            else if((receipt.outcome!="Victory"&&receipt.outcome!="Defeat")||receipt.awardedXp<=0||
                !receipt.hasTotalXpAfter||receipt.totalXpAfter<receipt.awardedXp)
                throw new InvalidDataException("Invalid ranked XP receipt.");
        }

        public static void ValidateLobby(LobbyMessage lobby)
        {
            if(lobby==null||!System.Guid.TryParse(lobby.lobbyId,out var id)||id==System.Guid.Empty||
                !PracticeModeCatalog.Supports(lobby.mode)||lobby.memberCount<1||lobby.memberCount>4||
                !System.DateTimeOffset.TryParse(lobby.expiresAt,System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind,out _))
                throw new InvalidDataException("Invalid lobby response.");
        }
        public static void ValidateEffects(SnapshotMessage frame)
        {
            Map(frame.map);
            if(frame.entities!=null&&frame.entities.Length>SceneBridgeCodec.MaxCrowd+8)
                throw new InvalidDataException("Entity population exceeds protocol limit.");
            if(frame.smoke==null)return;
            if(frame.smoke.Length>4)throw new InvalidDataException("Too many smoke effects.");
            var ids=new HashSet<int>();
            foreach(var smoke in frame.smoke)
                if(smoke==null||smoke.effectId<=0||!ids.Add(smoke.effectId)||
                    !(smoke.x>=-12.01f&&smoke.x<=12.01f)||!(smoke.z>=-10.01f&&smoke.z<=10.01f)||
                    smoke.radius!=3||smoke.endsAtMs<0)
                    throw new InvalidDataException("Invalid smoke effect.");
        }
    }
}
