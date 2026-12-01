using System; using System.Collections.Generic; using System.Diagnostics; using System.Runtime.InteropServices;
class Thing { public int id; }
static class P {
  static int LastIndexOfRef(List<Thing> list, Thing item){ var span=CollectionsMarshal.AsSpan(list); for(int i=span.Length-1;i>=0;i--) if(ReferenceEquals(span[i],item)) return i; return -1; }
  static int Main(){
    var r=new Random(1); int bad=0;
    for(int trial=0;trial<200;trial++){
      int n=r.Next(0,5000); var a=new List<Thing>(); var b=new List<Thing>(); var all=new List<Thing>();
      for(int i=0;i<n;i++){ var t=(all.Count>0&&r.Next(20)==0)?all[r.Next(all.Count)]:new Thing{id=i}; a.Add(t); b.Add(t); all.Add(t);} // includes duplicates
      for(int k=0;k<Math.Min(n,2000);k++){
        var t=r.Next(10)==0? new Thing{id=-1} : all[r.Next(all.Count)];
        int x=a.LastIndexOf(t), y=LastIndexOfRef(b,t); if(x!=y){bad++;break;}
        if(x>=0){a.RemoveAt(x); b.RemoveAt(y);}
      }
      for(int i=0;i<a.Count;i++) if(!ReferenceEquals(a[i],b[i])){bad++;break;}
    }
    var L=new List<Thing>(); for(int i=0;i<320000;i++) L.Add(new Thing{id=i});
    var picks=new List<Thing>(); for(int i=0;i<500;i++) picks.Add(L[r.Next(L.Count)]);
    var L2=new List<Thing>(L);
    var sw=Stopwatch.StartNew(); foreach(var t in picks){int i=L.LastIndexOf(t); if(i>=0) L.RemoveAt(i);} double v=sw.Elapsed.TotalMilliseconds/picks.Count;
    sw.Restart(); foreach(var t in picks){int i=LastIndexOfRef(L2,t); if(i>=0) L2.RemoveAt(i);} double f=sw.Elapsed.TotalMilliseconds/picks.Count;
    Console.WriteLine($"mismatches={bad}  320k list: vanilla {v*1000:F0} us/remove, fast {f*1000:F0} us/remove ({v/f:F1}x)");
    return bad;
  }
}
