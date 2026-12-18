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
            var pool=chosen.ToArray();
            Shuffle(pool,random); // remainder assignment must not reveal which appearances were selected
            var result=new int[count];
            for(int i=0;i<count;i++)result[i]=pool[i%pool.Length];
            Shuffle(result,random);
            return result;
        }
        // Rearrange only civilians, preserving the balanced palette and its counts.
        internal static void ArrangeFormations(int[] values,int[][] groups)
        {
            if(groups.Length<2)return;
            // At eight looks and 24 civilians, a balanced quartet is impossible; use a homogeneous pair instead.
            var first=groups.FirstOrDefault(g=>values.GroupBy(x=>x).Any(v=>v.Count()>=g.Length))??groups[0];
            var reserved=new HashSet<int>(first);
            var same=values.GroupBy(x=>x).Where(g=>g.Count()>=first.Length).OrderBy(g=>Array.IndexOf(values,g.Key)).FirstOrDefault();
            if(same!=null)
                foreach(int seat in first)
                {
                    if(values[seat]==same.Key)continue;
                    int other=Array.FindIndex(values,x=>x==same.Key); // locate an unreserved copy below
                    for(int i=0;i<values.Length;i++)if(!reserved.Contains(i)&&values[i]==same.Key){other=i;break;}
                    if(reserved.Contains(other))throw new InvalidOperationException("Palette arrangement failed.");
                    int swap=values[seat];values[seat]=values[other];values[other]=swap;
                }
            var second=groups.First(g=>!ReferenceEquals(g,first));
            if(second.All(i=>values[i]==values[second[0]]))
                for(int i=0;i<values.Length;i++)if(!reserved.Contains(i)&&!second.Contains(i)&&values[i]!=values[second[0]])
                {int seat=second[1],swap=values[seat];values[seat]=values[i];values[i]=swap;break;}
        }
        private static void Shuffle(int[] values,Random random)
        {
            for(int i=values.Length-1;i>0;i--)
            {int j=random.Next(i+1);int v=values[i];values[i]=values[j];values[j]=v;}
        }
    }
}
