using System.Collections;
using Maskyr.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Maskyr.Tests
{
    public sealed class FollowCameraTests
    {
        [UnityTest] public IEnumerator CameraCannotCrossAnObstacleBetweenActorAndDesiredView()
        {
            var root=new GameObject("Camera test");
            var actor=new GameObject("Actor");actor.transform.SetParent(root.transform);
            actor.transform.position=new Vector3(0,1,0);
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(root.transform);wall.transform.position=new Vector3(0,2,-2);
            wall.transform.localScale=new Vector3(5,5,.3f);
            var camera=new GameObject("Camera");camera.transform.SetParent(root.transform);
            var follow=camera.AddComponent<FollowCamera>();follow.SetTarget(actor.transform);
            follow.EnableCollision(true);
            Physics.SyncTransforms();
            yield return null;
            Assert.Greater(camera.transform.position.z,-1.85f);
            Object.Destroy(root);yield return null;
        }
    }
}
