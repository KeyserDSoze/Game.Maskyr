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
