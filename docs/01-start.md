# Getting started

## A whole application

A frameless Mica window whose page calls two C# functions, one of them async, and sends a message that the program
prints. A second launch hands its arguments to the running copy.

```csharp
using System;
using System.IO;
using Yurba.Native;

static class Program
{
    [STAThread]
    static int Main()
    {
        using var app = new App(new AppOptions { Name = "Notes", SingleInstance = true });
        if (!app.Primary) return 0;              // a second copy handed its arguments to the first

        app.Expose("math.add", args => args[0].AsNumber() + args[1].AsNumber());
        app.Expose("notes.save", async args =>
        {
            await File.WriteAllTextAsync(args[0].AsString(), args[1].AsString());
            return true;
        });
        app.MessageReceived += (window, type, data) => Console.WriteLine(type + " " + data);

        app.Open(new WindowOptions { Title = "Notes", Frame = false, Backdrop = Backdrop.Mica });
        return app.Run();                        // until the last window closes or Quit
    }
}
```

The pages come from `ui\` next to the exe (or `AppOptions.UiDir`):

```js
// ui/app.js, loaded by ui/index.html
const sum = await yurba.native.math.add(2, 3);
await yurba.native.notes.save('today.md', '# Today');
yurba.send('opened', { at: Date.now() });
```

## The main pieces

- `App` starts the engine in `yurba-native.dll`, owns the windows and runs the message loop on the thread that made it,
  which must be STA (`[STAThread]`).
- `Expose(name, fn)` makes a C# function callable from pages as `yurba.native.<name>()`; its result or its `Task`'s
  result is the promise's value.
- `Open(WindowOptions)` opens a window with one page, loaded from `https://app.localhost/`.
- `MessageReceived` gets `yurba.send(type, data)` from the pages.
- YurbaNative's built-in modules and events work in the pages
  ([YurbaNative's API](https://github.com/Yurba-Studio/yurba-native/blob/main/docs/03-api.md#built-in-modules)); `AppOptions.Builtins = false` turns the
  modules off.

Next: [Building](02-building.md), then the [API](03-api.md).
