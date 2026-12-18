using Maskyr.Gameplay;
using UnityEngine;

namespace Maskyr.Crowd
{
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class PlayerBlend : MonoBehaviour
    {
        [SerializeField] private CrowdDirector crowd;
        [SerializeField, Min(0)] private float radius = 2.8f;
        [SerializeField, Min(1)] private int minimumPeople = 2;
        [SerializeField, Min(0)] private float maximumSpeed = 2f;
        public bool IsBlended { get; private set; }
        public int NearbyPeople { get; private set; }
        public void SetCrowd(CrowdDirector director) => crowd = director;

        private void LateUpdate()
        {
            NearbyPeople = crowd ? crowd.CountNearby(transform.position, radius, 1) : 0;
            IsBlended = BlendRules.IsBlended(NearbyPeople, GetComponent<PlayerMotor>().PlanarSpeed,
                minimumPeople, maximumSpeed);
        }
    }
}
