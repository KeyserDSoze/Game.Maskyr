using System;
using UnityEngine;

namespace Maskyr.Crowd
{
    public sealed class CrowdRoute
    {
        private readonly Vector3[] points;
        private readonly float[] distances;
        public float Length { get; }
        public int Count => points.Length;

        public CrowdRoute(Vector3[] vertices)
        {
            if (vertices == null || vertices.Length < 2)
                throw new ArgumentException("A route needs at least two points.", nameof(vertices));
            points = (Vector3[])vertices.Clone();
            distances = new float[points.Length];
            float length = 0;
            for (int i = 0; i < points.Length; i++)
            {
                var point = points[i];
                if (!Finite(point.x) || !Finite(point.y) || !Finite(point.z))
                    throw new ArgumentException("Route points must be finite.", nameof(vertices));
                var segment = Vector3.Distance(point, points[(i + 1) % points.Length]);
                if (!Finite(segment) || segment < 0.01f)
                    throw new ArgumentException("Route segments must be nondegenerate.", nameof(vertices));
                length += segment;
                if (!Finite(length)) throw new ArgumentException("Route length must be finite.", nameof(vertices));
                distances[i] = length;
            }
            Length = length;
        }

        public Vector3 Point(int index) => points[index];
        public (Vector3 Position, int NextPoint) Sample(float distance)
        {
            if (!Finite(distance)) throw new ArgumentOutOfRangeException(nameof(distance));
            distance %= Length;
            if (distance < 0) distance += Length;
            for (int i = 0; i < points.Length; i++)
            {
                if (distance >= distances[i]) continue;
                float start = i == 0 ? 0 : distances[i - 1];
                int next = (i + 1) % points.Length;
                return (Vector3.Lerp(points[i], points[next], (distance - start) / (distances[i] - start)), next);
            }
            return (points[0], 1);
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
