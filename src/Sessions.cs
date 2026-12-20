using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Management;
using System.Runtime.InteropServices;
using Map = System.Collections.Generic.Dictionary<string, object>;

public sealed class Account
{
    public string id
    {
        get; set;
    }
    public string app
    {
        get; set;
    }
    public string name
    {
        get; set;
    }
    public bool archived
    {
        get; set;
    }
    public int pid
    {
        get; set;
    }
    public long started
    {
        get; set;
    }
    public long handle
    {
        get; set;
    }
}
partial class Hub
{
    readonly Timer ticker = new Timer { Interval = 1200 };
    readonly Dictionary<string, Process> running = new Dictionary<string, Process>();
    List<Account> sessions = new List<Account>();
    string stateFile => Path.Combine(Start.root, "sessions.json");
    string lastState = "";
    static Account Fresh(string app, string label) => new Account { id = Guid.NewGuid().ToString("N"), name = label, app = app };
    static bool ValidName(string n) => !String.IsNullOrWhiteSpace(n) && n.Length <= 44 && !n.Any(char.IsControl);
    static bool ValidApp(string app) => app == "ChatGPT" || app == "Claude";
    void LoadAccounts()
    {
        if (!File.Exists(stateFile))
        {
            for (int i = 1; i <= 2; i++)
                foreach (string a in new[] { "ChatGPT", "Claude" })
                    sessions.Add(Fresh(a, a + " " + i));
            Save();
        }
        else
        {
            sessions = json.Deserialize<List<Account>>(File.ReadAllText(stateFile));
            if (sessions == null || sessions.Any(x => x == null || !Guid.TryParseExact(x.id, "N", out var g) || g.ToString("N") != x.id || !ValidName(x.name) || !ValidApp(x.app)) || sessions.Select(x => x.id).Distinct().Count() != sessions.Count)
                throw new Exception("The saved list of sessions is damaged. Your app data is still on disk.");
            foreach (var a in sessions.Where(x => x.pid > 0))
                Reconnect(a);
        }
        ticker.Tick += (_, e) => RefreshState(false);
    }
    void Reconnect(Account a)
    {
        try
        {
            var p = Process.GetProcessById(a.pid);
            if (p.StartTime.ToUniversalTime().Ticks != a.started || !String.Equals(p.ProcessName, a.app, StringComparison.OrdinalIgnoreCase))
                return;
            using (var q = new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + a.pid))
            using (var rows = q.Get())
            {
                foreach (ManagementObject item in rows)
                {
                    string cmd = Convert.ToString(item["CommandLine"]);
                    if (cmd.IndexOf(Path.Combine(Native.Folder(a.id), "desktop"), StringComparison.OrdinalIgnoreCase) >= 0 && !p.HasExited)
                    {
                        running[a.id] = p;
                        return;
                    }
                }
            }
        }
        catch (Exception) { }
        a.pid = 0;
        a.handle = 0;
    }
    void Save()
    {
        string tmp = stateFile + ".new";
        File.WriteAllText(tmp, json.Serialize(sessions));
        if (File.Exists(stateFile))
            File.Replace(tmp, stateFile, null);
        else
            File.Move(tmp, stateFile);
    }
    bool Alive(Account a)
    {
        if (!running.TryGetValue(a.id, out var p))
            return false;
        try
        {
            if (!p.HasExited)
                return true;
        }
        catch (Exception) { }
        bool failed = Starting(a);
        running.Remove(a.id);
        p.Dispose();
        a.pid = 0;
        a.handle = 0;
        if (failed)
            Emit(new
            {
                type = "error",
                message = a.name + " stopped before opening a separate window. Check for a desktop app update, then try again."
            });
        return false;
    }
    Dictionary<int, IntPtr> Windows() => Native.Windows(new HashSet<int>(sessions.Where(Alive).Select(a => a.pid)));
    static bool Starting(Account a) => a.handle == 0 && DateTime.UtcNow.Ticks - a.started < TimeSpan.FromSeconds(24).Ticks;
    void RefreshState(bool force)
    {
        var windows = Windows();
        bool dirty = false;
        foreach (var a in sessions)
        {
            if (windows.TryGetValue(a.pid, out var h) && a.handle != h.ToInt64())
            {
                a.handle = h.ToInt64();
                dirty = true;
            }
        }
        if (dirty)
            try
            {
                Save();
            }
            catch (IOException) { }
        var model = sessions.Select(a => new { a.id, a.app, a.name, a.archived, status = !running.ContainsKey(a.id) ? "Closed" : windows.ContainsKey(a.pid) ? "Open" : Starting(a) ? "Opening" : "In tray" }).ToArray();
        var key = json.Serialize(model);
        if (force || lastState != key)
        {
            lastState = key;
            Emit(new
            {
                type = "state",
                sessions = model
            });
        }
    }
    void OpenSession(Account a)
    {
        if (a.archived)
            throw new Exception("Restore this session first.");
        if (Alive(a))
        {
            if (Windows().TryGetValue(a.pid, out var h))
            {
                Native.Focus(h);
                return;
            }
            if (Starting(a))
                return;
            if (a.handle != 0 && Native.Unhide(new IntPtr(a.handle), a.pid))
                return;
            throw new Exception("The app is still running in the background. Open it from the Windows tray, or quit this instance there before reopening.");
        }
        var p = Native.Launch(a.app, a.id);
        a.pid = p.Id;
        a.started = p.StartTime.ToUniversalTime().Ticks;
        a.handle = 0;
        running[a.id] = p;
        Save();
    }
    void HandleMessage(string raw)
    {
        try
        {
            var m = json.Deserialize<Map>(raw);
            var action = S(m, "action");
            var id = S(m, "id");
            var name = S(m, "name").Trim();
            var a = sessions.FirstOrDefault(s => s.id == id);
            if (action == "ready")
            {
                ticker.Start();
                RefreshState(true);
                return;
            }
            if (action == "tile")
            {
                var wins = Windows();
                if (wins.Count < 2)
                    throw new Exception("Open at least two session windows to tile them.");
                var handles = sessions.Where(x => wins.ContainsKey(x.pid)).Select(x => wins[x.pid]).ToArray();
                Native.Tile(Screen.FromControl(this).WorkingArea, handles);
                return;
            }
            if (action == "create" || action == "rename")
            {
                if (!ValidName(name))
                    throw new Exception("Enter a name between 1 and 44 characters.");
                if (sessions.Any(s => s != a && s.name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    throw new Exception("This name is already in use. Choose another name.");
                if (action == "create")
                {
                    string app = S(m, "app");
                    if (!ValidApp(app))
                        throw new Exception("Choose a desktop app.");
                    sessions.Add(Fresh(app, name));
                    try
                    {
                        Save();
                    }
                    catch { sessions.RemoveAt(sessions.Count - 1); throw; }
                }
                else
                {
                    if (a == null)
                        return;
                    var old = a.name;
                    a.name = name;
                    try
                    {
                        Save();
                    }
                    catch { a.name = old; throw; }
                }
            }
            else if (a != null && (action == "archive" || action == "restore"))
            {
                if (Alive(a))
                    throw new Exception("Quit this instance from its app menu before archiving it.");
                var old = a.archived;
                a.archived = action == "archive";
                try
                {
                    Save();
                }
                catch { a.archived = old; throw; }
            }
            else if (a != null && action == "open")
            {
                OpenSession(a);
            }
            else
                return;
            RefreshState(true);
            Emit(new
            {
                type = "ok",
                action
            });
        }
        catch (Exception e) { Emit(new { type = "error", message = e.Message }); }
    }
}
