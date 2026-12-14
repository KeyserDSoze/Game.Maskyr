using System;
using System.Collections.Generic;
using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Art
{
    public static class ArchMesh
    {
        public static Mesh Create(float radius,float thickness,float depth,int segments)
        {
            if (!(depth>0) || float.IsInfinity(depth)) throw new ArgumentOutOfRangeException(nameof(depth));
            var profile=ArchProfile.Build(radius,thickness,segments);
            var vertices=new List<Vector3>();
            var triangles=new List<int>();
            var uv=new List<Vector2>();
            Vector3 At(int index,float z)=>new Vector3(profile[index].X,profile[index].Y,z);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int n=vertices.Count;
                vertices.AddRange(new[]{a,b,c,d});
                uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
                triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            float front=-depth/2,back=depth/2;
            for(int i=0;i<segments;i++)
            {
                int a=2*i,b=a+1,c=a+2,d=a+3;
                Quad(At(a,front),At(c,front),At(d,front),At(b,front));
                Quad(At(a,back),At(b,back),At(d,back),At(c,back));
                Quad(At(a,front),At(a,back),At(c,back),At(c,front));
                Quad(At(b,front),At(d,front),At(d,back),At(b,back));
            }
            Quad(At(0,front),At(1,front),At(1,back),At(0,back));
            int last=segments*2;
            Quad(At(last,front),At(last,back),At(last+1,back),At(last+1,front));
            var mesh=new Mesh {name="Maskyr semicircular stone arch"};
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0); mesh.SetUVs(0,uv);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}
