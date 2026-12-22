# Testing

Build YurbaNative's `yurba-native-dll` first (see [Building](02-building.md)), then run:

```
cd tests
dotnet run -c Release
```

The program writes a page into a temporary folder, opens a hidden window with it, and checks, on the real DLL:

- the API version, the primary copy, the data folder, a window that opens;
- C# functions: synchronous, returning objects, async with UTF-8 text, with the calling window, void, throwing,
  unknown, bytes both ways;
- `Window.Send` with a .NET object answered by the page;
- `Post` from another thread running on the app's thread, and `Quit` ending `Run` with its code.

A watchdog quits after 20 seconds if the page never answers. The test deletes its data folders and the page at the
end. It prints `PASS`/`FAIL` per check and `passed N of M`, and exits with 0 when all passed, 1 otherwise.
