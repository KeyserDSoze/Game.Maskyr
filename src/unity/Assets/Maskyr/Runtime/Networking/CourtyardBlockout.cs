using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Networking
{
    public static class CourtyardBlockout
    {
        public static GameObject Build(Transform parent,bool rendered)
        {
            var root=new GameObject("Hollow City collision study");
            root.transform.SetParent(parent,false);
            if(!rendered)Create(root.transform,new Vector3(0,-.25f,0),new Vector3(24,.5f,20),false); // rendered client already has a floor
            foreach(var o in ArenaLayout.Obstacles)
                Create(root.transform,new Vector3(o.X,o.Height/2,o.Z),new Vector3(o.Width,o.Height,o.Depth),rendered);
            return root;
        }
        private static void Create(Transform root,Vector3 position,Vector3 size,bool rendered)
        {
            GameObject item;
            if(rendered)item=GameObject.CreatePrimitive(PrimitiveType.Cube);
            else {item=new GameObject("World collider");item.AddComponent<BoxCollider>();}
            item.transform.SetParent(root,false);
            item.transform.localPosition=position;item.transform.localScale=size;
        }
    }
}
