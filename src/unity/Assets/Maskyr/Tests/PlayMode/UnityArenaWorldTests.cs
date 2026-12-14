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
    }
}
