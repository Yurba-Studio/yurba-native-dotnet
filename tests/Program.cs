using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Yurba.Native;

static class Program
{
    static int passed;
    static int total;

    static void Check(string name, bool ok, string detail = "")
    {
        total++;
        if (ok) passed++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (ok || detail.Length == 0 ? "" : " | " + detail));
    }

    sealed class Note
    {
        public string Title = "заметка";
        public int Words { get; set; } = 3;
    }

    const string Page = @"<!doctype html><title>test</title><script>
(async () => {
  const n = yurba.native;
  let failed = '';
  try { await n.fail(); } catch (e) { failed = e.message; }
  let missing = '';
  try { await n.no.such(); } catch (e) { missing = e.message; }
  const bytes = await n.echo.bytes(new Uint8Array([1, 2, 3]));
  yurba.send('done', {
    add: await n.math.add(2, 3),
    note: await n.notes.get(),
    upper: await n.slow.upper('привет 😀'),
    window: await n.which.window(),
    nothing: typeof await n.nothing(),
    failed, missing,
    bytes: bytes instanceof Uint8Array ? Array.from(bytes) : String(bytes),
  });
})();
yurba.on('ping', (d) => yurba.send('pong', d));
</script>";

    [STAThread]
    static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;

        string ui = Path.Combine(Path.GetTempPath(), "yurba-native-csharp-test-ui");
        Directory.CreateDirectory(ui);
        File.WriteAllText(Path.Combine(ui, "index.html"), Page, new UTF8Encoding(false));

        int appThread = Thread.CurrentThread.ManagedThreadId;
        int asyncThread = -1;
        int posted = -1;
        Json done = Json.Undefined;
        Json pong = Json.Undefined;
        Window doneFrom = null;
        string dataDir;

        using (var app = new App(new AppOptions { Name = "YurbaNative C# test", Id = "YurbaNativeCSharpTest", Network = false, UiDir = ui }))
        {
            Check("the api version", NativeApi.yn_api_version() == NativeApi.ApiVersion);
            Check("the app starts as the primary copy", app.Primary);

            dataDir = app.DataDir;
            Check("the data folder", dataDir.EndsWith("YurbaNativeCSharpTest", StringComparison.OrdinalIgnoreCase), dataDir);

            app.Expose("math.add", a => a[0].AsNumber() + a[1].AsNumber());
            app.Expose("notes.get", a => new Note());
            app.Expose("slow.upper", async a =>
            {
                await Task.Delay(50);
                asyncThread = Thread.CurrentThread.ManagedThreadId;
                return (object)a[0].AsString().ToUpperInvariant();
            });
            app.Expose("which.window", (a, w) => w.Id);
            app.Expose("echo.bytes", a =>
            {
                byte[] b = a[0].AsBytes();
                Array.Reverse(b);
                return b;
            });
            app.Expose("fail", a => { throw new InvalidOperationException("нет файла"); });
            app.Expose("nothing", a => { });

            Window window = app.Open(new WindowOptions { Show = false, Width = 400, Height = 300 });
            Check("a window opens", window.Id != 0 && window.Hwnd != IntPtr.Zero, window.Id.ToString());

            app.MessageReceived += (w, type, data) =>
            {
                if (type == "done")
                {
                    done = data;
                    doneFrom = w;
                    w.Send("ping", new { score = 7, word = "ж" });
                }
                else if (type == "pong")
                {
                    pong = data;
                    app.Quit(0);
                }
            };

            // from another thread: Post runs on the app's thread once the loop runs
            var postedFromThread = new ManualResetEventSlim();
            var watchdog = new Thread(() =>
            {
                app.Post(() => posted = Thread.CurrentThread.ManagedThreadId);
                postedFromThread.Set();
                Thread.Sleep(20000);
                try { app.Post(() => app.Quit(2)); } catch (ObjectDisposedException) { }
            }) { IsBackground = true };
            watchdog.Start();
            postedFromThread.Wait();

            int code = app.Run();

            Check("the loop ends with Quit(0)", code == 0, code.ToString());
            Check("Post from another thread runs on the app's thread", posted == appThread, posted + " vs " + appThread);
            Check("a C# function", done["add"].AsNumber() == 5, done.ToString());
            Check("a C# object as JSON", done["note"]["Title"].AsString() == "заметка" && done["note"]["Words"].AsInt() == 3, done["note"].ToString());
            Check("an async C# function, UTF-8", done["upper"].AsString() == "ПРИВЕТ 😀" && asyncThread != -1, done["upper"].ToString());
            Check("the calling window", done["window"].AsInt() == window.Id && doneFrom == window, done["window"].ToString());
            Check("a void function gives undefined", done["nothing"].AsString() == "undefined", done["nothing"].ToString());
            Check("an exception rejects", done["failed"].AsString() == "нет файла", done["failed"].ToString());
            Check("an unknown function rejects", done["missing"].AsString().Length > 0, done["missing"].ToString());
            Check("bytes both ways", done["bytes"].ToString() == "[3,2,1]", done["bytes"].ToString());
            Check("Window.Send with a .NET object", pong["score"].AsInt() == 7 && pong["word"].AsString() == "ж", pong.ToString());
        }

        try { Directory.Delete(dataDir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }

        try
        {
            string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YurbaNativeCSharpTest");
            if (Directory.Exists(cache)) Directory.Delete(cache, true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        Directory.Delete(ui, true);

        Console.WriteLine("passed " + passed + " of " + total);
        return passed == total ? 0 : 1;
    }
}
