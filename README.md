# YurbaNative.NET

The C# API of YurbaNative: Windows desktop applications in HTML, CSS and JavaScript with the program's logic in C#

[Documentation](docs/index.md) ⋅ [Getting started](docs/01-start.md) ⋅ [Building](docs/02-building.md) ⋅ [API](docs/03-api.md)

```csharp
using var app = new App(new AppOptions { Name = "Notes" });
app.Expose("math.add", args => args[0].AsNumber() + args[1].AsNumber());   // yurba.native.math.add(2, 3) in a page
app.Open(new WindowOptions { Title = "Notes", Frame = false, Backdrop = Backdrop.Mica });
app.Run();                                     // in an [STAThread] Main, until the last window closes
```

## What it has

- **`App` and `Window`**: YurbaNative's application and windows over `yurba-native.dll` (its C API): one process,
  native windows (frameless, Mica, acrylic), pages served from `https://app.localhost/`, single instance.
- **C# functions for pages**: `Expose` makes a delegate callable as `yurba.native.<name>()`, returning a promise;
  synchronous, `void`, async (`Task`, `Task<object>`), with the calling window, bytes both ways; exceptions reject the
  promise.
- **`Json`**: an immutable JSON value for arguments, and `Json.Serialize` for .NET objects, dictionaries, enumerables
  and `byte[]`.
- **Messages and events**: `MessageReceived` for `yurba.send` from pages, `Emit` and `Window.Send` for `yurba.on`,
  `Post` to reach the app's thread from others.
- **`NativeApi`**: every function of the C API, for what `App` doesn't cover.
- **A NuGet package**, `Yurba.Native`, with `yurba-native.dll` and the CRT DLLs it needs.

The library is netstandard2.1 (.NET Core 3.0+, .NET 5+) on Windows x64. YurbaNative's built-in modules (`fs`,
`dialog`, `window`, `tray`, `menu`, `notification`, `print`...) work in the pages as well.

## Build and test

```
cd src
dotnet build -c Release
cd ..\tests
dotnet run -c Release
```
