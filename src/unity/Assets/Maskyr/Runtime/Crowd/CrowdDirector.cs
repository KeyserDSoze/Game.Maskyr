using System;
using System.Collections.Generic;
using UnityEngine;
using Maskyr.Gameplay;
using Maskyr.Rules;

namespace Maskyr.Crowd
{
    // Offline prototype only. The dedicated server will own crowd state online.
    public sealed class CrowdDirector : MonoBehaviour
    {
        [SerializeField, Min(0)] private int population = 24;
        [SerializeField] private int seed = 193;
        private readonly List<CrowdAgent> agents = new();
        public int Count => agents.Count;
        public CrowdAgent AgentAt(int index) => agents[index];

        public void Configure(int count, int spawnSeed)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            population = count;
            seed = spawnSeed;
        }

        private void Start() => Build();
        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < agents.Count; i++)
                if (agents[i]) agents[i].Tick(dt);
        }

        public void Build()
        {
            Clear();
            // The authored lanes avoid the central fountain and the two facade rows.
            var routes = new[]
            {
                Rectangle(-8, -3, -9, 9),
                Rectangle(3, 8, -9, 9)
            };
            foreach (var spawn in CrowdPlanner.Plan(routes, population, seed))
            {
                var actor = new GameObject("Pedestrian");
                actor.transform.SetParent(transform, true);
                actor.transform.position = spawn.Position;
                var controller = actor.AddComponent<CharacterController>();
                controller.height = 2;
                controller.radius = 0.4f;
                actor.AddComponent<PlayerMotor>();
                PlaceholderAvatar.AddTo(actor);
                PlaceholderAvatar.SetAppearance(actor, AvatarCatalog.CrowdIndex(agents.Count));
                var agent = actor.AddComponent<CrowdAgent>();
                agent.Initialize(routes[spawn.RouteIndex], spawn);
                agents.Add(agent);
            }
        }

        public int CountNearby(Vector3 position, float radius, float heightTolerance)
        {
            int count = 0;
            foreach (var agent in agents)
                if (agent && BlendRules.IsNearby(position, agent.transform.position, radius, heightTolerance)) count++;
            return count;
        }

        public void Clear()
        {
            foreach (var agent in agents)
            {
                if (!agent) continue;
                agent.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(agent.gameObject);
                else DestroyImmediate(agent.gameObject);
            }
            agents.Clear();
        }

        private static CrowdRoute Rectangle(float left, float right, float bottom, float top) =>
            new CrowdRoute(new[]
            {
                new Vector3(left, 1, bottom), new Vector3(left, 1, top),
                new Vector3(right, 1, top), new Vector3(right, 1, bottom)
            });
    }
}
