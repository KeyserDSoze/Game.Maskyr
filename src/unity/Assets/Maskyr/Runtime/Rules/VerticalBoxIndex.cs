#nullable enable
using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    // Finds the collision boxes around a place without scanning the whole district. It only
    // narrows the candidates: every test on them is the same as on the full list.
    internal sealed class BoxIndex
    {
        private const float Span=4;
        private readonly SpatialBox[] boxes;
        private readonly int[][] cells;
        private readonly float originX,originZ;
        private readonly int columns,rows;

        public BoxIndex(IReadOnlyList<SpatialBox> source)
        {
            boxes=new SpatialBox[source.Count];
            float minX=0,maxX=1,minZ=0,maxZ=1;
            for(int i=0;i<boxes.Length;i++)
            {
                var b=boxes[i]=source[i];
                minX=Math.Min(minX,b.Center.X-b.Size.X/2);maxX=Math.Max(maxX,b.Center.X+b.Size.X/2);
                minZ=Math.Min(minZ,b.Center.Z-b.Size.Z/2);maxZ=Math.Max(maxZ,b.Center.Z+b.Size.Z/2);
            }
            originX=minX;originZ=minZ;
            columns=(int)((maxX-minX)/Span)+1;rows=(int)((maxZ-minZ)/Span)+1;
            var filling=new List<int>[columns*rows];
            for(int i=0;i<boxes.Length;i++)
            {
                var b=boxes[i];
                int c0=Column(b.Center.X-b.Size.X/2),c1=Column(b.Center.X+b.Size.X/2);
                int r0=Row(b.Center.Z-b.Size.Z/2),r1=Row(b.Center.Z+b.Size.Z/2);
                for(int r=r0;r<=r1;r++)for(int c=c0;c<=c1;c++)(filling[r*columns+c]??=new List<int>()).Add(i);
            }
            cells=new int[columns*rows][];
            for(int i=0;i<cells.Length;i++)cells[i]=filling[i]?.ToArray()??Array.Empty<int>();
        }
        private int Column(float x)=>Math.Max(0,Math.Min(columns-1,(int)((x-originX)/Span)));
        private int Row(float z)=>Math.Max(0,Math.Min(rows-1,(int)((z-originZ)/Span)));

        // Boxes whose footprint reaches the rectangle, each once.
        public Query Around(float minX,float maxX,float minZ,float maxZ)=>new Query(this,minX,maxX,minZ,maxZ);
        public Query Along(SpatialPoint a,SpatialPoint b,float margin)=>
            Around(Math.Min(a.X,b.X)-margin,Math.Max(a.X,b.X)+margin,Math.Min(a.Z,b.Z)-margin,Math.Max(a.Z,b.Z)+margin);

        public readonly struct Query
        {
            private readonly BoxIndex index;
            private readonly float minX,maxX,minZ,maxZ;
            public Query(BoxIndex index,float minX,float maxX,float minZ,float maxZ)
            {this.index=index;this.minX=minX;this.maxX=maxX;this.minZ=minZ;this.maxZ=maxZ;}
            public Enumerator GetEnumerator()=>new Enumerator(index,minX,maxX,minZ,maxZ);
        }
        public struct Enumerator
        {
            private readonly BoxIndex index;
            private readonly float minX,maxX,minZ,maxZ;
            private readonly int c0,c1,r1;
            private readonly int firstRow;
            private int column,row,next;
            public Enumerator(BoxIndex index,float minX,float maxX,float minZ,float maxZ)
            {
                this.index=index;this.minX=minX;this.maxX=maxX;this.minZ=minZ;this.maxZ=maxZ;
                c0=index.Column(minX);c1=index.Column(maxX);firstRow=index.Row(minZ);r1=index.Row(maxZ);
                column=c0;row=firstRow;next=0;Current=default;
            }
            public SpatialBox Current {get;private set;}
            public bool MoveNext()
            {
                while(row<=r1)
                {
                    var cell=index.cells[row*index.columns+column];
                    while(next<cell.Length)
                    {
                        var box=index.boxes[cell[next++]];
                        float left=box.Center.X-box.Size.X/2,front=box.Center.Z-box.Size.Z/2;
                        if(left>maxX||left+box.Size.X<minX||front>maxZ||front+box.Size.Z<minZ)continue;
                        // Reported only from the first queried cell it occupies.
                        if(column!=Math.Max(c0,index.Column(left))||row!=Math.Max(firstRow,index.Row(front)))continue;
                        Current=box;return true;
                    }
                    next=0;
                    if(++column>c1){column=c0;row++;}
                }
                return false;
            }
        }
    }
}
