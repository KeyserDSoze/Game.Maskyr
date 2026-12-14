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
        private readonly RaycastHit[] lineHits=new RaycastHit[32];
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
        private static bool ValidLinePoint(ArenaPoint p)=>p.X>=-12.01f&&p.X<=12.01f&&p.Z>=-10.01f&&p.Z<=10.01f;

        public bool ClearLine(int actor,int victim,ArenaPoint from,ArenaPoint to)
        {
            if(!ValidLinePoint(from)||!ValidLinePoint(to)||
                !actors.TryGetValue(actor,out var source)||!source||!source.enabled||
                !actors.TryGetValue(victim,out var target)||!target||!target.enabled)return false;
            Vector3 a=Position(from),delta=Position(to)-a;
            if(delta.sqrMagnitude<.000001f)return false;
            Physics.SyncTransforms();
            float distance=delta.magnitude;
            int count=Physics.RaycastNonAlloc(a,delta/distance,lineHits,distance,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            // NonAlloc does not guarantee which hits are returned on overflow.
            // Never approve a partial result when the buffer is saturated.
            if(count>=lineHits.Length)return false;
            for(int i=0;i<count;i++)
            {
                var collider=lineHits[i].collider;
                if(!collider||(collider!=source&&collider!=target))return false;
            }
            return true;
        }
        public void Dispose()
        {
            if(root) {root.SetActive(false);UnityEngine.Object.Destroy(root);}
            actors.Clear();
        }
    }
}
