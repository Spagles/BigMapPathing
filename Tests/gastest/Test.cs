using System; using System.Collections.Generic; using BigMapPathing;
class Sim {
  public int W,H,A; public uint[] d; public bool[] wall; public float[] roofF; public int[] order; public Random rng; public int cDis, cDif; public GasScan? scan;
  public List<(int x,int z)> dirs = new(){(0,1),(1,0),(0,-1),(-1,0)};
  public Sim(int w,int h,int seed){W=w;H=h;A=w*h;d=new uint[A];wall=new bool[A];roofF=new float[A];var r=new Random(seed);for(int i=0;i<A;i++){wall[i]=r.NextDouble()<0.15;roofF[i]=r.Next(2)==0?0.5f:1f;}
    var o=new List<int>();for(int i=0;i<A;i++)o.Add(i);for(int i=A-1;i>0;i--){int j=r.Next(i+1);(o[i],o[j])=(o[j],o[i]);}order=o.ToArray();rng=new Random(seed+1);cDif=r.Next(0,A/2);}
  byte D(int i,int t)=>(byte)((d[i]>>t)&0xFF);
  void Set(int i,int s,int tx,int rs,int dl){d[i]=(uint)((rs<<16)|(tx<<8)|s|(dl<<24)); if(scan!=null && d[i]!=0) scan.Mark(i);}
  bool Can(int x,int z)=>x>=0&&z>=0&&x<W&&z<H&&!wall[z*W+x];
  public void Add(int i,int type,int amt){ if(wall[i])return; int[] g={D(i,0),D(i,8),D(i,16),D(i,24)}; g[type]=Math.Min(255,g[type]+amt); Set(i,g[0],g[1],g[2],g[3]); }
  void Dissipate(int i){ if(d[i]==0)return; float f=roofF[i]; int[] g={D(i,0),D(i,8),D(i,16),D(i,24)}; int[] a={4,3,4,3}; for(int k=0;k<4;k++) if(g[k]>0) g[k]=Math.Max(g[k]-(int)Math.Round(a[k]*f),0); Set(i,g[0],g[1],g[2],g[3]); }
  bool Ind(ref int a,ref int b){ if(a<17)return false; int n=Math.Abs(a-b)/2; if(a>b&&n>=17){a-=n;b+=n;return true;} return false; }
  void Diffuse(int i){ int x=i%W,z=i/W; int a1=D(i,8),a2=D(i,16),a3=D(i,24); if(a1+a2+a3<17)return; bool fl=false;
    for(int k=dirs.Count-1;k>0;k--){int j=rng.Next(k+1);(dirs[k],dirs[j])=(dirs[j],dirs[k]);}
    foreach(var dd in dirs){int nx=x+dd.x,nz=z+dd.z; if(!Can(nx,nz))continue; int n=nz*W+nx; int b1=D(n,8),b2=D(n,16),b3=D(n,24);
      if(Ind(ref a1,ref b1)|Ind(ref a2,ref b2)|Ind(ref a3,ref b3)){Set(n,D(n,0),b1,b2,b3);fl=true;if(a1+a2<17)break;}}
    if(fl)Set(i,D(i,0),a1,a2,a3);}
  public void TickVanilla(){ int num=(int)Math.Ceiling(A/64.0); for(int i=0;i<num;i++){if(cDis>=A)cDis=0;Dissipate(order[cDis]);cDis++;} num=(int)Math.Ceiling(A/32.0); for(int i=0;i<num;i++){if(cDif>=A)cDif=0;Diffuse(order[cDif]);cDif++;} }
  public void TickFast(){ int num=(int)Math.Ceiling(A/64.0); scan!.Sweep(ref cDis,num,r=>{int i=order[r];Dissipate(i);if(d[i]==0)scan.ClearRank(r);}); num=(int)Math.Ceiling(A/32.0); scan.Sweep(ref cDif,num,r=>{int i=order[r];Diffuse(i);if(d[i]==0)scan.ClearRank(r);}); }
}
static class P{ static int Main(){ int bad=0; long tv=0,tf=0;
 foreach(var (w,h) in new[]{(37,53),(64,64),(10,7),(250,250),(1000,1000)}) for(int s=0;s<(w*h>100000?1:6);s++){
  var a=new Sim(w,h,s*7+w); var b=new Sim(w,h,s*7+w); b.scan=new GasScan(b.A,r=>b.order[r]); b.scan.Rebuild(b.d);
  var ev=new Random(s+99); int ticks= w*h>100000?600:3000;
  for(int t=0;t<ticks;t++){
    if(ev.Next(5)==0){int n=ev.Next(1+ (w*h>100000?20:3)); for(int q=0;q<n;q++){int i=ev.Next(a.A),ty=ev.Next(4),am=ev.Next(1,255); a.Add(i,ty,am); b.Add(i,ty,am);}}
    var sw=System.Diagnostics.Stopwatch.StartNew(); a.TickVanilla(); tv+=sw.ElapsedTicks; sw.Restart(); b.TickFast(); tf+=sw.ElapsedTicks;
    if(t%300==0 && ev.Next(3)==0) b.scan.Rebuild(b.d);
  }
  bool same=a.cDis==b.cDis&&a.cDif==b.cDif&&a.rng.Next()==b.rng.Next(); for(int i=0;i<a.A;i++) if(a.d[i]!=b.d[i]){same=false;break;}
  int gas=0; foreach(var v in a.d) if(v!=0) gas++;
  Console.WriteLine($"{w}x{h} seed {s}: {(same?"identical":"MISMATCH")}, cells with gas at end {gas}"); if(!same)bad++; }
 Console.WriteLine($"vanilla {tv*1000.0/System.Diagnostics.Stopwatch.Frequency:F0} ms, fast {tf*1000.0/System.Diagnostics.Stopwatch.Frequency:F0} ms, mismatches {bad}"); return bad; } }
