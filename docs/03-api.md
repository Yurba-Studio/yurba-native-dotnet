# API

Everything is in `namespace Yurba.Native`. Pages use the same `yurba.native`, `yurba.send` and `yurba.on` as in
YurbaNative ([YurbaNative's API](https://github.com/Yurba-Studio/yurba-native/blob/main/docs/03-api.md)).

## `App`

```csharp
var app = new App(new AppOptions
{
    Name = "Notes",                 // display name
    Id = null,                      // data folder name and single-instance key; null: Name
    SingleInstance = true,          // a second copy hands its command line to the first
    QuitOnLastWindowClosed = true,
    Jit = true,
    Network = true,                 // false: pages get only the app's files
    Builtins = true,                // false: only the functions from Expose
    UiDir = null,                   // the pages' folder; null: the exe's packed UI, then ui\ next to the exe
    Dev = false,                    // reload on save, F5, F12 for developer tools
    TrustedOrigins = null,          // other origins whose pages may call native functions (a dev server)
});
```

These are the options the C API passes on; YurbaNative's `devtools`, `toasts`, `aumid` and crash report options keep
their defaults.

| Member | What it does |
| --- | --- |
| `Primary` | False in a second copy of a single-instance app, which should exit. |
| `DataDir` | `%APPDATA%\<id>`. |
| `Open(WindowOptions)` | Opens a window and returns it. |
| `Run()` | Runs the message loop until the last window closes or `Quit`; returns the exit code. |
| `Quit(code)` | Ends `Run`. |
| `Emit(type, object data)` | Reaches `yurba.on(type, fn)` in every window's page. |
| `Post(Action)` | Runs code on the app's thread; from any thread. |
| `Expose`, `Unexpose` | [C# functions for pages](#c-functions-for-pages). |
| `MessageReceived(Window, string type, Json data)` | `yurba.send(type, data)` from a page. |
| `Dispose()` | Destroys the app and its windows. |

The constructor throws `InvalidOperationException` if the engine can't start or `yurba-native.dll` is of another API
version than the library. A second copy of a single-instance app gets `Primary == false` instead. Members of a disposed
app throw `ObjectDisposedException`.

`MessageReceived` hears the windows opened with `Open`; a window a page opens with `yurba.native.app.openWindow()`
doesn't reach it. A message whose data isn't JSON arrives as a JSON string.

## `Window`

```csharp
Window w = app.Open(new WindowOptions
{
    Title = null,                   // null: the page's <title>
    Url = "index.html",             // relative to https://app.localhost/, or a full URL
    Width = 1024, Height = 720,     // CSS pixels, scaled to the monitor's DPI
    MinWidth = 200, MinHeight = 120,
    X = null, Y = null,             // screen pixels; null: centered on the cursor's monitor
    Resizable = true,
    Frame = true,                   // false: the page draws the title bar (CSS app-region: drag)
    Backdrop = Backdrop.None,       // Mica, Acrylic (Windows 11), Transparent (frameless only)
    Theme = TitleTheme.System,
    Show = true,                    // shown once the first page is drawn
    Maximized = false, AlwaysOnTop = false, Taskbar = true,
});
w.Send("state", new { saved = true });   // yurba.on('state', ...) in this window
w.Eval("location.reload()");
w.Load("settings.html");
IntPtr hwnd = w.Hwnd;
w.Close();
```

`Window.Id` identifies the window; the same `Window` object comes back in events and calls from it. `X` and `Y` count
only when both are set. `Open` throws `InvalidOperationException` if the window couldn't be opened. `Hwnd` is
`IntPtr.Zero` once the window is closed or the app is disposed. `Send` takes any .NET value that `Json.Serialize` writes.

## C# functions for pages

```csharp
app.Expose("math.add", args => args[0].AsNumber() + args[1].AsNumber());
app.Expose("notes.list", args => store.Notes);                       // objects become JSON
app.Expose("log", args => Console.WriteLine(args[0].AsString()));     // void: the page gets undefined
app.Expose("notes.save", async args => { await store.SaveAsync(args[0].AsString()); return true; });
app.Expose("export", async args => { await ExportAsync(); });         // async without a result
app.Expose("whoami", (args, window) => window.Id);                    // with the calling window
app.Expose("image.flip", args => Flip(args[0].AsBytes()));            // Uint8Array in, byte[] out
app.Unexpose("fs.*");                                                 // also removes built-in modules
```

```js
const sum = await yurba.native.math.add(2, 3);
```

- `args` is the JSON array of the call's arguments.
- The result is written with `Json.Serialize`. A returned `Task` is awaited; its answer may come from any thread.
- An exception rejects the page's promise with the exception's message; a cancelled task rejects it with
  `"cancelled"`.
- Calls are accepted only from the app's own pages (`https://app.localhost`) and `TrustedOrigins`.
- Exposing a name again replaces the function; a `null` handler removes it, like `Unexpose`.

## `Json`

`Json` is an immutable JSON value; a missing index or key gives `Json.Undefined`, so `args[0]["name"].AsString()` never
throws.

| Member | What it does |
| --- | --- |
| `Kind`, `IsUndefined`, `IsNull`, `IsBytes` | The kind of value; `IsNull` is true for null and undefined. |
| `Count`, `Keys`, `Has(key)`, `[index]`, `[key]` | Arrays and objects; a `Json` enumerates array items or object values. |
| `AsString`, `AsNumber`, `AsInt`, `AsLong`, `AsBool` | The value, or the fallback given (default: null, 0, false). |
| `AsBytes()` | `{"$bytes": base64}` from a page's `Uint8Array` or `ArrayBuffer`, or an array of numbers. |
| `ToString()` | JSON text; undefined writes as null. |
| `Json.Undefined`, `Json.Null`, `Json.Of(...)` | Values; `Of` takes `bool`, `double` and `string`. |
| `Json.Parse(text)` | An empty string is `Undefined`; invalid JSON throws `FormatException`. |
| `Json.From(object)`, `Json.Serialize(object)` | A .NET value as `Json` or as JSON text. |

`Json.Serialize(object)` writes `null`, `bool`, numbers, strings, chars, enums (as numbers), `DateTime` (ISO 8601),
`Json`, `byte[]` (as `{"$bytes": base64}`, a `Uint8Array` in the page), dictionaries (keys as strings), other
enumerables (as arrays), and other objects by their public fields and properties. NaN and infinities become null.

## Threads

Create the app, open windows and call `Run` on one thread: the app's thread. Mark `Main` with
[`[STAThread]`](https://learn.microsoft.com/en-us/dotnet/api/system.stathreadattribute): drag and drop from Explorer
and UI Automation (screen readers) need a single-threaded COM apartment. Events and C# functions run on the app's
thread, inside the message loop. From other threads only `Post` and the answers of async functions (their
continuations may run on the thread pool) are allowed. Use `Post` to touch windows from a background task:

```csharp
Task.Run(() =>
{
    var data = LoadBig();
    app.Post(() => window.Send("loaded", data));
});
```

## `NativeApi`

`NativeApi` declares every function of `yurba/native/c.h`
([YurbaNative's C API](https://github.com/Yurba-Studio/yurba-native/blob/main/docs/03-api.md#c-api)), with strings passed as UTF-8. It is public, for what
`App` doesn't cover; `NativeApi.ApiVersion` is the API version the library was written for (1).

Next: [Architecture](04-architecture.md).
