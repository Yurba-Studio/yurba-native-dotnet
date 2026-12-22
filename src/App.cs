using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Yurba.Native
{
    public enum Backdrop
    {
        None,
        Mica,           // Windows 11
        Acrylic,        // Windows 11
        Transparent,    // frameless windows only
    }

    public enum TitleTheme
    {
        System,
        Light,
        Dark,
    }

    public sealed class AppOptions
    {
        public string Name = "YurbaNative app";
        // the data folder name and the single-instance key; null: Name
        public string Id;
        // a second copy hands its command line to the first and gets Primary == false
        public bool SingleInstance;
        public bool QuitOnLastWindowClosed = true;
        public bool Jit = true;
        // false: pages get only the app's files
        public bool Network = true;
        // false: only the functions from Expose, no fs, dialog, window... modules
        public bool Builtins = true;
        // the pages' folder; null: the exe's resource, then a ui folder next to the exe
        public string UiDir;
        // reload on save, F5, F12 for developer tools
        public bool Dev;
        // other origins whose pages may call native functions, such as a dev server
        public string[] TrustedOrigins;

        internal string ToJson()
        {
            var o = new Dictionary<string, object>
            {
                { "name", Name },
                { "single_instance", SingleInstance },
                { "quit_on_last_window_closed", QuitOnLastWindowClosed },
                { "jit", Jit },
                { "network", Network },
                { "builtins", Builtins },
                { "dev", Dev },
            };

            if (!string.IsNullOrEmpty(Id)) o["id"] = Id;
            if (!string.IsNullOrEmpty(UiDir)) o["ui_dir"] = UiDir;
            if (TrustedOrigins != null) o["trusted_origins"] = TrustedOrigins;

            return Json.Serialize(o);
        }
    }

    public sealed class WindowOptions
    {
        // null: the page's <title>
        public string Title;
        // relative to https://app.localhost/, or a full URL
        public string Url = "index.html";
        // CSS pixels, scaled to the monitor's DPI
        public int Width = 1024;
        public int Height = 720;
        public int MinWidth = 200;
        public int MinHeight = 120;
        // screen pixels; null: centered on the cursor's monitor
        public int? X;
        public int? Y;
        public bool Resizable = true;
        // false: the page draws its own title bar with app-region: drag
        public bool Frame = true;
        public Backdrop Backdrop = Backdrop.None;
        public TitleTheme Theme = TitleTheme.System;
        // shown once the first page is drawn
        public bool Show = true;
        public bool Maximized;
        public bool AlwaysOnTop;
        public bool Taskbar = true;

        internal string ToJson()
        {
            var o = new Dictionary<string, object>
            {
                { "url", Url ?? "index.html" },
                { "width", Width },
                { "height", Height },
                { "minWidth", MinWidth },
                { "minHeight", MinHeight },
                { "resizable", Resizable },
                { "frame", Frame },
                { "backdrop", Backdrop.ToString().ToLowerInvariant() },
                { "theme", Theme.ToString().ToLowerInvariant() },
                { "show", Show },
                { "maximized", Maximized },
                { "alwaysOnTop", AlwaysOnTop },
                { "taskbar", Taskbar },
            };

            if (Title != null) o["title"] = Title;
            if (X.HasValue && Y.HasValue)
            {
                o["x"] = X.Value;
                o["y"] = Y.Value;
            }

            return Json.Serialize(o);
        }
    }

    public sealed class Window
    {
        readonly App app;
        public int Id { get; }

        internal Window(App app, int id)
        {
            this.app = app;
            Id = id;
        }

        // the HWND; IntPtr.Zero once the window is closed
        public IntPtr Hwnd => app.Alive ? NativeApi.yn_window_hwnd(app.Handle, Id) : IntPtr.Zero;

        // yurba.on(type, fn) in this window's page gets data (see Json.Serialize)
        public void Send(string type, object data = null) =>
            NativeApi.yn_window_send(app.Live(), Id, NativeApi.Utf8(type), NativeApi.Utf8(data == null ? null : Json.Serialize(data)));
        public void Eval(string script) => NativeApi.yn_window_eval(app.Live(), Id, NativeApi.Utf8(script));
        public void Load(string url) => NativeApi.yn_window_load(app.Live(), Id, NativeApi.Utf8(url));
        public void Close() => NativeApi.yn_window_close(app.Live(), Id);
    }

    // Create, open windows and Run on one thread (the app's thread), where events and C# functions run.
    // Post, and the answers of async functions, may come from any thread.
    public sealed class App : IDisposable
    {
        IntPtr handle;
        GCHandle self;
        readonly Dictionary<int, Window> windows = new Dictionary<int, Window>();
        readonly Dictionary<string, GCHandle> functions = new Dictionary<string, GCHandle>();

        // yurba.send(type, data) from a window's page
        public event Action<Window, string, Json> MessageReceived;

        public App(AppOptions options = null)
        {
            if (NativeApi.yn_api_version() != NativeApi.ApiVersion)
                throw new InvalidOperationException("YurbaNative: yurba-native.dll is of another version than this library");

            handle = NativeApi.yn_app_create(NativeApi.Utf8((options ?? new AppOptions()).ToJson()));
            if (handle == IntPtr.Zero) throw new InvalidOperationException("YurbaNative: the app couldn't start (Direct2D or the script engine)");

            self = GCHandle.Alloc(this, GCHandleType.Weak);
            NativeApi.yn_on_message(handle, MessageThunk, GCHandle.ToIntPtr(self));
        }

        // false in a second copy of a single-instance app, which should exit
        public bool Primary => NativeApi.yn_app_primary(Live()) != 0;

        // %APPDATA%\<id>
        public string DataDir => NativeApi.FromUtf8(NativeApi.yn_app_data_dir(Live()));

        public Window Open(WindowOptions options = null)
        {
            int id = NativeApi.yn_window_open(Live(), NativeApi.Utf8((options ?? new WindowOptions()).ToJson()));
            if (id == 0) throw new InvalidOperationException("YurbaNative: the window couldn't be opened");

            return WindowOf(id);
        }

        // runs the message loop until the last window closes or Quit; returns the exit code
        public int Run() => NativeApi.yn_app_run(Live());
        public void Quit(int code = 0) => NativeApi.yn_app_quit(Live(), code);

        // yurba.on(type, fn) in every window's page
        public void Emit(string type, object data = null) =>
            NativeApi.yn_app_emit(Live(), NativeApi.Utf8(type), NativeApi.Utf8(data == null ? null : Json.Serialize(data)));

        // runs fn on the app's thread; from any thread
        public void Post(Action fn)
        {
            if (fn == null) return;

            var app = Live();
            var h = GCHandle.Alloc(fn);
            NativeApi.yn_app_post(app, TaskThunk, GCHandle.ToIntPtr(h));
        }

        // yurba.native.<name>(...) in a page; returns a promise.
        // The result is serialized with Json.Serialize; a returned Task is awaited; an exception rejects the promise
        // with its message. args is the array of the call's arguments (Uint8Array arrives as {"$bytes"}: AsBytes()).
        public void Expose(string name, Func<Json, object> handler) =>
            Add(name, handler == null ? null : new Func<Json, Window, object>((a, w) => handler(a)));
        public void Expose(string name, Func<Json, Window, object> handler) => Add(name, handler);
        public void Expose(string name, Action<Json> handler) =>
            Add(name, handler == null ? null : new Func<Json, Window, object>((a, w) => { handler(a); return Json.Undefined; }));
        public void Expose(string name, Func<Json, Task> handler) =>
            Add(name, handler == null ? null : new Func<Json, Window, object>((a, w) => handler(a)));
        public void Expose(string name, Func<Json, Task<object>> handler) =>
            Add(name, handler == null ? null : new Func<Json, Window, object>((a, w) => handler(a)));

        // "fs.*" removes a module, built-in or not
        public void Unexpose(string name)
        {
            NativeApi.yn_expose(Live(), NativeApi.Utf8(name), null, IntPtr.Zero);

            lock (functions)
            {
                var gone = new List<string>();
                foreach (string k in functions.Keys)
                    if (k == name || (name.EndsWith(".*", StringComparison.Ordinal) && k.StartsWith(name.Substring(0, name.Length - 1), StringComparison.Ordinal)))
                        gone.Add(k);

                foreach (string k in gone)
                {
                    functions[k].Free();
                    functions.Remove(k);
                }
            }
        }

        void Add(string name, Func<Json, Window, object> handler)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("a function needs a name", nameof(name));
            if (handler == null)
            {
                Unexpose(name);
                return;
            }

            var h = GCHandle.Alloc(new Function(this, handler));

            lock (functions)
            {
                GCHandle old;
                if (functions.TryGetValue(name, out old)) old.Free();
                functions[name] = h;
            }

            NativeApi.yn_expose(Live(), NativeApi.Utf8(name), CallThunk, GCHandle.ToIntPtr(h));
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero)
            {
                NativeApi.yn_app_destroy(handle);
                handle = IntPtr.Zero;
            }

            lock (functions)
            {
                foreach (var h in functions.Values) h.Free();
                functions.Clear();
            }

            if (self.IsAllocated) self.Free();
        }

        sealed class Function
        {
            public readonly App App;
            public readonly Func<Json, Window, object> Handler;
            public Function(App app, Func<Json, Window, object> handler)
            {
                App = app;
                Handler = handler;
            }
        }

        // static, so the DLL's pointers to them stay valid
        static readonly NativeApi.Handler CallThunk = OnCall;
        static readonly NativeApi.TaskCallback TaskThunk = OnTask;
        static readonly NativeApi.MessageHandler MessageThunk = OnMessage;

        internal IntPtr Handle => handle;
        internal bool Alive => handle != IntPtr.Zero;

        internal IntPtr Live()
        {
            if (handle == IntPtr.Zero) throw new ObjectDisposedException("Yurba.Native.App");
            return handle;
        }

        Window WindowOf(int id)
        {
            lock (windows)
            {
                Window w;
                if (!windows.TryGetValue(id, out w)) windows[id] = w = new Window(this, id);
                return w;
            }
        }

        static void OnCall(IntPtr call, IntPtr argsJson, IntPtr user)
        {
            object result;
            try
            {
                var f = (Function)GCHandle.FromIntPtr(user).Target;
                Json args = Json.Parse(NativeApi.FromUtf8(argsJson));
                result = f.Handler(args.Kind == JsonKind.Array ? args : Json.Parse("[]"), f.App.WindowOf(NativeApi.yn_call_window(call)));
            }
            catch (Exception e)
            {
                Reject(call, e);
                return;
            }

            var task = result as Task;
            if (task == null)
            {
                Resolve(call, result);
                return;
            }

            task.ContinueWith(t =>
            {
                if (t.IsFaulted) Reject(call, t.Exception);
                else if (t.IsCanceled) NativeApi.yn_call_reject(call, NativeApi.Utf8("cancelled"));
                else Resolve(call, ResultOf(t));
            }, TaskContinuationOptions.ExecuteSynchronously);
        }

        static void Resolve(IntPtr call, object result)
        {
            string json;
            try { json = result is Json j && j.IsUndefined ? null : Json.Serialize(result); }
            catch (Exception e)
            {
                Reject(call, e);
                return;
            }

            NativeApi.yn_call_resolve(call, NativeApi.Utf8(json));
        }

        static void Reject(IntPtr call, Exception e)
        {
            while (e is AggregateException a && a.InnerExceptions.Count == 1) e = a.InnerExceptions[0];

            NativeApi.yn_call_reject(call, NativeApi.Utf8(e.Message));
        }

        // a Task<T>'s result; Json.Undefined for a plain Task, including async methods' Task<VoidTaskResult>
        static object ResultOf(Task t)
        {
            for (Type type = t.GetType(); type != null && type != typeof(Task); type = type.BaseType)
            {
                if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(Task<>)) continue;
                if (type.GetGenericArguments()[0].Name == "VoidTaskResult") break;
                return type.GetProperty("Result").GetValue(t, null);
            }
            return Json.Undefined;
        }

        static void OnTask(IntPtr user)
        {
            var h = GCHandle.FromIntPtr(user);
            var fn = (Action)h.Target;
            h.Free();

            fn();
        }

        static void OnMessage(int windowId, IntPtr type, IntPtr dataJson, IntPtr user)
        {
            var app = GCHandle.FromIntPtr(user).Target as App;
            if (app == null || app.MessageReceived == null) return;

            string data = NativeApi.FromUtf8(dataJson);

            Json value;
            try { value = Json.Parse(data); }
            catch (FormatException) { value = Json.Of(data); }

            app.MessageReceived(app.WindowOf(windowId), NativeApi.FromUtf8(type), value);
        }
    }
}
