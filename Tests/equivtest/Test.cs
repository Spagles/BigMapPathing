// Equivalence test: vanilla PathFinderJob.Execute (clear whole grid every search)
// vs BigMapPathing FastSearch (lazy reset via generation stamps).
// Both are transcribed from the same decompiled 1.7 code onto plain arrays.
// Buffers are reused across searches exactly like the game reuses one calcGrid per worker.
using System;
using System.Collections.Generic;
using System.Diagnostics;

struct Node { public int g; public float h, f; public int parent; public byte status; } // 0 None,1 Open,2 Closed

class World
{
    public int W, H, N;
    public int[] grid = null!; public ushort[] provider = null!; public bool[] blocked = null!;
    public byte[] conn = null!; public bool[] buildings = null!, fences = null!;
    public bool canBashFences; public float heur; public int cardinal = 13, diagonal = 18; public float hScale = 13f;
    public int start, dest; public int rx0, rz0, rx1, rz1; public List<int> excluded = new();
    static readonly int[] DX = { 0, 1, 0, -1, 1, 1, -1, -1 }, DZ = { 1, 0, -1, 0, 1, -1, -1, 1 };
    public static bool IsDiag(int i) => i >= 4;
    public int Idx(int x, int z) => z * W + x;
    public void Gen(Random r, int w, int h)
    {
        W = w; H = h; N = w * h;
        grid = new int[N]; provider = new ushort[N]; blocked = new bool[N]; conn = new byte[N];
        buildings = new bool[N]; fences = new bool[N];
        double wall = r.NextDouble() * 0.35;
        for (int i = 0; i < N; i++)
        {
            grid[i] = r.NextDouble() < wall ? 10000 : r.Next(0, 4) * r.Next(0, 30);
            provider[i] = (ushort)(r.NextDouble() < 0.02 ? ushort.MaxValue : r.Next(0, 20));
            blocked[i] = r.NextDouble() < 0.03; buildings[i] = r.NextDouble() < 0.05; fences[i] = r.NextDouble() < 0.03;
        }
        for (int z = 0; z < H; z++) for (int x = 0; x < W; x++)
        {
            byte b = 0;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + DX[k], nz = z + DZ[k];
                if (nx >= 0 && nz >= 0 && nx < W && nz < H && r.NextDouble() > 0.03) b |= (byte)(1 << k);
            }
            conn[Idx(x, z)] = b;
        }
        canBashFences = r.Next(2) == 0; heur = new[] { 1f, 1.5f, 1.75f, 3f }[r.Next(4)];
    }
    public void NewQuery(Random r)
    {
        start = r.Next(N); dest = r.Next(N);
        int dx = dest % W, dz = dest / W;
        if (r.Next(3) == 0) { rx0 = dx; rz0 = dz; rx1 = dx; rz1 = dz; }
        else { rx0 = Math.Max(0, dx - r.Next(3)); rz0 = Math.Max(0, dz - r.Next(3)); rx1 = Math.Min(W - 1, dx + r.Next(3)); rz1 = Math.Min(H - 1, dz + r.Next(3)); }
        excluded.Clear(); if (r.Next(2) == 0) excluded.Add(dest);
    }
    int IndexCost(int i) => provider[i] == ushort.MaxValue ? 10000 : Math.Max(grid[i], provider[i]) + (blocked[i] ? 175 : 0);
    bool InRect(int x, int z) => x >= rx0 && x <= rx1 && z >= rz0 && z <= rz1;

    // One body, two modes, so both follow identical control flow except the reset.
    public (List<int> path, int cost, int expanded) Run(Node[] calc, PriorityQueue<int, float> frontier, bool fast, int[] stamps, ref int genRef)
    {
        int gen = 0;
        if (fast) { gen = ++genRef; } else { Array.Clear(calc); }
        void Touch(int i) { if (fast && stamps[i] != gen) { stamps[i] = gen; calc[i] = default; } }
        frontier.Clear(); var path = new List<int>(); int cost = 0;
        bool single = rx0 == rx1 && rz0 == rz1; int num2 = 0;
        Touch(start); calc[start].parent = start; calc[start].status = 1; frontier.Enqueue(start, 0f);
        while (frontier.TryDequeue(out int e, out float pr))
        {
            Touch(e);
            if (Math.Abs(pr - calc[e].f) > 1e-6f * Math.Max(1f, Math.Abs(pr)) || calc[e].status == 2) continue;
            int ex = e % W, ez = e / W;
            bool done = single ? e == dest : (InRect(ex, ez) && !excluded.Contains(e));
            if (done)
            {
                int n = e; while (true) { path.Add(n); Touch(n); int p = calc[n].parent; if (p == n) break; n = p; }
                cost = calc[e].g; break;
            }
            if (num2 >= N) break;
            for (int k = 0; k < 8; k++)
            {
                if ((conn[e] & (1 << k)) == 0) continue;
                int nx = ex + DX[k], nz = ez + DZ[k], n4 = Idx(nx, nz);
                Touch(n4);
                if (calc[n4].status == 2) continue;
                int c = IndexCost(n4); if (c >= 10000) continue;
                if (IsDiag(k))
                {
                    int a = Idx(nx, ez), b = Idx(ex, nz);
                    if (IndexCost(a) >= 10000 || IndexCost(b) >= 10000 || buildings[a] || (!canBashFences && fences[a]) || buildings[b] || (!canBashFences && fences[b])) continue;
                }
                c += IsDiag(k) ? diagonal : cardinal;
                int g = c + calc[e].g; byte st = calc[n4].status;
                if (st != 0) { int tol = st == 2 ? (int)Math.Ceiling(cardinal * 0.8f) : 0; if (calc[n4].g <= g + tol) continue; }
                if (st == 0)
                {
                    int ddx = Math.Abs((dest % W) - nx), ddz = Math.Abs((dest / W) - nz);
                    if (ddx != 0 || ddz != 0) calc[n4].h = (1f * (ddx + ddz) + -0.58579004f * Math.Min(ddx, ddz)) * hScale * heur;
                }
                float f = g + calc[n4].h; if (f < 0) f = 0;
                calc[n4].g = g; calc[n4].f = f; calc[n4].parent = e; calc[n4].status = 1;
                frontier.Enqueue(n4, f);
            }
            num2++; calc[e].status = 2;
        }
        return (path, cost, num2);
    }
}

static class Program
{
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0]=="heur") return Heur();
        if (args.Length > 0) return Bench();
        var r = new Random(12345);
        int mismatches = 0, searches = 0, found = 0;
        // Shared, reused buffers (largest size), like the game's per-worker calcGrid + per-thread stamps.
        int maxN = 160 * 160;
        var calcV = new Node[maxN]; var calcF = new Node[maxN];
        var pqV = new PriorityQueue<int, float>(); var pqF = new PriorityQueue<int, float>();
        var stamps = new int[maxN]; int gen = 0;
        long tV = 0, tF = 0;
        foreach (var (w, h) in new[] { (20, 20), (64, 48), (160, 160), (37, 91), (160, 160) })
        {
            for (int world = 0; world < 8; world++)
            {
                var wd = new World(); wd.Gen(r, w, h);
                // Game sizes calcGrid to the map; emulate: arrays sized N for vanilla, stamps may be larger.
                var cV = w * h == maxN ? calcV : new Node[w * h];
                var cF = w * h == maxN ? calcF : new Node[w * h];
                for (int q = 0; q < 150; q++)
                {
                    wd.NewQuery(r);
                    var sw = Stopwatch.StartNew(); var a = wd.Run(cV, pqV, false, stamps, ref gen); tV += sw.ElapsedTicks;
                    sw.Restart(); var b = wd.Run(cF, pqF, true, stamps, ref gen); tF += sw.ElapsedTicks;
                    searches++; if (a.path.Count > 0) found++;
                    bool same = a.cost == b.cost && a.expanded == b.expanded && a.path.Count == b.path.Count;
                    if (same) for (int i = 0; i < a.path.Count; i++) if (a.path[i] != b.path[i]) { same = false; break; }
                    if (!same && ++mismatches <= 5) Console.WriteLine($"MISMATCH map {w}x{h} q{q}: cost {a.cost}/{b.cost} len {a.path.Count}/{b.path.Count} exp {a.expanded}/{b.expanded}");
                }
            }
        }
        Console.WriteLine($"searches={searches} found={found} unreachable={searches - found} mismatches={mismatches}");
        Console.WriteLine($"time vanilla={tV * 1000.0 / Stopwatch.Frequency:F0}ms fast={tF * 1000.0 / Stopwatch.Frequency:F0}ms");
        return mismatches == 0 ? 0 : 1;
    }
    static int Heur()
    {
        var r = new Random(11); var wd = new World(); wd.Gen(r, 1000, 1000);
        // natural terrain: mostly open, cost 0-14, 6% walls in blobs-ish noise
        for (int i = 0; i < wd.N; i++) { wd.grid[i] = r.NextDouble() < 0.06 ? 10000 : (r.Next(4)==0 ? r.Next(0,15) : 0); wd.provider[i]=0; wd.blocked[i]=false; wd.buildings[i]=false; wd.fences[i]=false; }
        for (int i = 0; i < wd.N; i++) wd.conn[i] = 0xFF;
        for (int z=0; z<wd.H; z++) for (int x=0;x<wd.W;x++){ if(z==0) wd.conn[wd.Idx(x,z)] &= unchecked((byte)~((1<<2)|(1<<5)|(1<<6))); if(z==wd.H-1) wd.conn[wd.Idx(x,z)] &= unchecked((byte)~((1<<0)|(1<<4)|(1<<7))); if(x==0) wd.conn[wd.Idx(x,z)] &= unchecked((byte)~((1<<3)|(1<<6)|(1<<7))); if(x==wd.W-1) wd.conn[wd.Idx(x,z)] &= unchecked((byte)~((1<<1)|(1<<4)|(1<<5)));}
        var c = new Node[wd.N]; var stamps = new int[wd.N]; int gen = 0; var pq = new PriorityQueue<int, float>();
        foreach (var (card, heur) in new[]{(13,1f),(20,1f),(13,1.75f),(26,1.75f),(37,1.75f)})
        foreach (bool aware in new[]{false,true})
        {
            wd.cardinal = card; wd.diagonal = (int)Math.Round(card*1.41421); wd.heur = heur; wd.hScale = aware ? Math.Max(13, card) : 13;
            var rq = new Random(5); long t=0; long exp=0; double costRatio=0; int n=12, found=0;
            for (int q=0;q<n;q++){
                int sx=rq.Next(100,900), sz=rq.Next(100,900); int dx=rq.Next(2)==0?0:999, dz=rq.Next(0,1000);
                wd.start=wd.Idx(sx,sz); wd.grid[wd.start]=0; wd.dest=wd.Idx(dx,dz); wd.grid[wd.dest]=0; wd.rx0=wd.rx1=dx; wd.rz0=wd.rz1=dz; wd.excluded.Clear();
                var sw=Stopwatch.StartNew(); var a=wd.Run(c,pq,true,stamps,ref gen); t+=sw.ElapsedTicks; exp+=a.expanded;
                if(a.path.Count>0){found++; double opt=Math.Max(Math.Abs(dx-sx),Math.Abs(dz-sz))*card; costRatio+=a.cost/opt;}
            }
            Console.WriteLine($"ticks/cell {card,2} strength {heur,4} speedAware {aware,-5}: {t*1000.0/Stopwatch.Frequency/n,7:F1} ms/search, {exp/n,8} expanded, cost vs straight-line {costRatio/Math.Max(1,found):F3}");
        }
        return 0;
    }
    static int Bench()
    {
        var r = new Random(7); var wd = new World(); wd.Gen(r, 1000, 1000);
        for (int i = 0; i < wd.N; i++) if (wd.grid[i] >= 10000) wd.grid[i] = 5; // open terrain
        var cV = new Node[wd.N]; var cF = new Node[wd.N]; var stamps = new int[wd.N]; int gen = 0;
        var pq = new PriorityQueue<int, float>();
        foreach (int dist in new[] { 10, 40, 150 })
        {
            long tV = 0, tF = 0; int n = 300, diff = 0;
            for (int q = 0; q < n; q++)
            {
                int sx = r.Next(200, 800), sz = r.Next(200, 800);
                wd.start = wd.Idx(sx, sz); int dx = sx + r.Next(-dist, dist + 1), dz = sz + r.Next(-dist, dist + 1);
                wd.dest = wd.Idx(dx, dz); wd.rx0 = wd.rx1 = dx; wd.rz0 = wd.rz1 = dz; wd.excluded.Clear();
                var sw = Stopwatch.StartNew(); var a = wd.Run(cV, pq, false, stamps, ref gen); tV += sw.ElapsedTicks;
                sw.Restart(); var b = wd.Run(cF, pq, true, stamps, ref gen); tF += sw.ElapsedTicks;
                if (a.cost != b.cost || a.path.Count != b.path.Count) diff++;
            }
            double mv = tV * 1000.0 / Stopwatch.Frequency / n, mf = tF * 1000.0 / Stopwatch.Frequency / n;
            Console.WriteLine($"1000x1000, trips up to {dist} cells: vanilla {mv:F3} ms/search, fast {mf:F3} ms/search, speedup {mv / mf:F1}x, mismatches {diff}");
        }
        return 0;
    }
}
