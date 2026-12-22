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
        // Preserve the balanced pool while allowing both shared and mixed appearances.
        public static void ArrangeFormations(int[] values,int[][] groups,int seed=0)
        {
            if(values==null||groups==null||groups.Any(g=>g==null||g.Length<2||g.Length>5)||
               groups.SelectMany(g=>g).Any(i=>i<0||i>=values.Length)||
               groups.SelectMany(g=>g).Distinct().Count()!=groups.Sum(g=>g.Length))
                throw new ArgumentException("Invalid formation indices.");
            if(groups.Length<2)return;
            var random=new Random(seed);
            var order=Enumerable.Range(0,groups.Length).ToArray();Shuffle(order,random);
            // Select a whole group that the balanced pool can dress alike.
            int firstIndex=Array.FindIndex(order,g=>values.GroupBy(x=>x).Any(p=>p.Count()>=groups[g].Length));
            if(firstIndex<0)return;
            int firstGroup=order[firstIndex];
            var first=groups[firstGroup];
            var repeated=values.GroupBy(x=>x).Where(g=>g.Count()>=first.Length).Select(g=>g.Key).OrderBy(x=>x).ToArray();
            int look=repeated[random.Next(repeated.Length)];
            foreach(int seat in first)
            {
                if(values[seat]==look)continue;
                int other=Array.FindIndex(values,x=>x==look);
                for(int i=0;i<values.Length;i++)
                    if(values[i]==look&&!first.Contains(i)){other=i;break;}
                if(other<0||first.Contains(other))break;
                (values[seat],values[other])=(values[other],values[seat]);
            }
            int mixedGroup=order.First(g=>g!=firstGroup);
            var mixed=groups[mixedGroup];
            if(mixed.All(i=>values[i]==values[mixed[0]]))
                for(int i=0;i<values.Length;i++)
                    if(!first.Contains(i)&&!mixed.Contains(i)&&values[i]!=values[mixed[0]])
                    {int seat=mixed[0];(values[seat],values[i])=(values[i],values[seat]);break;}
        }
        private static void Shuffle(int[] values,Random random)
        {
            for(int i=values.Length-1;i>0;i--)
            {int j=random.Next(i+1);int v=values[i];values[i]=values[j];values[j]=v;}
        }
    }
}
