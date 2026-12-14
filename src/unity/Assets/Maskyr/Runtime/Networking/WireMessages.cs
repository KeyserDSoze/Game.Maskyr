using System;

namespace Maskyr.Networking
{
    // JsonUtility-compatible public fields match the harness camelCase wire.
    [Serializable] public sealed class QueueMessage
    {
        public string state,matchId,mode,expiresAt;
        public int slot;
    }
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
        public int version=1,sequence;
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
    }
    [Serializable] public sealed class SnapshotMessage
    {
        public int version,tick;
        public long remainingMs;
        public string state,outcome;
        public EntityMessage[] entities;
        public PrivateMessage self;
    }
}
