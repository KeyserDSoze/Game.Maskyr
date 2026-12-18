using UnityEngine;
namespace Maskyr.Gameplay
{
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset = new Vector3(0, 3.5f, -6);
        [SerializeField] private bool collision;
        [SerializeField] private LayerMask obstacleMask=Physics.DefaultRaycastLayers;
        [SerializeField,Min(.05f)] private float radius=.24f;
        private bool snap;
        public void SetTarget(Transform actor)
        {
            if(target==actor)return;
            target=actor;snap=true;
        }
        public void EnableCollision(bool value)=>collision=value;
        private void LateUpdate()
        {
            if (!target) return;
            Vector3 focus=target.position+Vector3.up*.85f;
            Vector3 desired=target.position+offset;
            if(collision)
            {
                desired=Constrain(focus,desired);
                Vector3 smooth=snap?desired:Vector3.Lerp(transform.position,desired,1-Mathf.Exp(-8*Time.deltaTime));
                transform.position=Constrain(focus,smooth);
            }
            else transform.position=Vector3.Lerp(transform.position,desired,1-Mathf.Exp(-8*Time.deltaTime));
            snap=false;
            if((focus-transform.position).sqrMagnitude>.0001f)transform.LookAt(focus);
        }
        private Vector3 Constrain(Vector3 focus,Vector3 desired)
        {
            Vector3 delta=desired-focus;
            float distance=delta.magnitude;
            if(distance<.001f)return desired;
            Vector3 direction=delta/distance;
            float limit=distance;
            // Only the authored environment has colliders in network mode; never use actor role.
            foreach(var hit in Physics.SphereCastAll(focus,radius,direction,distance,obstacleMask,QueryTriggerInteraction.Ignore))
            {
                if(!hit.collider||hit.collider.transform.IsChildOf(target)||hit.collider.transform.IsChildOf(transform))continue;
                limit=Mathf.Min(limit,Mathf.Max(.08f,hit.distance-.06f));
            }
            return focus+direction*limit;
        }
    }
}
