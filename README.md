# PaxCue 0.2.2 · Windows preview

PaxCue is a Windows x64 presentation desk for rehearsing a service, arranging slides and keeping the operator, audience and stage views distinct. **Use it for evaluation with fictional material.** Physical venue operation, device compatibility and a full service have not been certified.

**[Download PaxCue 0.2.2 Windows preview](https://github.com/Noonamous/PaxCue/releases/download/v0.2.2-preview/PaxCue-v0.2.2-Preview-win-x64.zip).** Extract the ZIP into its own writable folder. See [release notes and checksums](https://github.com/Noonamous/PaxCue/releases/tag/v0.2.2-preview).

## First launch

Choose **Get started** or **Skip setup**. You can reopen the guide from **Help > PaxCue setup**. Startup and rehearsal choices are local to this portable folder. Saved shows keep their own screen profiles. Testing an assigned extended display deliberately shows only a calibration pattern for five seconds. Use the local stage preview if there is no second screen.

## Moving from ProPresenter

Use **Import from ProPresenter** on first launch or **File > Import > From ProPresenter** later. Start from an exported copy. Select files or scan a local folder with subfolders. Review the results before adding anything. Existing titles stay separate. Use Undo for the batch and save your new workspace under a new name.

* Supported inputs include .pro, .proBundle, .proPlaylist and supported legacy ProPresenter 4–6 files. Use exported playlists with media for the most complete transfer. Bundled assets are extracted locally. Loose media links are optional and depend on their source folder. Check any filename matches.
* Verify order, missing media, chord positions, timings and actions. Some effects and automation need rebuilding. Standalone themes, stage layouts, account data, licensed collections and device or network settings do not migrate. Keep your originals.
* Scan in batches of up to 1,000 documents, 128 MB of unbundled documents and 5,000 loose media files. Per-format limits still apply. Choose a local subfolder instead of a whole drive. Offline items and filesystem links are skipped.

## Try the preview

StageChart reads chord charts from PDFs with selectable text. Check section breaks and chord alignment before changing key or capo. Import PDF pages separately to preserve page appearance. Scans have no automatic chord recognition.

See [platform requirements and licenses](NOTICES.txt). Follow [Quick start](QUICK%20START.txt). Use a new, writable folder, a standard account and the latest supported [Microsoft .NET 10 Desktop Runtime for x64](https://dotnet.microsoft.com/download/dotnet/10.0). The Windows package is unsigned. Check the release checksum. Respect SmartScreen and organization policy. Do not weaken Windows protection to run it.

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

Both builds include the same [managed Windows worker](Worker). It runs PDF rendering, encoding, camera and audio operations in isolated child processes. Use the command launcher. The quick build skips creating the ZIP. It restores from installed SDK packs with an empty local feed. No Visual Studio C++ or Windows SDK installation is needed.

To create a portable ZIP, start in a separate fresh checkout.

```powershell
./Build-Preview.ps1
Expand-Archive -LiteralPath '.\out\PaxCue-v0.2.2-Preview-win-x64.zip' -DestinationPath '.\out\rehearsal'
./Test-Preview.ps1 -PackageRoot '.\out\rehearsal\PaxCue v0.2.2 Preview'
```

The full checks add PDF page import. The optional media pass also runs the managed worker protocol tests, generates synthetic frames and PCM samples, and checks actual H.264 and AAC recording. It uses a discard sink for audio output. Process loopback needs a separate explicit check with a disposable desk and no live content. Append `-Media` to the test command for generated silence and color bars, using Python 3. Test only a disposable extraction. The optional chart development tests require additional local synthetic PDFs. They are excluded from this source archive.

## Scope and privacy

See [release notes](RELEASE%20NOTES.txt) for limitations and [accessibility](ACCESSIBILITY.md) for keyboard operation. The app keeps working files beside the application. Service files, backups and recordings can contain identifying information. Leave network control, integrations, capture, streaming, device automation and external outputs off during evaluation. Use only trusted files you may use. See [security reporting](SECURITY.md), [contributing](CONTRIBUTING.md) and [third-party notices](NOTICES.txt).

Original code is available under the [MIT license](LICENSE). The project name and visual identity are separate from that grant. No third-party content collection or vendor runtime is supplied as source.
