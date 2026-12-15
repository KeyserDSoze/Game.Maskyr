using System;
using System.Collections.Generic;
using System.Linq;
namespace Maskyr.Rules
{
    // Match-local palette. Chosen appearances are trusted server selections.
    public static class CrowdPalette
    {
        public static int[] Create(int[] selected,int catalogSize,int limit,int count,int seed)
        {
            if(selected==null||selected.Length<1||selected.Length>8||catalogSize<1||catalogSize>4096||
               (limit!=4&&limit!=6&&limit!=8)||selected.Any(id=>id<0||id>=catalogSize)||
               selected.Distinct().Count()>limit||count<0||count>300)throw new ArgumentException("Invalid crowd palette.");
            if(count==0)return Array.Empty<int>();
            var random=new Random(seed);
            var chosen=selected.Distinct().OrderBy(id=>id).ToList();
            int capacity=Math.Min(limit,catalogSize);
            if(count<chosen.Count)throw new ArgumentException("Insufficient civilian doubles.");
            var extra=Enumerable.Range(0,catalogSize).Where(id=>!chosen.Contains(id)).ToArray();
            Shuffle(extra,random);
            chosen.AddRange(extra.Take(Math.Min(capacity,count)-chosen.Count));
            // Balanced pool, so a chosen appearance cannot be uniquely human.
            var result=new int[count];
            for(int i=0;i<count;i++)result[i]=chosen[i%chosen.Count];
            Shuffle(result,random);
            return result;
        }
        private static void Shuffle(int[] values,Random random)
        {
            for(int i=values.Length-1;i>0;i--)
            {int j=random.Next(i+1);int v=values[i];values[i]=values[j];values[j]=v;}
        }
    }
}
