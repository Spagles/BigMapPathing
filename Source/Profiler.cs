using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;
using Verse;

namespace BigMapPathing;

/// <summary>
/// Reusable scoped profiler. A scope (e.g. "plants", "pawns") has root methods
/// (e.g. Plant.TickLong, Pawn.Tick). While a root runs on a thread, every inner
/// method registered for that scope is timed (inclusive). Roots can split their
/// totals by a category (e.g. wild animal / colonist). Each scope writes its own CSV.
/// </summary>
public static class Profiler
{
    public sealed class Slot
    {
        public string Name = "";
        public long Calls, Ticks;
    }

    public sealed class Scope
    {
        public int Id;
        public string Name = "";
        public string FileName = "";
        public Func<bool> Enabled = () => true;
        public readonly List<Slot> Slots = new();
        public string Status = "not applied";
        internal int lastGameTick = -1;
        internal bool headerWritten;
        internal readonly List<string> missing = new();
        internal int ok;
        public string FilePath => Path.Combine(Path.GetDirectoryName(Stats.FilePath)!, FileName);
    }

    private sealed class RootInfo
    {
        public Scope Scope = null!;
        public string Label = "";
        public Func<object?, string>? Category;
        public Func<object?, bool>? InnerFilter; // inner timers only run for roots this accepts
        public readonly Dictionary<string, Slot> ByCategory = new();
        public Slot Get(string cat)
        {
            lock (ByCategory)
            {
                if (!ByCategory.TryGetValue(cat, out var s))
                {
                    s = new Slot { Name = Label + (cat.Length > 0 ? " [" + cat + "]" : "") };
                    ByCategory[cat] = s;
                    lock (Scope.Slots) Scope.Slots.Insert(0, s);
                }
                return s;
            }
        }
    }

    private static readonly List<Scope> scopes = new();
    private static readonly Dictionary<MethodBase, RootInfo> roots = new();
    private static readonly Dictionary<(MethodBase, int), Slot> inner = new();
    private static readonly HashSet<MethodBase> innerPatched = new();

    [ThreadStatic] private static int activeScope;
    [ThreadStatic] private static int rootDepth;
    [ThreadStatic] private static string? activeCategory;

    public static int ActiveScope => activeScope;
    [ThreadStatic] private static bool innerSuppressed;

    public static Scope NewScope(string name, string fileName, Func<bool> enabled)
    {
        var s = new Scope { Id = scopes.Count + 1, Name = name, FileName = fileName, Enabled = enabled };
        scopes.Add(s);
        return s;
    }

    // ---------- registration ----------

    public static void AddRoot(Harmony h, Scope scope, string label, MethodBase? m, Func<object?, string>? category = null, Func<object?, bool>? innerFilter = null)
    {
        if (m == null) { scope.missing.Add(label); return; }
        try
        {
            roots[m] = new RootInfo { Scope = scope, Label = label, Category = category, InnerFilter = innerFilter };
            h.Patch(m,
                prefix: new HarmonyMethod(typeof(Profiler), nameof(Root_Prefix)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(Profiler), nameof(Root_Finalizer)) { priority = Priority.Last });
            scope.ok++;
        }
        catch (Exception e)
        {
            roots.Remove(m);
            scope.missing.Add(label);
            Log.Warning($"[BigMapPathing] Profiler '{scope.Name}': could not patch root {label}: {e.Message}");
        }
    }

    public static void Add(Harmony h, Scope scope, int depth, string label, MethodBase? m)
    {
        if (m == null) { scope.missing.Add(label.Trim()); return; }
        try
        {
            var slot = new Slot { Name = new string(' ', 2 * (depth - 1)) + label };
            inner[(m, scope.Id)] = slot;
            scope.Slots.Add(slot);
            if (innerPatched.Add(m))
            {
                h.Patch(m,
                    prefix: new HarmonyMethod(typeof(Profiler), nameof(Inner_Prefix)) { priority = Priority.First + 1 },
                    finalizer: new HarmonyMethod(typeof(Profiler), nameof(Inner_Finalizer)) { priority = Priority.Last });
            }
            scope.ok++;
        }
        catch (Exception e)
        {
            scope.missing.Add(label.Trim());
            Log.Warning($"[BigMapPathing] Profiler '{scope.Name}': could not patch {label.Trim()}: {e.Message}");
        }
    }

    /// <summary>Every overload of a method declared on the type (found by type name, any namespace).</summary>
    public static void AddAll(Harmony h, Scope scope, int depth, string typeName, string method, string? label = null)
    {
        Type? type = AccessTools.TypeByName(typeName);
        if (type == null) { scope.missing.Add(typeName + "." + method); return; }
        AddAll(h, scope, depth, type, method, label);
    }

    public static void AddAll(Harmony h, Scope scope, int depth, Type type, string method, string? label = null)
    {
        List<MethodInfo> found;
        try
        {
            found = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(x => x.Name == method && !x.IsAbstract && !x.IsGenericMethodDefinition).ToList();
        }
        catch { found = new List<MethodInfo>(); }
        if (found.Count == 0) { scope.missing.Add(type.Name + "." + method); return; }
        foreach (var m in found)
        {
            string sig = found.Count > 1 ? "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")" : "";
            Add(h, scope, depth, (label ?? (type.Name + "." + method)) + sig, m);
        }
    }

    public static Slot Manual(Scope scope, int depth, string label)
    {
        var slot = new Slot { Name = new string(' ', 2 * (depth - 1)) + label };
        scope.Slots.Add(slot);
        return slot;
    }

    public static void Record(Slot s, long ticks)
    {
        Interlocked.Add(ref s.Ticks, ticks);
        Interlocked.Increment(ref s.Calls);
    }

    public static void Finish(Scope scope)
    {
        scope.Status = scope.missing.Count == 0 ? $"{scope.ok} timers OK" : $"{scope.ok} timers OK, not found: {string.Join(", ", scope.missing)}";
        Log.Message($"[BigMapPathing] Profiler '{scope.Name}': {scope.Status}. Output: {scope.FilePath}");
    }

    // ---------- Harmony handlers ----------

    public static void Root_Prefix(MethodBase __originalMethod, object? __instance, bool __runOriginal, out long __state)
    {
        __state = 0;
        if (!__runOriginal) return; // skipped by an earlier prefix (e.g. wildlife LOD): not a real tick
        if (!roots.TryGetValue(__originalMethod, out var r)) return;
        if (activeScope == 0)
        {
            if (!r.Scope.Enabled()) return;
            activeScope = r.Scope.Id;
            rootDepth = 0;
            string cat = "";
            if (r.Category != null) { try { cat = r.Category(__instance); } catch { cat = "?"; } }
            activeCategory = cat;
            innerSuppressed = false;
            if (r.InnerFilter != null) { try { innerSuppressed = !r.InnerFilter(__instance); } catch { innerSuppressed = true; } }
        }
        else if (activeScope != r.Scope.Id)
        {
            return; // a root of another scope running inside this one: not ours
        }
        rootDepth++;
        __state = Stopwatch.GetTimestamp();
    }

    public static Exception? Root_Finalizer(MethodBase __originalMethod, long __state, Exception? __exception)
    {
        if (__state != 0 && roots.TryGetValue(__originalMethod, out var r))
        {
            Record(r.Get(activeCategory ?? ""), Stopwatch.GetTimestamp() - __state);
            if (--rootDepth <= 0)
            {
                rootDepth = 0;
                activeScope = 0;
                activeCategory = null;
            }
        }
        return __exception;
    }

    public static void Inner_Prefix(out long __state)
    {
        __state = activeScope != 0 && !innerSuppressed ? Stopwatch.GetTimestamp() : 0;
    }

    public static Exception? Inner_Finalizer(MethodBase __originalMethod, long __state, Exception? __exception)
    {
        if (__state != 0 && activeScope != 0 && inner.TryGetValue((__originalMethod, activeScope), out var slot))
        {
            Record(slot, Stopwatch.GetTimestamp() - __state);
        }
        return __exception;
    }

    // ---------- output ----------

    public static void FlushAll(int gameTick)
    {
        foreach (var s in scopes) Flush(s, gameTick);
    }

    private static void Flush(Scope scope, int gameTick)
    {
        if (scope.lastGameTick < 0 || gameTick <= scope.lastGameTick)
        {
            scope.lastGameTick = gameTick;
            Reset(scope);
            return;
        }
        int ticks = gameTick - scope.lastGameTick;
        scope.lastGameTick = gameTick;
        if (!scope.Enabled()) { Reset(scope); return; }

        var inv = CultureInfo.InvariantCulture;
        string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", inv);
        var sb = new StringBuilder();
        List<Slot> snapshot;
        lock (scope.Slots) snapshot = scope.Slots.ToList();
        foreach (var s in snapshot)
        {
            long calls = Interlocked.Exchange(ref s.Calls, 0);
            long t = Interlocked.Exchange(ref s.Ticks, 0);
            if (calls == 0) continue;
            double ms = t * 1000.0 / Stopwatch.Frequency;
            sb.Append(string.Format(inv, "{0},{1},\"{2}\",{3:F2},{4:F2},{5:F4}\n",
                now, ticks, s.Name.Replace("\"", "'"), calls / (double)ticks, ms * 1000.0 / calls, ms / ticks));
        }
        try
        {
            if (!scope.headerWritten)
            {
                scope.headerWritten = true;
                if (!File.Exists(scope.FilePath))
                    File.AppendAllText(scope.FilePath, "time,gameTicks,step,callsPerTick,avgUs,msPerTick\n");
                File.AppendAllText(scope.FilePath, $"# session start {now}\n");
            }
            File.AppendAllText(scope.FilePath, sb.ToString());
        }
        catch (Exception e)
        {
            Log.ErrorOnce($"[BigMapPathing] Could not write {scope.FileName}: {e.Message}", scope.FileName.GetHashCode());
        }
    }

    private static void Reset(Scope scope)
    {
        lock (scope.Slots)
        {
            foreach (var s in scope.Slots) { Interlocked.Exchange(ref s.Calls, 0); Interlocked.Exchange(ref s.Ticks, 0); }
        }
    }
}
