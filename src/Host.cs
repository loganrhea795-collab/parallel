using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Net;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Map = System.Collections.Generic.Dictionary<string, object>;
[assembly: AssemblyTitle("Parallel")]
[assembly: AssemblyProduct("Parallel Desktop")]
[assembly: AssemblyDescription("Independent desktop sessions for ChatGPT and Claude")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

static class Start
{
    public static string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ParallelSessions");
    public static byte[] Bytes(string name)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        {
            if (s == null)
                return null;
            using (var mem = new MemoryStream())
            {
                s.CopyTo(mem);
                return mem.ToArray();
            }
        }
    }
    public static void Error(Exception x)
    {
#if QA
    File.AppendAllText(Path.Combine(root,"error.log"),x.ToString()+"\n");
    Environment.Exit(1);
#else
        MessageBox.Show(x.Message + "\n\nIf WebView2 is missing, install Microsoft Edge WebView2 Runtime for x64 and reopen Parallel.", "Parallel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
#endif
    }
    [STAThread]
    static void Main()
    {
        try
        {
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling", false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths", false);
#if QA
        root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"parallel-test-data");
#endif
            Directory.CreateDirectory(root);
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            AppDomain.CurrentDomain.AssemblyResolve += (_, a) =>
            {
                var n = new AssemblyName(a.Name).Name;
                if (n != "Microsoft.Web.WebView2.Core" && n != "Microsoft.Web.WebView2.WinForms")
                    return null;
                return Assembly.Load(Bytes(n + ".dll"));
            };
            var native = Path.Combine(root, "sdk-1.0.4402.50");
            Directory.CreateDirectory(native);
            var loader = Path.Combine(native, "WebView2Loader.dll");
            var bytes = Bytes("Loader");
            if (!File.Exists(loader) || !File.ReadAllBytes(loader).SequenceEqual(bytes))
                File.WriteAllBytes(loader, bytes);
            Run(native);
        }
        catch (Exception x) { Error(x); }
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Run(string native)
    {
        CoreWebView2Environment.SetLoaderDllFolderPath(native);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, a) => Error(a.Exception);
        using (var guard = new System.Threading.Mutex(true, @"Local\ParallelSessionDesk-a82c" + (root.EndsWith("test-data") ? "-qa" : ""), out var first))
        {
            if (!first)
            {
                MessageBox.Show("Parallel is already open. Select it on the taskbar to return to your sessions.", "Parallel");
                return;
            }
            Application.Run(new Hub());
        }
    }
}
partial class Hub : Form
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w, int k, ref int v, int n);
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 128 * 1024 * 1024 };
    readonly WebView2 shell = new WebView2();

    readonly Color bg = Color.FromArgb(246, 247, 250);
    const string HomeUrl = "https://parallel.local/";
    public Hub()
    {
        Text = "Parallel";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = bg;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        var bounds = Screen.FromPoint(Cursor.Position).WorkingArea;
        float scale;
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
            scale = g.DpiX / 96;
        Size = new Size(Math.Min((int)(1070 * scale), bounds.Width - 32), Math.Min((int)(770 * scale), bounds.Height - 32));
        MinimumSize = new Size(Math.Min((int)(680 * scale), bounds.Width - 32), Math.Min((int)(530 * scale), bounds.Height - 32));
#if QA
    ShowInTaskbar=false;Opacity=0;
#endif
        shell.Dock = DockStyle.Fill;
        shell.DefaultBackgroundColor = bg;
        Controls.Add(shell);
        Shown += async (_, e) => { try { int on = 0; DwmSetWindowAttribute(Handle, 20, ref on, 4); await Init(); } catch (Exception x) { Start.Error(x); Close(); } };
        LoadAccounts();
        FormClosing += (_, e) => { ticker.Stop(); };
    }
    async Task Init()
    {
        var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Start.root, "Desk"));
        await shell.EnsureCoreWebView2Async(env);
        var c = shell.CoreWebView2;
        c.Settings.AreHostObjectsAllowed = false;
        c.Settings.AreDefaultContextMenusEnabled = false;
        c.Settings.IsStatusBarEnabled = false;
        c.Settings.IsZoomControlEnabled = false;
        c.Settings.IsPinchZoomEnabled = false;
        c.Settings.AreDevToolsEnabled = false;
        c.Settings.AreBrowserAcceleratorKeysEnabled = false;
        c.Settings.IsSwipeNavigationEnabled = false;
        c.AddWebResourceRequestedFilter(HomeUrl + "*", CoreWebView2WebResourceContext.All);
        c.WebResourceRequested += (_, e) =>
        {
            var u = new Uri(e.Request.Uri);
            if (u.Host != "parallel.local")
                return;
            string f = u.AbsolutePath.TrimStart('/');
            if (f == "")
                f = "index.html";
            var b = Start.Bytes("ui." + f);
            string kind = f.EndsWith(".html") ? "text/html" : f.EndsWith(".js") ? "text/javascript" : f.EndsWith(".css") ? "text/css" : f.EndsWith(".svg") ? "image/svg+xml" : f.EndsWith(".woff2") ? "font/woff2" : "text/plain";
            e.Response = env.CreateWebResourceResponse(new MemoryStream(b ?? new byte[0]), b == null ? 404 : 200, b == null ? "Not Found" : "OK", "Content-Type: " + kind + "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\n");
        };
        c.NavigationStarting += (_, e) => { if (e.Uri != HomeUrl) e.Cancel = true; };
        c.NewWindowRequested += (_, e) => e.Handled = true;
        c.WebMessageReceived += (_, e) => { if (e.Source == HomeUrl) { string msg = e.WebMessageAsJson; BeginInvoke(new Action(() => HandleMessage(msg))); } };
        c.PermissionRequested += (_, e) => { if (!e.Uri.StartsWith(HomeUrl)) e.State = CoreWebView2PermissionState.Deny; };
#if QA
    c.NavigationCompleted+=async(_,e)=>{try{await Test();}catch(Exception x){Start.Error(x);}};
#endif
        c.Navigate(HomeUrl);
    }
    void Emit(object obj)
    {
        if (!IsDisposed && !Disposing && shell.CoreWebView2 != null)
            shell.CoreWebView2.PostWebMessageAsJson(json.Serialize(obj));
    }
    static string S(Map m, string key) => m.TryGetValue(key, out var val) ? Convert.ToString(val) ?? "" : "";
}
