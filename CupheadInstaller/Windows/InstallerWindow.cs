using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace CupHeads
{
    internal sealed class InstallerWindow : Form
    {
        private const string Origin = "https://cupheads.invalid/";
        private const string Page = Origin + "index.html";
        private readonly WebView2 browser = new WebView2();
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly Task<Setup.Selection> discovery = Task.Run(Setup.FindGame);
        private string approved;
        private bool installing;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public InstallerWindow()
        {
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(8, 9, 16);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(804, 650);
            MinimumSize = SizeFromClientSize(new Size(590, 478));
            browser.DefaultBackgroundColor = BackColor;
            browser.Dock = DockStyle.Fill;
            browser.AllowExternalDrop = false;
            Controls.Add(browser);
            Opacity = 0;
            FormClosing += (_, e) => { if (installing) e.Cancel = true; };
            Shown += Initialize;
        }

        private async void Initialize(object sender, EventArgs args)
        {
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.Local, "WebView"));
                await browser.EnsureCoreWebView2Async(env);
                var core = browser.CoreWebView2;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreHostObjectsAllowed = false;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;
                core.NewWindowRequested += (_, e) => e.Handled = true;
                core.NavigationStarting += (_, e) => e.Cancel = installing || e.Uri != Page;
                core.DownloadStarting += (_, e) => e.Cancel = true;
                core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
                core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All,
                    CoreWebView2WebResourceRequestSourceKinds.All);
                core.WebResourceRequested += (_, e) => e.Response = Resource(env, e.Request.Uri);
                core.WebMessageReceived += Receive;
                await core.AddScriptToExecuteOnDocumentCreatedAsync(Encoding.UTF8.GetString(Program.Read("bridge.js")));
                core.NavigationCompleted += (_, e) =>
                {
                    if (!e.IsSuccess)
                    {
                        if (e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled) return;
                        Program.Failure(new Exception("Could not load setup: " + e.WebErrorStatus));
                        Close();
                        return;
                    }
                    Text = "CupHeads Setup";
                    Opacity = 1;
                    browser.Focus();
                    // WinForms selects the first link on entry. Start at the page heading
                    // so pressing Enter on startup cannot accidentally open release notes.
                    _ = core.ExecuteScriptAsync("document.querySelector('main').focus({preventScroll:true})");
                };
                core.Navigate(Page);
            }
            catch (Exception error) { Program.Failure(error); Close(); }
        }

        // The browser can only request these UI files, never the mod payload or game files.
        private static readonly Dictionary<string, string> Types = new Dictionary<string, string>
        {
            ["index.html"] = "text/html; charset=utf-8",
            ["app.js"] = "text/javascript",
            ["lens.js"] = "text/javascript",
            ["style.css"] = "text/css",
            ["glass.css"] = "text/css",
            ["type/ibm-plex-sans.woff2"] = "font/woff2",
            ["type/jost.woff2"] = "font/woff2"
        };

        private static CoreWebView2WebResourceResponse Resource(CoreWebView2Environment env, string url)
        {
            if (url.StartsWith(Origin, StringComparison.Ordinal) && Types.TryGetValue(url.Substring(Origin.Length), out var type))
            {
                var bytes = Program.Read("ui/" + Path.GetFileName(url));
                return env.CreateWebResourceResponse(new MemoryStream(bytes), 200, "OK",
                    "Content-Type: " + type + "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
            }
            return env.CreateWebResourceResponse(null, 404, "Not Found", "");
        }

        private void Send(object message)
        {
            if (!IsDisposed) browser.CoreWebView2.PostWebMessageAsJson(json.Serialize(message));
        }

        private sealed class Request
        {
            public int id { get; set; }
            public string op { get; set; }
            public string dir { get; set; }
        }

        private async void Receive(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (e.Source != Page || browser.CoreWebView2.Source != Page) return;
            int id = 0;
            try
            {
                var request = json.Deserialize<Request>(e.WebMessageAsJson);
                id = request.id;
                var result = await HandleRequest(request);
                Send(new { id, result });
            }
            catch (Exception error) { Send(new { id, error = error.Message }); }
        }

        private static void Open(string path)
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }

        private async Task<object> HandleRequest(Request request)
        {
            if (installing) throw new InvalidOperationException("Installation in progress.");
            var dir = request.dir;
            switch (request.op)
            {
                case "version": return Program.App.GetName().Version.ToString(3);
                case "steam": Open("steam://open/main"); return null;
                case "detect":
                    var game = await discovery;
                    approved = game?.dir;
                    return game;
                case "browse":
                    using (var dialog = new FolderBrowserDialog { Description = "Choose the folder containing Cuphead.exe",
                        SelectedPath = approved ?? "", ShowNewFolderButton = false })
                    {
                        if (dialog.ShowDialog(this) != DialogResult.OK) return null;
                        var folder = dialog.SelectedPath;
                        var selection = await Task.Run(() => new Setup.Selection(folder));
                        approved = selection.state.valid ? folder : null;
                        return selection;
                    }
            }
            if (dir == null || dir != approved) throw new InvalidOperationException("Select the Cuphead folder first.");
            switch (request.op)
            {
                case "verify": return await Task.Run(() => Setup.Inspect(dir));
                case "open":
                    if (!Setup.Inspect(dir).valid) throw new IOException("Choose the game folder again.");
                    Open(dir);
                    return null;
                case "launch":
                    if (!Setup.Inspect(dir).ready) throw new IOException("Check your installation before launching.");
                    Setup.EnsureClosed();
                    Open("steam://rungameid/268910");
                    return null;
                case "install":
                    installing = true;
                    try
                    {
                        return await Task.Run(() => Setup.Install(dir, (percent, message) =>
                            BeginInvoke(new Action(() => Send(new { percent, message })))));
                    }
                    finally { installing = false; }
                default: throw new InvalidOperationException("Unknown command.");
            }
        }
    }
}
