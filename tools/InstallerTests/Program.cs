using System;
using System.IO;
using System.Linq;
using System.Text;
using CupHeads;

internal static class InstallerTests
{
    private static int passed;
    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception("Failed: " + description);
        Console.WriteLine("OK  " + description);
        passed++;
    }

    private static void Test(string dir, string arch)
    {
        Directory.CreateDirectory(dir);
        Check(!Setup.Inspect(dir).valid, "Reject empty folder");
        var managed = Directory.CreateDirectory(Path.Combine(dir, "Cuphead_Data", "Managed"));
        File.WriteAllText(Path.Combine(managed.FullName, "Assembly-CSharp.dll"), "");
        var exe = Path.Combine(dir, "Cuphead.exe");
        File.WriteAllText(exe, "MZ");
        Check(!Setup.Inspect(dir).valid, "Reject truncated executable");
        using (var writer = new BinaryWriter(File.Create(exe)))
        {
            writer.Write(Encoding.ASCII.GetBytes("MZ"));
            writer.BaseStream.Position = 60;
            writer.Write(1024);
            writer.BaseStream.Position = 1024;
            writer.Write(0x4550);
            writer.Write((ushort)(arch == "x64" ? 0x8664 : 0x14c));
        }
        Check(Setup.Inspect(dir).arch == arch, "Read " + arch + " machine field past 512 bytes");
        var plugin = Path.Combine(dir, "BepInEx", "plugins", "CupheadOnline");
        var mod = Path.Combine(plugin, "CupheadOnline.dll");
        var legacy = Path.Combine(plugin, "LiteNetLib.dll");
        var config = Path.Combine(dir, "doorstop_config.ini");
        Action<int, string> ignore = (_, __) => {};
        Setup.State Install(Action<int, string> progress) => Setup.InstallFiles(dir, progress, () => {});
        foreach (int stopAt in new[] { 1, 2 })
        {
            int checks = 0;
            try
            {
                Setup.InstallFiles(dir, ignore, () => { if (++checks == stopAt) throw new IOException("running"); });
                throw new Exception("Expected game process check to abort.");
            }
            catch (IOException e) when (e.Message == "running") { }
            Check(!Directory.Exists(plugin) && !File.Exists(config), "Game open at check " + stopAt + " stops all writes");
        }
        Check(Install(ignore).ready, "Offline clean install");
        Check(File.ReadAllBytes(mod).SequenceEqual(CupHeads.Program.Read("assets/CupheadOnline.dll")), "Exact mod bytes");
        File.AppendAllText(config, "\r\n; custom setting\r\n");
        File.WriteAllText(mod, "old version");
        File.WriteAllText(legacy, "obsolete");
        var state = Setup.Inspect(dir);
        Check(state.hasLoader && !state.matches && state.legacy.Length == 1, "Detect old mod and legacy file");

        try
        {
            Install((percent, message) => { if (percent == 92) throw new IOException("test rollback"); });
            throw new Exception("Expected installation to abort.");
        }
        catch (IOException e) when (e.Message == "test rollback") { }
        Check(File.ReadAllText(mod) == "old version" && File.ReadAllText(legacy) == "obsolete", "Roll back writes and cleanup");
        Check(Install(ignore).ready && !File.Exists(legacy), "Update and remove obsolete file");
        Check(File.ReadAllText(config).Contains("custom setting"), "Leave a working loader alone");

        File.WriteAllText(config, "enabled=false");
        Check(!Setup.Inspect(dir).ready && Install(ignore).ready, "Repair disabled loader");
        File.Delete(Path.Combine(dir, "winhttp.dll"));
        Check(!Setup.Inspect(dir).ready && Install(ignore).ready, "Repair missing proxy");
        File.WriteAllText(Path.Combine(dir, "BepInEx", "core", "0Harmony.dll"), "MZ");
        Check(!Setup.Inspect(dir).ready && Install(ignore).ready, "Repair truncated core assembly");
        File.WriteAllText(mod, "another version");
        using (File.Open(config, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            File.Delete(Path.Combine(dir, "winhttp.dll"));
            try
            {
                Install(ignore);
                throw new Exception("Expected locked target to abort.");
            }
            catch (IOException) { }
        }
        Check(File.ReadAllText(mod) == "another version", "Restore plugin after failed loader replacement");
        Check(!Directory.EnumerateDirectories(dir, ".cupheads-*").Any(), "Remove temporary files");
    }

    private static void Main()
    {
        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "CupHeadsTests-" + Guid.NewGuid().ToString("N")));
        try
        {
            foreach (var arch in new[] { "x64", "x86" }) Test(Path.Combine(root.FullName, arch), arch);
            Console.WriteLine(passed + " Windows installer checks passed.");
        }
        finally { root.Delete(true); }
    }
}
