# Architecture

## The pieces

```mermaid
flowchart LR
    A["C# program"] --> B["App, Window, Json"] --> C["NativeApi (P/Invoke)"] --> D["yurba-native.dll (YurbaNative's C API)"] --> E["the engine"]
```

`App` holds a `yn_app*`; a `Window` is the app and a window id. Everything the pages and the windows do happens in
`yurba-native.dll`; the library turns its JSON strings into `Json` values and .NET objects.

## Source layout

| File | What |
| --- | --- |
| `src/App.cs` | `AppOptions`, `WindowOptions`, `App`, `Window` |
| `src/Json.cs` | `Json` and `Json.Serialize` |
| `src/NativeApi.cs` | The [P/Invoke](https://learn.microsoft.com/en-us/dotnet/standard/native-interop/pinvoke) declarations of `yurba/native/c.h` |
| `tests/Program.cs` | The checks ([Testing](05-testing.md)) |

## Calls and callbacks

`App` registers one static callback for all C# functions (`yn_expose`) and finds the function by a
[`GCHandle`](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.gchandle) passed as the
callback's user pointer; exposing a name again frees the old handle. Messages come through `yn_on_message`, with a
weak handle to the `App`, and `Post` through `yn_app_post`, with a handle to the delegate that is freed after it runs.
The static callbacks keep the function pointers given to the DLL valid for the life of the process.

A function's result goes back with `yn_call_resolve`; an exception or a faulted or cancelled `Task` goes back with
`yn_call_reject`. A `Task` is answered when it completes, from whatever thread that is: the C API allows it.

Next: [Testing](05-testing.md).
