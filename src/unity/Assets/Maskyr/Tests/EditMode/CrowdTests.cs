using System.Linq;
using Maskyr.Crowd;
using NUnit.Framework;
using UnityEngine;

namespace Maskyr.Tests
{
    public sealed class CrowdTests
    {
        private static CrowdRoute Square() => new CrowdRoute(new[]
        {
            new Vector3(-5, 1, -5), new Vector3(-5, 1, 5),
            new Vector3(5, 1, 5), new Vector3(5, 1, -5)
        });

        [Test] public void RouteCopiesInputAndRejectsDegenerateSegments()
        {
            var points = new[] { Vector3.zero, Vector3.right, Vector3.forward };
            var route = new CrowdRoute(points);
            points[0] = Vector3.one * 99;
            Assert.AreEqual(Vector3.zero, route.Point(0));
            Assert.Throws<System.ArgumentException>(() => new CrowdRoute(new[] { Vector3.zero, Vector3.zero }));
        }

        [Test] public void RouteSamplesByDistanceAndWraps()
        {
            var route = Square();
            Assert.That(route.Length, Is.EqualTo(40).Within(0.001));
            var sample = route.Sample(5);
            Assert.AreEqual(new Vector3(-5, 1, 0), sample.Position);
            Assert.AreEqual(1, sample.NextPoint);
            Assert.AreEqual(route.Sample(0).Position, route.Sample(40).Position);
            Assert.AreEqual(route.Sample(35).Position, route.Sample(-5).Position);
        }

        [Test] public void SeededPopulationIsReproducibleAndConfigurable()
        {
            var routes = new[] { Square() };
            var first = CrowdPlanner.Plan(routes, 24, 19);
            var repeat = CrowdPlanner.Plan(routes, 24, 19);
            Assert.AreEqual(24, first.Length);
            for (var i = 0; i < first.Length; i++)
            {
                Assert.AreEqual(first[i].Position, repeat[i].Position);
                Assert.AreEqual(first[i].Pace, repeat[i].Pace);
                Assert.AreEqual(first[i].Seed, repeat[i].Seed);
            }
            Assert.That(first.Select(p => p.Position).Distinct().Count(), Is.EqualTo(24));
            Assert.AreNotEqual(first[0].Position, CrowdPlanner.Plan(routes, 24, 20)[0].Position);
            Assert.IsEmpty(CrowdPlanner.Plan(routes, 0, 19));
        }

        [Test] public void PopulationDistributesAcrossRoutes()
        {
            var plans = CrowdPlanner.Plan(new[] { Square(), Square(), Square() }, 10, 4);
            Assert.AreEqual(4, plans.Count(p => p.RouteIndex == 0));
            Assert.AreEqual(3, plans.Count(p => p.RouteIndex == 1));
            Assert.AreEqual(3, plans.Count(p => p.RouteIndex == 2));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => CrowdPlanner.Plan(new[] { Square() }, -1, 1));
        }

        [TestCase(0, 0.5f, false)]
        [TestCase(1, 0.5f, false)]
        [TestCase(2, 0.5f, true)]
        [TestCase(3, 2.0f, true)]
        [TestCase(3, 2.1f, false)]
        public void BlendRequiresNearbyPeopleAndPlausiblePace(int nearby, float speed, bool expected)
        {
            Assert.AreEqual(expected, BlendRules.IsBlended(nearby, speed, 2, 2f));
        }

        [Test] public void NearbyUsesHorizontalRadiusAndVerticalTolerance()
        {
            Assert.IsTrue(BlendRules.IsNearby(Vector3.zero, new Vector3(2, 0.5f, 0), 2, 1));
            Assert.IsFalse(BlendRules.IsNearby(Vector3.zero, new Vector3(2.1f, 0, 0), 2, 1));
            Assert.IsFalse(BlendRules.IsNearby(Vector3.zero, new Vector3(0, 1.1f, 0), 2, 1));
        }

        [Test] public void BlendRejectsInvalidMeasurement()
        {
            Assert.IsFalse(BlendRules.IsBlended(3, float.NaN, 2, 2));
            Assert.IsFalse(BlendRules.IsBlended(3, -1, 2, 2));
        }
    }
}
