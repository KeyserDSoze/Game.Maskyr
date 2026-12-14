using System.Collections;
using Maskyr.Networking;
using Maskyr.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Maskyr.Tests
{
    public sealed class UnityArenaWorldTests
    {
        [UnityTest] public IEnumerator CollisionAndRaycastUseTheSameAuthoredWorld()
        {
            var root=new GameObject("World test");
            using(var world=new UnityArenaWorld(root.transform))
            {
                world.Register(1,new ArenaPoint(0,-2.5f));
                world.Register(2,new ArenaPoint(0,2.5f));
                Assert.IsFalse(world.ClearLine(1,2,new ArenaPoint(0,-2.5f),new ArenaPoint(0,2.5f)));
                var position=new ArenaPoint(0,-2.5f);
                for(int i=0;i<30;i++)position=world.Move(1,position,new ArenaPoint(0,position.Z+.1f));
                Assert.Less(position.Z,-1.4f);
                Assert.IsFalse(world.TryPlace(1,new ArenaPoint(0,0)));
                world.SetVisible(1,false);
                Assert.IsTrue(world.TryPlace(1,new ArenaPoint(5,0)));
                world.SetVisible(1,true);
                yield return null;
            }
            Object.Destroy(root);
        }

        [UnityTest] public IEnumerator BoundedOcclusionHandlesEndpointsTriggersAndDenseObstacles()
        {
            var root=new GameObject("Bounded world test");
            try
            {
                using(var world=new UnityArenaWorld(root.transform))
                {
                    var from=new ArenaPoint(-5,-3);var to=new ArenaPoint(-5,3);
                    world.Register(1,from);world.Register(2,to);
                    Assert.IsTrue(world.ClearLine(1,2,from,to));
                    Assert.IsTrue(world.ClearLine(1,1,from,new ArenaPoint(-5,-2)));
                    Assert.IsFalse(world.ClearLine(1,99,from,to));
                    Assert.IsFalse(world.ClearLine(1,2,from,from));
                    Assert.IsFalse(world.ClearLine(1,2,new ArenaPoint(float.NaN,0),to));
                    world.SetVisible(2,false);
                    Assert.IsFalse(world.ClearLine(1,2,from,to));
                    world.SetVisible(2,true);

                    var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blocker.transform.SetParent(root.transform,false);
                    blocker.transform.position=new Vector3(-5,1,0);
                    blocker.transform.localScale=new Vector3(.3f,.6f,.2f);
                    var collider=blocker.GetComponent<Collider>();
                    collider.isTrigger=true;
                    Assert.IsTrue(world.ClearLine(1,2,from,to));
                    collider.isTrigger=false;
                    Assert.IsFalse(world.ClearLine(1,2,from,to));
                    blocker.SetActive(false);
                    Assert.IsTrue(world.ClearLine(1,2,from,to));

                    var dense=new GameObject("Dense blockers");
                    dense.transform.SetParent(root.transform,false);
                    for(int j=0;j<40;j++)
                    {
                        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
                        cube.transform.SetParent(dense.transform,false);
                        cube.transform.position=new Vector3(-5,1,-2.5f+j*.125f);
                        cube.transform.localScale=new Vector3(.3f,.6f,.05f);
                    }
                    Assert.IsFalse(world.ClearLine(1,2,from,to));
                    dense.SetActive(false);
                    Assert.IsTrue(world.ClearLine(1,2,from,to));
                    yield return null;
                }
            }
            finally{Object.Destroy(root);}
        }

    }
}
