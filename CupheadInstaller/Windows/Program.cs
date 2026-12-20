using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;

namespace CupHeads
{
    internal static class Program
    {
        internal static readonly string Local = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CupHeads");
        internal static readonly Assembly App = typeof(Program).Assembly;

        internal static byte[] Read(string name)
        {
            using (var input = App.GetManifestResourceStream(name))
            {
                if (input == null) throw new FileNotFoundException("Installer resource missing: " + name);
                using (var reader = new BinaryReader(input)) return reader.ReadBytes((int)input.Length);
            }
        }

        // Only the small native WebView2 loader needs an on-disk path.
        private static string Loader()
        {
            var data = Read("sdk/WebView2Loader.dll");
            var folder = Path.Combine(Local, "SDK", Setup.Hash(data));
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, "WebView2Loader.dll");
            if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(data))
            {
                var temp = Path.Combine(folder, Guid.NewGuid().ToString("N"));
                File.WriteAllBytes(temp, data);
                if (File.Exists(file)) File.Replace(temp, file, null);
                else File.Move(temp, file);
                File.WriteAllBytes(Path.Combine(folder, "LICENSE.txt"), Read("sdk/LICENSE.txt"));
            }
            return folder;
        }

        [STAThread]
        private static void Main()
        {
            using (var mutex = new Mutex(true, @"Local\CupHeads.Setup", out bool first))
            {
                if (!first)
                {
                    MessageBox.Show("CupHeads Setup is already running.", "CupHeads");
                    return;
                }
                AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
                {
                    var name = new AssemblyName(e.Name).Name;
                    return name == "Microsoft.Web.WebView2.Core" || name == "Microsoft.Web.WebView2.WinForms"
                        ? Assembly.Load(Read("sdk/" + name + ".dll")) : null;
                };
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Run(Loader());
                }
                catch (Exception error) { Failure(error); }
            }
        }

        internal static void Failure(Exception error)
        {
            Trace.WriteLine(error);
            MessageBox.Show(error.GetBaseException().Message + "\n\nCheck that Microsoft Edge WebView2 Runtime is installed, then try again.",
                "CupHeads Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Run(string loader)
        {
            Microsoft.Web.WebView2.Core.CoreWebView2Environment.SetLoaderDllFolderPath(loader);
            Application.Run(new InstallerWindow());
        }
    }
}
