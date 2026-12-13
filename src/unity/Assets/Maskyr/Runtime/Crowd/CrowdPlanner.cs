using System;
using UnityEngine;

namespace Maskyr.Crowd
{
    public readonly struct CrowdSpawn
    {
        public readonly Vector3 Position;
        public readonly int RouteIndex, NextPoint, Seed;
        public readonly float Pace;

        public CrowdSpawn(Vector3 position, int routeIndex, int nextPoint, int seed, float pace)
        {
            Position = position;
            RouteIndex = routeIndex;
            NextPoint = nextPoint;
            Seed = seed;
            Pace = pace;
        }
    }

    public static class CrowdPlanner
    {
        public static CrowdSpawn[] Plan(CrowdRoute[] routes, int count, int seed)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (routes == null || routes.Length == 0 || Array.Exists(routes, r => r == null))
                throw new ArgumentException("At least one valid route is required.", nameof(routes));
            var random = new System.Random(seed);
            var plans = new CrowdSpawn[count];
            int cursor = 0;
            for (int routeIndex = 0; routeIndex < routes.Length; routeIndex++)
            {
                var route = routes[routeIndex];
                int population = count / routes.Length + (routeIndex < count % routes.Length ? 1 : 0);
                if (population == 0) continue;
                float spacing = route.Length / population;
                float offset = (float)random.NextDouble() * spacing;
                for (int i = 0; i < population; i++)
                {
                    var sample = route.Sample(offset + i * spacing);
                    plans[cursor++] = new CrowdSpawn(sample.Position, routeIndex, sample.NextPoint,
                        random.Next(), 0.42f + 0.16f * (float)random.NextDouble());
                }
            }
            return plans;
        }
    }
}
