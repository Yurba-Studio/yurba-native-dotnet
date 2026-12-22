# Building

YurbaNative.NET is built with the .NET SDK. It calls the native `yurba-native.dll` from a YurbaNative build:

| Project | What it has |
| --- | --- |
| `src/Yurba.Native.csproj` | The library `Yurba.Native.dll`: netstandard2.1, C# 9, warnings as errors; the NuGet package `Yurba.Native` |
| `tests/Yurba.Native.Tests.csproj` | The checks, a console program (`net10.0`, x64) ([Testing](05-testing.md)) |

## Requirements

| Name | Version | Where |
| --- | --- | --- |
| .NET SDK | 10+ (the tests target `net10.0`) | https://dotnet.microsoft.com/download |
| `yurba-native.dll` | YurbaNative's `yurba-native-dll` target, `x64-release` preset (Windows x64) | [YurbaNative: Building](https://github.com/Yurba-Studio/yurba-native/blob/main/docs/02-building.md) |

## Building from source

Build YurbaNative's `x64-release` preset first; it writes `dist\x64-release\yurba-native.dll` with the CRT DLLs
(`vcruntime140*.dll`, `msvcp140*.dll`) next to it. The projects here take them from
`..\YurbaNative\dist\x64-release`; pass `-p:YurbaNativeDist=<folder>\` (with the trailing backslash) for another place.

```
cd src
dotnet build -c Release
cd ..\tests
dotnet run -c Release
```

`dotnet run` in `tests` builds `src` as well and copies `yurba-native.dll` and the CRT DLLs next to the test program.

## Using it in a program

Reference `src/Yurba.Native.csproj` or the `Yurba.Native` package. The program runs on Windows x64 with
`yurba-native.dll`, `yurba-native.snapshot.bin` (a faster first start) and the CRT DLLs next to it (the package brings
them). `App` checks the DLL's `yn_api_version`
against the version the library was written for. For WebGL in the pages, ship ANGLE's `libEGL.dll` and
`libGLESv2.dll` next to `yurba-native.dll`.

## The NuGet package

```
cd src
dotnet pack -c Release -o <folder>
```

[`dotnet pack`](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-pack) makes `Yurba.Native.<version>.nupkg`
with `lib/netstandard2.1/Yurba.Native.dll` and, from the same `YurbaNativeDist` folder, `yurba-native.dll` (when it was
found), `yurba-native.snapshot.bin` and the CRT DLLs it is built against in `runtimes/win-x64/native`. The version is `<Version>` in
`src/Yurba.Native.csproj`.

Next: [API](03-api.md).
