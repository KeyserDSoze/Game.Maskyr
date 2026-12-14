using System;

namespace Maskyr.Networking
{
    // JsonUtility-compatible public fields match the harness camelCase wire.
    [Serializable] public sealed class RankedRatingMessage
    {
        public string policyVersion,tier;
        public int rating;
        public long played;
    }
    [Serializable] public sealed class RankedRatingStandingMessage
    {
        public string policyVersion,tier;
        public int rating,peakRating;
        public long played,position,participants;
        public bool hasPosition;
    }
    [Serializable] public sealed class RankedRatingHistoryItemMessage
    {
        public string matchId,policyVersion,closedAt;
        public int before,after,delta;
        public long playedAfter;
    }
    [Serializable] public sealed class RankedRatingHistoryMessage
    {
        public RankedRatingHistoryItemMessage[] items;
        public bool hasMore;
        public long nextBeforePlayed;
    }
    [Serializable] public sealed class RankedRatingChangeMessage
    {
        public string matchId,policyVersion;
        public int before,after,delta;
        public long playedAfter;
    }
    [Serializable] public sealed class RankedSeasonMessage
    {
        public string state,seasonKey,startsAt,endsAt;
        public long played,victories,defeats,draws,points,position,participants;
        public bool hasPosition;
    }
    [Serializable] public sealed class RankedSeasonHistoryMessage
    {
        public RankedSeasonMessage[] items;
    }
    [Serializable] public sealed class PlayerProfileMessage { public string id; }
    [Serializable] public sealed class RankedQueueMessage { public string state,expiresAt; }
    [Serializable] public sealed class RankedInvitationRequest { public string matchId,ticket; }
    [Serializable] public sealed class ProgressionMessage
    {
        public string policyVersion;
        public long totalXp;
        public int level;
        public string[] unlockedCharacters,unlockedSkills;
    }
    [Serializable] public sealed class LoadoutMessage
    {
        public string characterId;
        public string[] skills;
    }
    [Serializable] public sealed class PlayerStatisticsMessage
    {
        public ModeStatisticsMessage[] modes;
    }
    [Serializable] public sealed class ModeStatisticsMessage
    {
        public string mode,kind;
        public long completed,aborted,scored,victories,defeats,draws,totalScore,awardedXp;
        public int bestScore;
        public bool hasBestScore;
    }
    [Serializable] public sealed class MatchHistoryMessage
    {
        public MatchHistoryItem[] items;
    }
    [Serializable] public sealed class MatchHistoryItem
    {
        public string matchId,mode,kind,state,closedAt,outcome;
        public bool hasScore,hasTotalXpAfter;
        public int score,awardedXp;
        public long totalXpAfter;
    }
    [Serializable] public sealed class LobbyMessage
    {
        public string lobbyId,mode,expiresAt;
        public int memberCount;
        public bool isOwner;
    }
    [Serializable] public sealed class LobbyStatusMessage
    {
        public string state;
        public LobbyMessage lobby;
    }
    [Serializable] public sealed class CreatedLobbyMessage
    {
        public LobbyMessage lobby;
        public string inviteCode;
    }
    [Serializable] public sealed class CreateLobbyRequest { public string mode; }
    [Serializable] public sealed class JoinLobbyRequest { public string inviteCode; }
    [Serializable] public sealed class QueueMessage
    {
        public string state,matchId,mode,expiresAt;
        public bool admitted;
    }
    [Serializable] public sealed class ResumeRequest { public string matchId; }
    [Serializable] public sealed class TicketMessage
    {
        public string matchId,token,expiresAt;
    }
    [Serializable] public sealed class HelloMessage
    {
        public int version=1;
        public string ticket;
    }
    [Serializable] public sealed class InputMessage
    {
        public int version=1,sequence,ability;
        public float x,z;
        public bool strike;
    }
    [Serializable] public sealed class EntityMessage
    {
        public int entityId,appearance;
        public float x,z,facingX,facingZ,speed;
        public bool visible;
    }
    [Serializable] public sealed class PrivateMessage
    {
        public int entityId,targetAppearance,score,acknowledgedSequence;
        public float x,z;
        public bool alive;
        public long disguiseCooldownMs,smokeCooldownMs,contractRemainingMs;
        public int team,round,teamScore,equippedMask;
        public bool hunter;
        public long roundRemainingMs;
        public SkillMessage skills;
    }
    [Serializable] public sealed class SkillMessage
    {
        public long decoyCooldownMs,morphCooldownMs,revealCooldownMs,poisonCooldownMs,silenceCooldownMs,blinkCooldownMs;
        public int revealedEntityId;
        public bool silenced,poisoned;
    }
    [Serializable] public sealed class SmokeMessage
    {
        public int effectId;
        public float x,z,radius;
        public long endsAtMs;
    }
    [Serializable] public sealed class SnapshotMessage
    {
        public int version,tick;
        public long remainingMs;
        public string state,outcome,map,mode;
        public EntityMessage[] entities;
        public PrivateMessage self;
        public SmokeMessage[] smoke;
    }
}
