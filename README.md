# PaxCue 0.2.1 · Windows preview

PaxCue is a Windows x64 presentation desk for rehearsing a service, arranging slides and keeping the operator, audience and stage views distinct. **Use it for evaluation with fictional material.** Physical venue operation, device compatibility and a full service have not been certified.

## Try the preview

StageChart reads chord charts from PDFs with selectable text. Check section breaks and chord alignment before changing key or capo. Import PDF pages separately to preserve page appearance. Scans have no automatic chord recognition.

Full builds also need the [Microsoft Visual C++ v14 Redistributable for x64](https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist) version 14.44.35207 or newer. Read the [binary conditions](NOTICES.txt) before obtaining or using a prebuilt package. Follow [Quick start](QUICK%20START.txt). Use a new, writable folder, a standard account and the latest supported [Microsoft .NET 10 Desktop Runtime for x64](https://dotnet.microsoft.com/download/dotnet/10.0). The Windows package is unsigned. Check the release checksum. Respect SmartScreen and organization policy. Do not weaken Windows protection to run it.

1. Open `Launch PaxCue.cmd`. Leave Audience and Stage outputs off.
2. Choose the fictional rehearsal under Service order. Toggle **Arrange** above the grid.
3. Drag a group from the upper row between two visits. Move a visit along the lower row, or remove it with the X. The original slides stay in the library. Duplicate a named order before editing if you want to retain it.
4. Take a slide from the grid. Changing the arrangement holds the current audience frame. The Next pane follows the draft. If you remove the live visit, the operator gets a warning. Take the next cue deliberately.
5. Save a copy using **File → Save workspace as**. Reopen it and check the selected arrangement.

## Build from source

The [PaxCue desktop project](PaxCue/PaxCue.csproj) uses [Studio.Core](Studio.Core) for workspace and production logic. Existing workspace formats, clipboard identifiers and control connections retain their original identifiers.

Use Windows 11 x64, PowerShell 7.2 or newer, the x64 .NET SDK specified in `global.json` (10.0.405 or compatible latest patch), the Windows desktop targeting packs and the x64 Desktop Runtime. The launcher uses the copy of dotnet in Program Files and Windows PowerShell 5.1. Keep the checkout on a local drive. Use a **fresh** checkout for each build.

For the managed desk and a disposable rehearsal, run from this folder.

```powershell
./Build-Preview.ps1 -ManagedOnly
./Test-Preview.ps1 -ManagedOnly
```

The managed check uses the command launcher. It covers arrangement editing, save, blackout, restart and recovery. Test evidence and a runnable copy appear below `out`. For the managed desk alone, use `dotnet .\out\publish\PaxCue.dll`. It lacks the native PDF page renderer, camera, encoder and audio helpers. The managed build restores from installed SDK packs with an empty local source.

For a full build in a different clean checkout, use appropriately licensed Visual Studio 2022 C++ tools (MSVC v143, x64), Windows SDK 10.0.26100 with C++/WinRT and the Visual Studio installer discovery utility. Review [notices](NOTICES.txt) before distributing any binaries.

```powershell
./Build-Preview.ps1
Expand-Archive -LiteralPath '.\out\PaxCue-v0.2.1-Preview-win-x64.zip' -DestinationPath '.\out\rehearsal'
./Test-Preview.ps1 -PackageRoot '.\out\rehearsal\PaxCue v0.2.1 Preview'
```

The full checks add PDF page import. Append `-Media` to the test command for generated silence and color bars, using Python 3. Test only a disposable extraction. The optional chart development tests require additional local synthetic PDFs. They are excluded from this source archive.

## Scope and privacy

See [release notes](RELEASE%20NOTES.txt) for limitations and [accessibility](ACCESSIBILITY.md) for keyboard operation. The app keeps working files beside the application. Service files, backups and recordings can contain identifying information. Leave network control, integrations, capture, streaming, device automation and external outputs off during evaluation. Use only trusted files you may use. See [security reporting](SECURITY.md), [contributing](CONTRIBUTING.md) and [third-party notices](NOTICES.txt).

Original code is available under the [MIT license](LICENSE). The project name and visual identity are separate from that grant. No third-party content collection or vendor runtime is supplied as source.
