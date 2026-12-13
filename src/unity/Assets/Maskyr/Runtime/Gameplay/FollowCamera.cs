using UnityEngine;
namespace Maskyr.Gameplay
{
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset = new Vector3(0, 3.5f, -6);
        public void SetTarget(Transform actor) => target = actor;
        private void LateUpdate()
        {
            if (!target) return;
            transform.position = Vector3.Lerp(transform.position, target.position + offset,
                1 - Mathf.Exp(-8 * Time.deltaTime));
            transform.LookAt(target.position + Vector3.up);
        }
    }
}
