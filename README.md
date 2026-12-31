# PaxCue 0.2.2 — Windows development source preview

PaxCue is a Windows x64 presentation desk for rehearsing a service, arranging slides and keeping the operator, audience and stage views distinct. **Use it for evaluation with fictional material.** Physical venue operation, device compatibility and a full service have not been certified.

**Experimental source-only development preview.** See [release notes and known Full HD test failure](DEVELOPMENT-PREVIEW.md). The existing public ZIP does not contain these changes. Do not use this snapshot for a live service. Keep the review in a separate folder.

## Choose the operator theme

From the full desk, use **File > Settings** or press **Ctrl+,**. Classic also offers **More > Settings**. Pax has **Settings** on the toolbar. Under **Operator theme**, select the **Classic** or **Pax** preview and choose **Apply**. **Reset theme** selects Classic. Cancel discards the selection. The theme takes effect the next time you open PaxCue. Finish the service and save your work before closing. Switching styles leaves the running show, edits, cue order, media, live output windows and stage notes in place.

Classic is the default. A new portable folder opens in Classic, and stays there if setup is skipped or closed. Pax opens only after someone chooses it in setup or preferences. An existing profile keeps its saved choice. A profile from before the theme setting starts in Classic. The choice is local to this copy of PaxCue. **Themes** in the presentation tools still controls slide artwork.

## Slide commands

In either theme, right-click a slide or focus it and use the Menu key or Shift+F10. **Appearance** holds the theme, living background and copy/paste commands. **Motion** holds transitions and text animation. Group and label colors are visible beside their names. Use Right to open a submenu, Left to go back and Escape to dismiss. Very long lists open in smaller named ranges.

## First launch

Choose **Get started** or **Skip setup**. You can reopen the guide from **Help > Setup**. Startup and rehearsal choices are local to this portable folder. Saved shows keep their own screen profiles. Testing an assigned extended display deliberately shows only a calibration pattern for five seconds. Use the local stage preview if there is no second screen.

## Moving from ProPresenter

Use **Import from ProPresenter** on first launch or **File > Import > From ProPresenter** later. Start from an exported copy. Select files or scan a local folder with subfolders. Review the results before adding anything. Existing titles stay separate. Use Undo for the batch and save your new workspace under a new name.

* Supported inputs include .pro, .proBundle, .proPlaylist and supported legacy ProPresenter 4–6 files. Use exported playlists with media for the most complete transfer. Bundled assets are extracted locally. Loose media links are optional and depend on their source folder. Check any filename matches.
* Verify order, missing media, chord positions, timings and actions. Some effects and automation need rebuilding. Standalone themes, stage layouts, account data, licensed collections and device or network settings do not migrate. Keep your originals.
* Scan in batches of up to 1,000 documents, 128 MB of unbundled documents and 5,000 loose media files. Per-format limits still apply. Choose a local subfolder instead of a whole drive. Offline items and filesystem links are skipped.

## Moving from an earlier PaxCue

Each PaxCue version runs from its own folder. On first launch choose **Bring earlier settings** and select the previous folder. The earlier folder is only read. Recent shows that still exist, language, view choices, rehearsal screens and song usage history come over after you review them. Network control, lighting input and people must be set up again. Keep the earlier folder if shows are saved inside it.

## During a service

* **Correct a live slide.** Ctrl+E edits the words on screen. Saving changes the draft only. **Update live slide** puts the corrected words up without repeating the slide's actions, timers, media or transition.
* **After an interruption.** If PaxCue, Windows or the power stops, the next start offers **Restore service**. The show, unsaved changes and place in the order return. Nothing goes live and screens stay off. Next shows the slide that was live.
* **Screens.** The computer is asked to stay awake while an output is open. If a display drops out, its output closes and stays named above the status line. **Reopen** appears only when the same monitor returns to the same connector, position and size.
* **One desk.** Opening the launcher again brings the running window forward.

## Try the preview

StageChart reads selectable text in chord-chart PDFs, including short headings such as V1 and CH, repeat marks, number charts and key lines. Check section breaks, chord alignment and import warnings. Use page import separately for an exact page image. Scans have no automatic chord recognition.

For newly imported text or edited chart lines, keep private directions in [brackets]. Unclassified phrases in parentheses stay on stage. In **Chart**, choose the part, select **Review lyrics**, check only sung responses, then **Use selected words** and **Save part**. Inspect the audience preview before taking the slide. A saved song, approved lyric or explicit lyric field may already contain visible parentheses. Review older material before use. PaxCue never rewrites existing songs on startup.

See [platform requirements and licenses](NOTICES.txt). Follow [Quick start](QUICK%20START.txt). Use a new, writable folder, a standard account and the latest supported [Microsoft .NET 10 Desktop Runtime for x64](https://dotnet.microsoft.com/download/dotnet/10.0). Both the app and worker require stable **10.0.16 or a later supported 10.0 patch**. Use the official complete x64 Desktop installation. The preview is unsigned. Check the release checksum. Respect SmartScreen and organization policy. Do not weaken Windows protection to run it.

1. Open `Launch PaxCue.cmd`. Leave Audience and Stage outputs off.
2. Choose the fictional rehearsal under Service order. Toggle **Arrange** above the grid.
3. Drag a group from the upper row between two visits. Move a visit along the lower row, or remove it with the X. The original slides stay in the library. Duplicate a named order before editing if you want to retain it.
4. Take a slide from the grid. Changing the arrangement holds the current audience frame. The Next pane follows the draft. If you remove the live visit, the operator gets a warning. Take the next cue deliberately.
5. Save a copy using **File > Save as**. Reopen it and check the selected arrangement.

## Local control and service planning

The optional [controller API](CONTROLLER.md) reads the library and live status, triggers slides or service items, and builds playlists from existing presentations. On Windows it starts off and binds only to 127.0.0.1 when enabled. Local programs can read private notes and take slides without a password. Turn it off after rehearsal.

## Recording and streaming

Windows records through the managed worker and Media Foundation. Streaming requires your own local FFmpeg with libx264, AAC and support for your destination protocol. Open **File > Settings > Capture settings > Set up streaming**. Choose **Browse** for a trusted copy or **Open ffmpeg.org** for download instructions. Extract the build separately. **Find automatically** checks installed locations and can identify the standard essentials build extracted in Downloads. If several copies are found there, use **Browse** to select the trusted bin/ffmpeg.exe. **Check encoder** tests it offline, then **Use encoder** remembers your checked file for this Windows account. A discovery by itself never authorizes streaming. A change to the file requires review. PaxCue neither installs nor distributes FFmpeg or FFprobe.

**Capture > Start streaming** also opens the guide when needed. Confirm the output before going live. A stage feed can contain private directions. The encoder receives the destination on its command line. Keep process diagnostics private.

One stream can go to two RTMP or RTMPS destinations. Choose **Add destination** in the stream window, or **Capture > Stream destinations** while it runs. Each destination has its own encoder, status, stop and restart. If one is lost, the other and the recording go on, and nothing starts again by itself. Two destinations need twice the upload. Stream keys are never saved.

An MP4 recording has no length limit. After 4 hours, or before 4 GB on a drive that takes no larger file, it goes on in a new file with no picture or sound missing. **Capture > Continue in a new file** does the same at any moment. On a drive that is almost full, a recording ends by itself while its file can still be closed. The Capture button says so beforehand and afterwards.

Choose the sound when saving an MP4 or setting up a stream. **Capture > Stream destinations** and **Performance and health**, under **Status** on the toolbar, show how loud it is in what is really recorded or sent. If sound was chosen and none arrives, the Capture button says **No sound for 0:25** and counts on. That ends by itself when the sound is back. A mute on purpose is called **Input muted**. Once the local input was heard, a silence is reported after three minutes, because a prayer can be silent. With PaxCue's sound alone, a silence is only reported while a song plays. PaxCue's own music can hide that the local input is silent. Nothing is changed or stopped by that. Slides can record the local input too: enable it in **Media > Local audio input**, then allow it in **Media > Recording and streaming from slides**.

In recordings and streams, the local input and PaxCue's own sound keep to the time of the computer. So sound and picture stay together for hours, even if a sound card runs a little fast or slow. A camera picture takes longer than the sound of a mixing desk. **Sound delay** in **Media > Local audio input** makes up for that, by up to one second. It acts on the local input only. This copy of PaxCue remembers it, and **Bring earlier settings** takes it along to a new version.

## Live video

**Media > Local video input** takes a camera or a capture card, **Network video input** takes RTMP, RTSP and HLS by way of your own FFmpeg. RTSP needs FFmpeg 5 or newer. Choose **Picture size** before the preview: Standard, HD or Full HD, with up to 30 pictures a second. The window names the size and the rate that really arrive. A source that has less is not enlarged. Slides stay above the live video. Media and a slide with its own background cover it. Live video comes without sound. Full HD needs more of the computer, so try it together with your recording and stream before a service. No camera or capture card was tried for this source candidate.

## Build from source

The [PaxCue desktop project](PaxCue/PaxCue.csproj) uses [Studio.Core](Studio.Core) for workspace and production logic. Existing workspace formats, clipboard identifiers and control connections retain their original identifiers.

Use Windows 11 x64, PowerShell 7.2 or newer, the x64 .NET SDK specified in `global.json` (10.0.405 or compatible latest patch), the Windows desktop targeting packs and the current stable x64 .NET 10 Desktop Runtime (minimum 10.0.16). The launcher uses the copy of dotnet in Program Files and Windows PowerShell 5.1. Keep the checkout on a local drive. Use a **fresh** checkout for each build.

Run `& '.\Launch PaxCue.cmd' --check-runtime` in PowerShell to inspect the standard installation without opening PaxCue. Exit 0 indicates that the launcher found a compatible local runtime. Exit 3 includes guidance for an incomplete, prerelease or outdated installation. This is a local file and version check. Verify the Microsoft source and current support status separately. See [servicing tests](tests/Design/Servicing.md) for required checks before review.

For the managed desk and a disposable rehearsal, run from this folder.

```powershell
./Build-Preview.ps1 -ManagedOnly
./Test-Preview.ps1 -ManagedOnly
```

Both builds include the same [managed Windows worker](Worker). It runs PDF rendering, encoding, camera and audio operations in isolated child processes. Use the command launcher. The quick build skips creating the ZIP. It restores from installed SDK packs with an empty local feed. No Visual Studio C++ or Windows SDK installation is needed.

To create a portable ZIP, start in a separate fresh checkout.

```powershell
./Build-Preview.ps1
Expand-Archive -LiteralPath '.\out\PaxCue-0.2.2-review.5-win-x64.zip' -DestinationPath '.\out\rehearsal'
./Test-Preview.ps1 -PackageRoot '.\out\rehearsal\PaxCue 0.2.2-review.5'
```

The ZIP contains first-party files only. Packaging inspects its member list, licenses, manifest, dependencies and version, and writes a separate SHA-256 checksum. Keep the archive separate from all local tools and test profiles.

The full checks add PDF page import. The optional media pass also runs the managed worker protocol tests, generates synthetic frames and PCM samples, and checks actual H.264 and AAC recording. It uses a discard sink for audio output. Process loopback needs a separate explicit check with a disposable desk and no live content. Append `-Media` to the test command for generated silence and color bars, using Python 3. Test only a disposable extraction. `tests/Run-Check.ps1` runs single checks, and `tests/Run-Drive.ps1` drives the ordinary launcher, on a separate desktop. The optional chart development tests require additional local synthetic PDFs. They are excluded from this source archive.

## Scope and privacy

See [release notes](RELEASE%20NOTES.txt) for limitations and [accessibility](ACCESSIBILITY.md) for keyboard operation. The app keeps working files beside the application. Service files, backups and recordings can contain identifying information. Leave network control, integrations, capture, streaming, device automation and external outputs off during evaluation. Use only trusted files you may use. See [security reporting](SECURITY.md), [contributing](CONTRIBUTING.md) and [third-party notices](NOTICES.txt).

Original code is available under the [MIT license](LICENSE). The project name and visual identity are separate from that grant. No third-party content collection or vendor runtime is supplied as source. External encoder builds and their dependencies have separate terms. See [third-party notices](NOTICES.txt).
