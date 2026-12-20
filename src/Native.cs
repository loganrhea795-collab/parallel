using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

static class Native
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetPackagesByPackageFamily(string family, ref uint count, IntPtr names, ref uint size, IntPtr buffer);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetPackagePathByFullName(string full, ref uint size, StringBuilder buffer);
    public static string Locate(string app)
    {
        var family = app == "ChatGPT" ? "OpenAI.Codex_2p2nqsd0c76g0" : "Claude_pzs8sxrjxfjjc";
        uint count = 0, size = 0;
        if (GetPackagesByPackageFamily(family, ref count, IntPtr.Zero, ref size, IntPtr.Zero) != 122 || count == 0)
            return null;
        var names = Marshal.AllocHGlobal(checked((int)count * IntPtr.Size));
        var buf = Marshal.AllocHGlobal(checked((int)size * 2));
        try
        {
            if (GetPackagesByPackageFamily(family, ref count, names, ref size, buf) != 0)
                return null;
            var hits = new List<Tuple<Version, string>>();
            for (int i = 0; i < count; i++)
            {
                var full = Marshal.PtrToStringUni(Marshal.ReadIntPtr(names, i * IntPtr.Size));
                uint len = 0;
                if (GetPackagePathByFullName(full, ref len, null) != 122)
                    continue;
                var sb = new StringBuilder((int)len);
                if (GetPackagePathByFullName(full, ref len, sb) != 0)
                    continue;
                var file = Path.Combine(sb.ToString(), "app", app + ".exe");
                if (File.Exists(file) && Version.TryParse(full.Split('_')[1], out var v))
                    hits.Add(Tuple.Create(v, file));
            }
            return hits.OrderByDescending(x => x.Item1).Select(x => x.Item2).FirstOrDefault();
        }
        finally { Marshal.FreeHGlobal(names); Marshal.FreeHGlobal(buf); }
    }
    static readonly Dictionary<string, bool> supported = new Dictionary<string, bool>();
    public static bool Supports(string file, string app)
    {
        if (file == null)
            return false;
        if (supported.TryGetValue(file, out bool known))
            return known;
        string archive = Path.Combine(Path.GetDirectoryName(file), "resources", "app.asar");
        var key = app == "ChatGPT" ? "CODEX_ELECTRON_USER_DATA_PATH" : "CLAUDE_USER_DATA_DIR";
        using (var s = File.OpenRead(archive))
        {
            byte[] buf = new byte[512 * 1024 + 64];
            int prev = 0, n;
            while ((n = s.Read(buf, prev, buf.Length - prev)) > 0)
            {
                if (Encoding.ASCII.GetString(buf, 0, n + prev).Contains(key))
                    return supported[file] = true;
                int total = prev + n;
                prev = Math.Min(total, 64);
                Buffer.BlockCopy(buf, total - prev, buf, 0, prev);
            }
        }
        return supported[file] = false;
    }
    public static string Folder(string id) => Path.Combine(Start.root, "profiles", Guid.ParseExact(id, "N").ToString("N"));
    public static Process Launch(string app, string id)
    {
        if (app != "ChatGPT" && app != "Claude")
            throw new Exception("Unknown desktop app.");
        var file = Locate(app);
        if (file == null)
            throw new Exception("Could not find the installed " + app + " Windows package. Install or update the desktop app and try again.");
        if (!Supports(file, app))
            throw new Exception("This version of " + app + " no longer reports a separate profile option. Launch canceled.");
        var dir = Folder(id);
        var data = Path.Combine(dir, "desktop");
        var home = Path.Combine(dir, "home");
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(home);
        var psi = new ProcessStartInfo(file, "--user-data-dir=\"" + data + "\"") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(file) };
        foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().ToArray())
        {
            string key = k.ToUpperInvariant();
            if (new[] { "CODEX_", "CLAUDE_", "ANTHROPIC_", "OPENAI_", "ELECTRON_", "CHATGPT_", "NODE_OPTIONS", "NODE_PATH" }.Any(x => key.StartsWith(x)))
                psi.EnvironmentVariables.Remove(k);
        }
        if (app == "ChatGPT")
        {
            psi.EnvironmentVariables["CODEX_ELECTRON_USER_DATA_PATH"] = data;
            psi.EnvironmentVariables["CODEX_HOME"] = home;
        }
        else
        {
            psi.EnvironmentVariables["CLAUDE_USER_DATA_DIR"] = data;
            psi.EnvironmentVariables["CLAUDE_CONFIG_DIR"] = home;
        }
#if QA
    psi.WindowStyle=ProcessWindowStyle.Hidden;
#endif
        return Process.Start(psi);
    }
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback cb, IntPtr p);
    delegate bool Callback(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int action);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, int flags);
    public static Dictionary<int, IntPtr> Windows(HashSet<int> ids)
    {
        var found = new Dictionary<int, IntPtr>();
        if (ids.Count > 0)
            EnumWindows((w, p) =>
            {
                GetWindowThreadProcessId(w, out int pid);
                if (ids.Contains(pid) && !found.ContainsKey(pid) && IsWindowVisible(w) && GetWindow(w, 4) == IntPtr.Zero)
                {
                    var cls = new StringBuilder(128);
                    GetClassName(w, cls, cls.Capacity);
                    if (cls.ToString() == "Chrome_WidgetWin_1")
                        found[pid] = w;
                }
                return true;
            }, IntPtr.Zero);
        return found;
    }
    public static bool Unhide(IntPtr h, int pid)
    {
        GetWindowThreadProcessId(h, out int owner);
        if (owner != pid)
            return false;
        var cls = new StringBuilder(128);
        GetClassName(h, cls, 128);
        if (cls.ToString() != "Chrome_WidgetWin_1")
            return false;
        ShowWindowAsync(h, 9);
        SetForegroundWindow(h);
        return true;
    }
    public static void Focus(IntPtr h)
    {
        if (IsIconic(h))
            ShowWindowAsync(h, 9);
        SetForegroundWindow(h);
    }
    public static Rectangle Slot(Rectangle r, int n, int i)
    {
        int cols = (int)Math.Ceiling(Math.Sqrt(n)), rows = (n + cols - 1) / cols;
        if (r.Width < r.Height && n == 2)
        {
            cols = 1;
            rows = 2;
        }
        int row = i / cols, col = i % cols;
        cols = Math.Min(cols, n - row * cols);
        return Rectangle.FromLTRB(r.Left + col * r.Width / cols, r.Top + row * r.Height / rows, r.Left + (col + 1) * r.Width / cols, r.Top + (row + 1) * r.Height / rows);
    }
    public static void Tile(Rectangle r, IntPtr[] handles)
    {
        for (int i = 0; i < handles.Length; i++)
        {
            var h = handles[i];
            var a = Slot(r, handles.Length, i);
            if (IsIconic(h) || IsZoomed(h))
                ShowWindowAsync(h, 9);
            SetWindowPos(h, IntPtr.Zero, a.Left, a.Top, a.Width, a.Height, 0x4010);
        }
        if (handles.Length > 0)
            Focus(handles[0]);
    }
}
