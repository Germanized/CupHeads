using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace CupHeads
{
    internal static class Setup
    {
        private sealed class ModFile
        {
            public string name { get; set; }
            public string target { get; set; }
            public bool required { get; set; }
        }
        private sealed class Manifest
        {
            public string pluginFolder { get; set; }
            public ModFile[] files { get; set; }
            public string[] legacyCleanup { get; set; }
        }
        private sealed class Loader
        {
            public string version { get; set; }
            public Dictionary<string, string> sha256 { get; set; }
        }
        private static T Json<T>(string name) =>
            new JavaScriptSerializer().Deserialize<T>(Encoding.UTF8.GetString(Program.Read("assets/" + name)));
        private static readonly Manifest Mod = Json<Manifest>("install-manifest.json");
        private static readonly Loader Package = Json<Loader>("bepinex.json");
        private static readonly string[] Core =
            { "BepInEx.dll", "BepInEx.Preloader.dll", "0Harmony.dll", "MonoMod.RuntimeDetour.dll" };

        internal sealed class State
        {
            public bool valid, ready, hasCore, hasDoorstop, hasPlugin, matches;
            public bool hasLoader => hasCore && hasDoorstop;
            public string arch, message;
            public string[] legacy = Array.Empty<string>();
        }

        internal sealed class Selection
        {
            public readonly string dir;
            public readonly State state;

            internal Selection(string folder)
            {
                dir = folder;
                state = Inspect(dir);
            }
        }

        internal static Selection FindGame()
        {
            var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam",
                @"HKEY_LOCAL_MACHINE\Software\WOW6432Node\Valve\Steam", @"HKEY_LOCAL_MACHINE\Software\Valve\Steam" })
            {
                try
                {
                    if (Registry.GetValue(key, key.Contains("CURRENT_USER") ? "SteamPath" : "InstallPath", null)
                        is string root) roots.Add(Path.GetFullPath(root));
                }
                catch (Exception e) { Trace.WriteLine(e); }
            }
            foreach (var location in new[] { Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.UserProfile })
                roots.Add(Path.Combine(Environment.GetFolderPath(location), "Steam"));

            var libraries = new HashSet<string>(roots, StringComparer.OrdinalIgnoreCase);
            foreach (var root in roots)
            {
                try
                {
                    var path = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                    if (!File.Exists(path)) continue;
                    foreach (Match match in Regex.Matches(File.ReadAllText(path), @"""path""\s+""([^""]+)""", RegexOptions.IgnoreCase))
                        libraries.Add(match.Groups[1].Value.Replace(@"\\", @"\"));
                }
                catch (Exception e) { Trace.WriteLine(e); }
            }
            foreach (var library in libraries)
            {
                try
                {
                    var game = new Selection(Path.Combine(library, "steamapps", "common", "Cuphead"));
                    if (game.state.valid) return game;
                }
                catch (Exception e) { Trace.WriteLine(e); }
            }
            return null;
        }

        internal static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        private static string Architecture(string path)
        {
            if (!File.Exists(path)) return null;
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                var stream = reader.BaseStream;
                if (stream.Length < 64 || reader.ReadUInt16() != 0x5a4d) return null;
                stream.Position = 60;
                var offset = reader.ReadUInt32();
                if (offset > stream.Length - 6) return null;
                stream.Position = offset;
                if (reader.ReadUInt32() != 0x4550) return null;
                switch (reader.ReadUInt16())
                {
                    case 0x14c: return "x86";
                    case 0x8664: return "x64";
                    default: return null;
                }
            }
        }

        private static string Plugin(string dir) => Path.Combine(dir, "BepInEx", "plugins", Mod.pluginFolder);
        private static byte[] Payload(ModFile file) => Program.Read("assets/" + Path.GetFileName(file.name));

        internal static State Inspect(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Path.IsPathRooted(dir) ||
                !File.Exists(Path.Combine(dir, "Cuphead.exe")) ||
                !File.Exists(Path.Combine(dir, "Cuphead_Data", "Managed", "Assembly-CSharp.dll")))
                return new State { message = "Choose the folder containing Cuphead.exe and Cuphead_Data." };
            var arch = Architecture(Path.Combine(dir, "Cuphead.exe"));
            if (arch == null) return new State { message = "Cuphead.exe is not a supported Windows game executable." };

            var ini = Path.Combine(dir, "doorstop_config.ini");
            var config = File.Exists(ini) ? File.ReadAllText(ini) : "";
            var folder = Plugin(dir);
            var required = Mod.files.Where(f => f.required).ToArray();
            var state = new State
            {
                valid = true,
                arch = arch,
                // AnyCPU assemblies can report x86 even when the native game is x64.
                hasCore = Core.All(file => Architecture(Path.Combine(dir, "BepInEx", "core", file)) != null),
                hasDoorstop = Architecture(Path.Combine(dir, "winhttp.dll")) == arch &&
                    Regex.IsMatch(config, @"(?im)^\s*enabled\s*=\s*true\s*$") &&
                    Regex.IsMatch(config, @"(?im)^\s*target_assembly\s*=\s*BepInEx[\\/]core[\\/]BepInEx\.Preloader\.dll\s*$"),
                hasPlugin = required.All(f => File.Exists(Path.Combine(folder, f.target))),
                legacy = Mod.legacyCleanup.Where(name => File.Exists(Path.Combine(folder, name))).ToArray()
            };
            state.matches = state.hasPlugin && required.All(f =>
            {
                var target = new FileInfo(Path.Combine(folder, f.target));
                var bytes = Payload(f);
                return target.Length == bytes.Length && Hash(bytes) == Hash(File.ReadAllBytes(target.FullName));
            });
            state.ready = state.hasLoader && state.matches && state.legacy.Length == 0;
            return state;
        }

        internal static void EnsureClosed()
        {
            var games = Process.GetProcessesByName("Cuphead");
            foreach (var game in games) game.Dispose();
            if (games.Length > 0) throw new IOException("Close Cuphead completely, then try again.");
        }

        private static void IncludeLoader(List<Change> changes, string dir, string arch)
        {
            var bytes = Program.Read("assets/BepInEx_win_" + arch + "_" + Package.version + ".zip");
            if (Hash(bytes) != Package.sha256[arch])
                throw new InvalidDataException("BepInEx failed verification. Get a fresh copy of setup.");
            using (var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
            {
                foreach (var entry in zip.Entries)
                {
                    if (entry.Name == "" || entry.FullName == "changelog.txt") continue;
                    using (var input = entry.Open())
                    using (var data = new MemoryStream())
                    {
                        input.CopyTo(data);
                        changes.Add(new Change(Path.Combine(dir, entry.FullName), data.ToArray()));
                    }
                }
            }
        }

        private sealed class Change
        {
            public readonly string Target;
            public readonly byte[] Data;
            public string Backup;
            public Change(string path, byte[] data) { Target = Path.GetFullPath(path); Data = data; }

            public void Validate(string root)
            {
                if (!Target.StartsWith(root, StringComparison.OrdinalIgnoreCase) || Target.IndexOf(':', root.Length) >= 0)
                    throw new IOException("Invalid destination: " + Target);
                if (Directory.Exists(Target)) throw new IOException("Expected a file at " + Target);
                for (var path = Target; path.Length >= root.Length; path = Path.GetDirectoryName(path))
                {
                    try
                    {
                        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                            throw new IOException("Cannot install through a linked path: " + path);
                    }
                    catch (FileNotFoundException) { }
                    catch (DirectoryNotFoundException) { }
                }
            }
        }

        internal static State Install(string dir, Action<int, string> progress) =>
            InstallFiles(dir, progress, EnsureClosed);

        // The Windows host always supplies the real process check. The file
        // tests supply a simulated game process for their disposable folders.
        internal static State InstallFiles(string dir, Action<int, string> progress, Action ensureClosed)
        {
            var state = Inspect(dir);
            if (!state.valid) throw new IOException(state.message);
            ensureClosed();
            var changes = new List<Change>();
            foreach (var file in Mod.files)
            {
                if (!file.required && Program.App.GetManifestResourceInfo("assets/" + Path.GetFileName(file.name)) == null)
                    continue;
                changes.Add(new Change(Path.Combine(Plugin(dir), file.target), Payload(file)));
            }
            changes.AddRange(state.legacy.Select(name => new Change(Path.Combine(Plugin(dir), name), null)));
            progress(15, state.hasLoader ? "Keeping your existing BepInEx installation" : "Checking the BepInEx package");
            if (!state.hasLoader) IncludeLoader(changes, dir, state.arch);

            var root = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
            foreach (var change in changes) change.Validate(root);
            ensureClosed();
            // Same-volume staging allows atomic replacement. Keep backups through final verification.
            var temp = Directory.CreateDirectory(Path.Combine(root, ".cupheads-" + Guid.NewGuid().ToString("N")));
            var applied = new Stack<Change>();
            bool keepBackup = false;
            try
            {
                foreach (var change in changes)
                {
                    var prefix = Path.Combine(temp.FullName, applied.Count.ToString());
                    var pending = prefix + ".new";
                    Directory.CreateDirectory(Path.GetDirectoryName(change.Target));
                    if (change.Data != null) File.WriteAllBytes(pending, change.Data);
                    if (File.Exists(change.Target))
                    {
                        change.Backup = prefix + ".old";
                        if (change.Data == null) File.Move(change.Target, change.Backup);
                        else File.Replace(pending, change.Target, change.Backup);
                    }
                    else if (change.Data != null) File.Move(pending, change.Target);
                    else continue;
                    applied.Push(change);
                    progress(25 + 60 * applied.Count / changes.Count, "Updating " + Path.GetFileName(change.Target));
                }
                progress(92, "Verifying game files and mod version");
                var result = Inspect(dir);
                if (!result.ready) throw new IOException("The installed files failed verification.");
                return result;
            }
            catch (Exception error)
            {
                foreach (var change in applied)
                {
                    try
                    {
                        if (change.Backup == null) File.Delete(change.Target);
                        else if (File.Exists(change.Target)) File.Replace(change.Backup, change.Target, null);
                        else File.Move(change.Backup, change.Target);
                    }
                    catch (Exception e) { Trace.WriteLine(e); keepBackup = true; }
                }
                if (keepBackup) throw new IOException(error.Message + "\nSome files could not be restored. Backups remain in " + temp.FullName);
                throw;
            }
            finally
            {
                if (!keepBackup)
                {
                    try { temp.Delete(true); }
                    catch (Exception e) { Trace.WriteLine(e); }
                }
            }
        }
    }
}
