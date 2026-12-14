using Maskyr.Art;
using NUnit.Framework;
using UnityEngine;

namespace Maskyr.Tests
{
    public sealed class ArtAssetTests
    {
        [Test] public void ArchMeshHasClosedSurfacesAndValidIndices()
        {
            var mesh = ArchMesh.Create(1.5f,0.3f,0.4f,12);
            try
            {
                Assert.Greater(mesh.vertexCount, 50);
                Assert.AreEqual((12*4+2)*6, mesh.triangles.Length);
                foreach(var index in mesh.triangles) Assert.That(index,Is.InRange(0,mesh.vertexCount-1));
                Assert.That(mesh.bounds.size.x,Is.EqualTo(3.6f).Within(0.001f));
                Assert.That(mesh.bounds.size.y,Is.EqualTo(1.8f).Within(0.001f));
                Assert.That(mesh.bounds.size.z,Is.EqualTo(0.4f).Within(0.001f));
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test] public void MaterialTextureIsRepeatableAndHasVariation()
        {
            var a=SurfaceTexture.Create(64,7,true);
            var b=SurfaceTexture.Create(64,7,true);
            try
            {
                CollectionAssert.AreEqual(a.GetPixels32(),b.GetPixels32());
                Assert.AreNotEqual(a.GetPixel(0,0),a.GetPixel(16,16));
                Assert.AreEqual(TextureWrapMode.Repeat,a.wrapMode);
            }
            finally { Object.DestroyImmediate(a); Object.DestroyImmediate(b); }
        }
    }
}
