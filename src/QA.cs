using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Drawing;
using Microsoft.Web.WebView2.Core;
partial class Hub
{
    async Task Test()
    {
        var c = shell.CoreWebView2;
        string log = Path.Combine(Start.root, "qa.txt");
        File.WriteAllText(log, "");
        void Check(bool b, string msg)
        {
            File.AppendAllText(log, (b ? "PASS " : "FAIL ") + msg + "\r\n");
            if (!b)
                throw new Exception(msg);
        }
        async Task JS(string code)
        {
            await c.ExecuteScriptAsync(code);
            await Task.Delay(220);
        }
        async Task Capture(string name)
        {
            using (var f = File.Create(Path.Combine(Start.root, name + ".png")))
                await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, f);
        }
        var launched = new List<Process>();
        try
        {
            await Task.Delay(700);
            await JS("localStorage.view='grid';$('grid').click()");
            await Capture("home");
            Check(await c.ExecuteScriptAsync("all('article').length") == "4", "initial cards");
            await JS("$('filters').children[2].click();$('create').click()");
            await Capture("create");
            Check(await c.ExecuteScriptAsync("provider==='Claude' && all('article').length===2 && $('label').value==='Claude 3'") == "true", "filtered creation");
            await JS("$('label').value='Isolated';$('save').click()");
            Check(sessions.Count == 5 && sessions.Last().name == "Isolated", "add");
            await JS("all('.more').at(-1).click();$('label').value='Private';$('save').click()");
            Check(sessions.Last().name == "Private", "rename");
            await JS("all('.more').at(-1).click();$('hide').click()");
            Check(sessions.Last().archived, "archive");
            await JS("$('archive').click();document.querySelector('.archived button').click()");
            Check(!sessions.Last().archived, "restore");
            await JS("$('info').close();$('list').click()");
            Check(await c.ExecuteScriptAsync("document.body.scrollWidth<=innerWidth&&$('cards').classList.contains('list')") == "true", "list view layout");
            await JS("$('grid').click()");
            sessions.RemoveAt(4);
            Save();
            RefreshState(true);
            var rect = new Rectangle(0, 0, 1920, 1080);
            Check(Native.Slot(rect, 2, 1) == new Rectangle(960, 0, 960, 1080) && Native.Slot(rect, 4, 3) == new Rectangle(960, 540, 960, 540), "tiling geometry");
            if (Environment.GetCommandLineArgs().Contains("--native"))
            {
                foreach (var a in sessions)
                {
                    OpenSession(a);
                    launched.Add(running[a.id]);
                }
                for (int i = 0; i < 40; i++)
                {
                    await Task.Delay(550);
                    if (Windows().Count == 4 && sessions.All(a => File.Exists(Path.Combine(Native.Folder(a.id), "desktop", a.app == "ChatGPT" ? "Default" : "", "Network", "Cookies"))))
                        break;
                }
                Check(Windows().Values.Distinct().Count() == 4, "four separate native windows");
                Check(sessions.All(a => File.Exists(Path.Combine(Native.Folder(a.id), "desktop", a.app == "ChatGPT" ? "Default" : "", "Network", "Cookies"))), "four separate cookie stores");
                Check(sessions.Where(a => a.app == "ChatGPT").All(a => Directory.GetFileSystemEntries(Path.Combine(Native.Folder(a.id), "home")).Length > 0), "separate ChatGPT home directories");
                RefreshState(true);
                Save();
                running.Clear();
                sessions = json.Deserialize<List<Account>>(File.ReadAllText(stateFile));
                foreach (var a in sessions)
                    Reconnect(a);
                Check(Windows().Count == 4 && running.Count == 4, "reconnect using persisted process identities");
                Check(launched.Select(x => x.Id).OrderBy(x => x).SequenceEqual(Windows().Keys.OrderBy(x => x)), "only test windows tracked");
                await Task.Delay(500);
                await Capture("running");
            }
        }
        finally
        {
            foreach (var p in launched)
            {
                try
                {
                    if (!p.HasExited)
                    {
                        p.CloseMainWindow();
                        if (!p.WaitForExit(1500))
                            p.Kill();
                    }
                }
                catch { }
            }
            ticker.Stop();
            File.AppendAllText(log, "done\r\n");
        }
        Close();
    }
}
