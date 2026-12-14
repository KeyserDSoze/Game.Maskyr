using System;
using System.Collections.Generic;
using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Networking
{
    // All methods must run on the Unity main thread; no visual hierarchy on the server.
    public sealed class UnityArenaWorld:IArenaWorld,IDisposable
    {
        private readonly GameObject root;
        private readonly Dictionary<int,CharacterController> actors=new();
        public UnityArenaWorld(Transform parent)
        {root=CourtyardBlockout.Build(parent,false);}
        private static Vector3 Position(ArenaPoint p)=>new Vector3(p.X,1,p.Z);
        public void Register(int id,ArenaPoint point)
        {
            var actor=new GameObject("Simulation entity");
            actor.transform.SetParent(root.transform,false);
            actor.transform.position=Position(point);
            var controller=actor.AddComponent<CharacterController>();
            controller.height=2;controller.radius=.4f;controller.skinWidth=.04f;
            controller.minMoveDistance=0;controller.stepOffset=0;
            actors.Add(id,controller);
            Physics.SyncTransforms();
        }
        public ArenaPoint Move(int id,ArenaPoint from,ArenaPoint desired)
        {
            var actor=actors[id];
            if(!actor.enabled)return from;
            var target=Position(desired);
            var delta=target-actor.transform.position;delta.y=0;
            actor.Move(delta);
            var pos=actor.transform.position;
            return new ArenaPoint(pos.x,pos.z);
        }
        public bool TryPlace(int id,ArenaPoint point)
        {
            var actor=actors[id];
            bool enabled=actor.enabled;
            actor.enabled=false;
            Physics.SyncTransforms();
            var center=Position(point);
            bool occupied=Physics.CheckCapsule(center+Vector3.down*.6f,center+Vector3.up*.6f,
                .38f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(!occupied)actor.transform.position=center;
            actor.enabled=enabled;
            Physics.SyncTransforms();
            return !occupied;
        }
        public void SetVisible(int id,bool visible)
        {actors[id].enabled=visible;Physics.SyncTransforms();}
        public bool ClearLine(int actor,int victim,ArenaPoint from,ArenaPoint to)
        {
            Physics.SyncTransforms();
            Vector3 a=Position(from),delta=Position(to)-a;
            if(delta.sqrMagnitude<.000001f)return false;
            foreach(var hit in Physics.RaycastAll(a,delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(hit.collider!=actors[actor]&&hit.collider!=actors[victim])return false;
            return true;
        }
        public void Dispose()
        {
            if(root) {root.SetActive(false);UnityEngine.Object.Destroy(root);}
            actors.Clear();
        }
    }
}
