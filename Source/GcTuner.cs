using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using Verse;

namespace BigMapPathing;

/// <summary>
/// v0.30 garbage-collector tuning, applied from a settings button (never automatically).
///
/// Measured (glacier, 2026-12-02): ~130 MB/s of short-lived allocations, ~16 small (gen0) and ~4.6 medium (gen1)
/// collections per second, ~6% of the time paused. The runtime's workstation background GC caps the gen0 budget at
/// about 6-8 MB, so it collects constantly. The budget can only be set before the runtime starts, through
/// RimWorld.runtimeconfig.json in the game folder; a running mod can't change it.
///
/// Apply: backs the file up (RimWorld.runtimeconfig.json.bmp-backup, once), adds "System.GC.Gen0Size" (128 MB),
/// checks the result is valid JSON before writing. Revert: puts the backup back (or removes the line).
/// Takes effect at the next game start. Game updates / Steam "verify files" restore the original file; the
/// settings then show "not applied" and the button can be used again.
/// </summary>
public static class GcTuner
{
    public const string Key = "System.GC.Gen0Size";
    // v0.31.1: the runtime reported GCGen0MaxBudget=8388608 and Gen0Size alone changed nothing (80 gen0 GCs per 5 s
    // before and after). The max budget caps the gen0 budget, so it is raised too. The startup log shows whether
    // the runtime takes it (GCGen0MaxBudget=134217728).
    public const string Key2 = "System.GC.Gen0MaxBudget";
    public const long Gen0Bytes = 128L * 1024 * 1024;

    private static string? path;
    private static string? lastMessage;
    private static int lastCount = -1;
    private static float lastTime;
    private static float rate = -1;

    public static string? ConfigPath
    {
        get
        {
            if (path != null) return path;
            foreach (var dir in new[] { AppContext.BaseDirectory, Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? "" })
            {
                if (string.IsNullOrEmpty(dir)) continue;
                var p = Path.Combine(dir, "RimWorld.runtimeconfig.json");
                if (File.Exists(p)) return path = p;
            }
            return null;
        }
    }

    public static string BackupPath => ConfigPath + ".bmp-backup";

    /// <summary>True if the file in the game folder has the setting (applies from the next start).</summary>
    public static bool InFile()
    {
        try { var p = ConfigPath; if (p == null) return false; var t = File.ReadAllText(p); return t.Contains("\"" + Key + "\"") && t.Contains("\"" + Key2 + "\""); }
        catch { return false; }
    }

    private static bool AnyInFile()
    {
        try { var p = ConfigPath; if (p == null) return false; var t = File.ReadAllText(p); return t.Contains("\"" + Key + "\"") || t.Contains("\"" + Key2 + "\""); }
        catch { return false; }
    }

    /// <summary>What the running garbage collector reports for its gen0 size (0 / null if not set or unknown).</summary>
    public static long? ActiveGen0()
    {
        try
        {
            foreach (var kv in GC.GetConfigurationVariables())
                if (kv.Key.Equals("GCGen0MaxBudget", StringComparison.OrdinalIgnoreCase))
                {
                    long v = Convert.ToInt64(kv.Value);
                    return v >= Gen0Bytes ? v : 0;
                }
        }
        catch { }
        return null;
    }

    /// <summary>Small (gen0) collections per second, sampled while the settings window is open.</summary>
    public static float Gen0PerSecond()
    {
        int c = GC.CollectionCount(0);
        float t = Time.realtimeSinceStartup;
        if (lastCount < 0) { lastCount = c; lastTime = t; }
        else if (t - lastTime >= 2f) { rate = (c - lastCount) / (t - lastTime); lastCount = c; lastTime = t; }
        return rate;
    }

    public static string StartupStatus()
    {
        bool f = InFile();
        long? a = ActiveGen0();
        string active = a.HasValue && a.Value > 0 ? $"runtime reports a {a.Value / (1024 * 1024)} MB gen0 budget" : "runtime still reports the small gen0 budget";
        if (f) return $"GC tuning: in RimWorld.runtimeconfig.json, {active} this session";
        if (AnyInFile()) return "GC tuning: only the first setting is in RimWorld.runtimeconfig.json (it had no effect); use 'Update garbage collector tuning' in the mod settings";
        return BigMapPathingMod.Settings.gcTuneApplied
            ? "GC tuning: was applied but RimWorld.runtimeconfig.json no longer has it (game update or file check?). Use the button in the mod settings to apply it again."
            : "GC tuning: not applied";
    }

    public static void DrawSettings(Listing_Standard l)
    {
        var p = ConfigPath;
        if (p == null) { l.Label("Garbage collector tuning: RimWorld.runtimeconfig.json not found in the game folder."); return; }
        bool f = InFile();
        long? a = ActiveGen0();
        float r = Gen0PerSecond();
        string now = r < 0 ? "measuring..." : r.ToString("F1") + " per second";
        l.Label($"Garbage collector: setting {(f ? "IN the game's runtime file" : "not in the game's runtime file")}; " +
                $"{(a.HasValue && a.Value > 0 ? $"runtime reports a {a.Value / (1024 * 1024)} MB budget" : "runtime still reports the small budget")}. Small collections right now (only meaningful while unpaused): {now}.");
        if (!f)
        {
            if (l.ButtonText(AnyInFile() ? "Update garbage collector tuning (adds the second setting; applies after restart)" : "Tune garbage collector: fewer, larger cleanups (edits RimWorld.runtimeconfig.json, applies after restart)"))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    "This adds one line to RimWorld.runtimeconfig.json in your game folder (a backup is kept next to it):\n\n" +
                    $"  \"{Key}\": {Gen0Bytes}\n  \"{Key2}\": {Gen0Bytes}\n\n" +
                    "The game then cleans up memory after every 128 MB of new objects instead of every ~8 MB: roughly 15x fewer pauses, about 100-150 MB more memory in use. " +
                    "Takes effect the next time you start the game. You can undo it here at any time. A game update or Steam 'verify files' puts the original file back.",
                    Apply));
        }
        else
        {
            if (l.ButtonText("Undo garbage collector tuning (restores the original RimWorld.runtimeconfig.json, applies after restart)"))
                Revert();
        }
        if (lastMessage != null) l.Label(lastMessage);
    }

    public static void Apply()
    {
        try
        {
            var p = ConfigPath!;
            string text = File.ReadAllText(p);
            if (InFile()) { lastMessage = "Already applied. Restart the game for it to take effect."; return; }
            int i = text.IndexOf("\"configProperties\"", StringComparison.Ordinal);
            int brace = i < 0 ? -1 : text.IndexOf('{', i);
            if (brace < 0) { lastMessage = "Couldn't find configProperties in the file; nothing changed."; return; }
            string add = "";
            if (!text.Contains("\"" + Key + "\"")) add += $"\n      \"{Key}\": {Gen0Bytes},";
            if (!text.Contains("\"" + Key2 + "\"")) add += $"\n      \"{Key2}\": {Gen0Bytes},";
            string updated = text.Substring(0, brace + 1) + add + text.Substring(brace + 1);
            using (var doc = JsonDocument.Parse(updated))
            {
                var props = doc.RootElement.GetProperty("runtimeOptions").GetProperty("configProperties");
                if (props.GetProperty(Key).GetInt64() != Gen0Bytes || props.GetProperty(Key2).GetInt64() != Gen0Bytes) throw new Exception("check failed");
            }
            if (!File.Exists(BackupPath)) File.Copy(p, BackupPath);
            File.WriteAllText(p, updated);
            BigMapPathingMod.Settings.gcTuneApplied = true;
            BigMapPathingMod.Settings.Write();
            lastMessage = "Applied. Restart the game; the log line 'GC tuning' then shows whether it is active.";
            Log.Message("[BigMapPathing] GC tuning applied to " + p + " (backup: " + BackupPath + ")");
        }
        catch (Exception e)
        {
            lastMessage = "Couldn't change the file (nothing changed): " + e.Message;
            Log.Warning("[BigMapPathing] GC tuning failed: " + e);
        }
    }

    public static void Revert()
    {
        try
        {
            var p = ConfigPath!;
            string b = File.Exists(BackupPath) ? File.ReadAllText(BackupPath) : "";
            if (b.Length > 0 && !b.Contains("\"" + Key + "\"") && !b.Contains("\"" + Key2 + "\""))
                File.Copy(BackupPath, p, true);
            else
            {
                var lines = File.ReadAllLines(p).Where(x => !x.Contains("\"" + Key + "\"") && !x.Contains("\"" + Key2 + "\"")).ToArray();
                File.WriteAllLines(p, lines);
            }
            BigMapPathingMod.Settings.gcTuneApplied = false;
            BigMapPathingMod.Settings.Write();
            lastMessage = "Original settings restored. Restart the game for it to take effect.";
            Log.Message("[BigMapPathing] GC tuning removed from " + p);
        }
        catch (Exception e)
        {
            lastMessage = "Couldn't restore the file: " + e.Message;
            Log.Warning("[BigMapPathing] GC tuning undo failed: " + e);
        }
    }

    // ---- v0.33: relaunch with the GC environment variable (idea: Prepatcher/Prestarter run before the game proper) ----
    // The gen0 minimum budget (GCgen0size) is read only from the environment when the runtime starts, so the mod
    // restarts the game once, early in loading, with DOTNET_GCgen0size set. A guard variable stops loops.
    public const string EnvVar = "DOTNET_GCgen0size";
    public const string EnvValue = "0x8000000"; // 128 MB (hex, as the runtime reads it)
    public const string Guard = "BIGMAPPATHING_RELAUNCHED";
    public static string RelaunchStatus = "off";

    public static bool EnvActive => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(EnvVar));

    /// <summary>Called first thing in the mod constructor. Returns only if no relaunch happens.</summary>
    public static void MaybeRelaunch()
    {
        try
        {
            if (EnvActive) { RelaunchStatus = $"active ({EnvVar}={Environment.GetEnvironmentVariable(EnvVar)}" + (Environment.GetEnvironmentVariable(Guard) == "1" ? ", relaunched by this mod)" : ", set outside the game)"); return; }
            if (!BigMapPathingMod.Settings.gcRelaunch) { RelaunchStatus = "off"; return; }
            if (Environment.GetEnvironmentVariable(Guard) == "1") { RelaunchStatus = "relaunched, but the variable didn't arrive; not trying again"; return; }
            string? exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) { RelaunchStatus = "couldn't find the game's program file"; return; }
            var args = Environment.GetCommandLineArgs().Skip(1).ToList();
            ProcessStartInfo psi;
            if (OperatingSystem.IsWindows())
            {
                // Start the new game ~2 s later (through a hidden cmd), so this process has exited and released
                // Player.log and the other files the new one opens at startup.
                string Q(string a) => "\"" + a.Replace("\"", "\\\"") + "\"";
                string cmdLine = "/c ping -n 3 127.0.0.1 >nul & start \"\" " + Q(exe) + (args.Count > 0 ? " " + string.Join(" ", args.Select(Q)) : "");
                psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", cmdLine) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.CurrentDirectory };
            }
            else
            {
                psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Environment.CurrentDirectory };
                foreach (var a in args) psi.ArgumentList.Add(a);
            }
            psi.Environment[EnvVar] = EnvValue;
            psi.Environment[Guard] = "1";
            Log.Message($"[BigMapPathing] Restarting the game once with {EnvVar}={EnvValue} (larger memory cleanup threshold): {psi.FileName} {psi.Arguments}{string.Join(" ", psi.ArgumentList)}");
            var child = Process.Start(psi);
            if (child == null) { RelaunchStatus = "restart failed (no process)"; return; }
            Environment.Exit(0);
        }
        catch (Exception e)
        {
            RelaunchStatus = "restart failed: " + e.Message;
            Log.Warning("[BigMapPathing] GC relaunch failed, continuing normally: " + e);
        }
    }

    public static void DrawRelaunch(Listing_Standard l)
    {
        bool before = BigMapPathingMod.Settings.gcRelaunch;
        l.CheckboxLabeled("Larger memory cleanup threshold: restart the game once at launch with it (adds ~10 s to startup)", ref BigMapPathingMod.Settings.gcRelaunch,
            "The runtime only reads this setting from the environment when the game starts, so the mod restarts RimWorld once, early in loading, with DOTNET_GCgen0size=128 MB. " +
            "Measured before: ~14 small memory cleanups per second (~6% of the time paused). Steam may show the game as stopped after the restart; playing is unaffected. Takes effect next launch.");
        if (before != BigMapPathingMod.Settings.gcRelaunch) BigMapPathingMod.Settings.Write();
        l.Label("  Status this session: " + RelaunchStatus);
    }
}
