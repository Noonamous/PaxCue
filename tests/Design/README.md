# PaxCue visual rehearsal on Windows

Run from the source root in x64 PowerShell. Use a local extracted candidate folder containing `Launch PaxCue.cmd` and `Release`. Keep results under a fresh folder outside the candidate. These checks use the portable launcher, per-run profiles and private Windows desktops. They do not require personal show data, production devices or a live output.

## Slide labels

In both themes, place slide numbers and section names in a flat strip that meets the full lower edge of each thumbnail. Avoid pill shapes unless a control needs them. Preserve the exact section colors, any separate slide color on its number, and visible text for Live and Next. Check the minimum zoom, narrow layouts, and custom colors in `slide-desk`.

When the Pax desk changes, refresh `PaxCue/Brand/Pax-preview.png` with the unedited `design-desk/desk-1520.png` from the synthetic service. Rebuild and check the choice in Setup and Settings.

## Rehearse both appearances

Set `$app` to the extracted candidate. The ordinary launcher checks run with no arguments, including a first-run setup and a saved rehearsal. The theme check opens Workspace preferences via the Pax Settings button and Ctrl+, and exercises Cancel, Apply, Reset, upgrades and restarts. A new folder must open in Classic. `Design\SetupActivation.ps1` runs first setup through the ordinary launcher from a new folder and from a saved Pax choice, including skip and close. The explicit `-Classic` switch affects verification modes only.

```powershell
$app = (Resolve-Path '.\out\rehearsal\PaxCue 0.2.2-review.5').Path
$root = Join-Path $PWD ('out\review-' + [Guid]::NewGuid().ToString('N'))
$run = '.\tests\Design-Rehearsal.ps1'
& $run -App $app -Results "$root\Pax" -Modes 'design-desk,appearance,chart-privacy,native' -Themes -CheckGroupColors -LayoutAudit
& $run -App $app -Results "$root\Classic" -Modes 'design-desk,appearance,chart-privacy' -Classic -LayoutAudit

$pax = "$root\Pax\design-desk"
$classic = "$root\Classic\design-desk"
& .\tests\Design\Compare.ps1 -Pax $pax -Classic $classic -Report "$root\parity.tsv"
```

The comparison checks the saved show and audience file byte for byte, hashes the stage area above the changing clock and checks 21 Pax group color samples including the two transport swatches and the next-slide monitor. Add `-Baseline` with a design-desk directory from the original build on the same Windows computer to compare the Classic strip, arrangement editor and all 18 shared control regions against the reference. The reference must use the same service fixture and native renderer.

For a full regression, pass a separate local synthetic fixture folder. It must contain the Soundcheck presentation, bundle and playlist, the sample PowerPoint, the previous workspace and the test PDFs in `Charts`. Supply `-Charts` to use a separate PDF location. Python creates the silent and color-bar samples. The runner verifies required files before launch and records the full fixture manifest in `fixtures.tsv`.

```powershell
& $run -App $app -Results "$root\Full" -Modes full -Assets 'D:\path\to\test-assets' -TimeoutSeconds 1800
```

## Verify the clean Windows package and separate encoder

Use a clean extraction for package checks. The release verifier compares the exact files, SHA-256 manifest, managed projects and notices against this source tree. The negative checks operate on throwaway ZIPs. Keep the test output outside the candidate.

~~~powershell
$zip = '.\out\PaxCue-0.2.2-review.5-win-x64.zip'
& .\tests\Check-Portable.ps1 -Zip $zip
& .\tests\Check-Portable.ps1 -PackageRoot $app
& .\tests\Test-PortableGuards.ps1 -Zip $zip -Results "$root\Negative"
git archive --format=zip --output="$root\source.zip" HEAD
python -I -B .\tests\audit-release.py "$root\source.zip" $zip
& $run -App $app -Results "$root\Offline" -Modes 'native-encoder,stream-setup,recording,controller-service,native-controller'
~~~

Run the audit from the same clean source revision that produced the build. It looks for common token signatures, personal build paths and dependency declarations in the two archives. Review any findings before sharing. It does not scan history or certify licensing.

Without an external fixture, the runner gives each rehearsal a system-only process path. This permits independent verification of the missing-encoder guide and Windows recording. The controller-service mode uses an isolated copy and an ephemeral loopback HTTP port. The native-controller mode checks Windows TCP listeners belonging to the regular app after four ordinary launches with new, legacy network, local and disabled profiles. It reads the local API version only after Windows confirms the loopback binding. It uses synthetic settings and never requests a LAN connection. The controller-service test operates the real panel to enable, disable and clear settings. See [controller workflow](../../CONTROLLER.md).

For transport checks, supply a separate local directory containing the two reviewed test programs. The runner compares both hashes before launch. This restriction applies only to fixture-driven tests. Operators can select a different compatible local build with the setup guide. No executable is copied or downloaded. The native encoder check removes the fixture from its search path and goes through the actual Windows file picker. It never enters a destination or clicks a download link. The sustained test probes and saves the test selection in an isolated profile, then starts the checked encoder and a local Windows recording together. Only the synthetic RTMP receiver on loopback sees the stream.

~~~powershell
$tools = 'D:\path\to\independently-installed-fixture\bin'
& $run -App $app -Results "$root\Transport" -Modes 'native-encoder,stream-setup,sustained,full' -EncoderBin $tools -Assets 'D:\path\to\test-assets'
& .\tests\Design\SetupActivation.ps1 -App $app -Results "$root\Setup"
~~~

## Check the local browser views

Use x64 PowerShell running on .NET 10 or later, Node.js and an installed Chromium-based Chrome or Edge. These tests use a private, temporary browser profile on an isolated desktop. The browser loads the candidate's own WebControl and TeamServer pages from two ephemeral loopback addresses. It uses pipe-based browser control, a local rejecting proxy and a page request allowlist. A generated in-memory show and a fictional volunteer stand in for a production server. The date keyboard test uses the US date format.

```powershell
foreach ($theme in 'Pax','Classic') {
    & .\tests\Design\Browser.ps1 -App $app -Fixture $pax -Results "$root\Web-$theme" -Theme $theme
}
```

Pass `-Engine Edge` or `-Engine Chrome` for a specific installed browser. The default refresh check is `Normal`. Repeat with `-MoreActivation Pointer`, `-MoreActivation Enter` and `-MoreActivation Space`. Follow [Show more cues](FocusRefresh.md) for a separate `-RefreshCheck Settled` diagnostic and the review.4 and review.5 failures. Only a normal run counts toward release verification.

Review `browser.txt`, the PNGs and the tabular evidence for rendered colors, text contrast, geometry, controls, focus and navigation. Text contrast uses computed solid sRGB colors. Inspect any flagged complex backgrounds separately. The device widths are Chromium viewport simulations.

Before accepting any sustained capture result, follow [Rehearsal timing and input privacy](CaptureTiming.md). Preserve the full timing trace and both actual decoded outputs. Rehearse the keyboard and checkbox controls separately.

## Evidence and limits

- `results.tsv` records each native or verification mode. The ordinary launcher checks record UI Automation control geometry and state in `native-controls.tsv` and step results in `native.txt`. Windows may withhold composed window pixels on the private desktop. The script records a note and skips such images.
- `design-desk` contains the generated `Sunday gathering.presenter.json`, `First light.stagechart`, WPF window renders, audience and stage frames, and checks. The service embeds its own artwork.
- Exclude every `Disposable` directory from packages and evidence. It contains private test copies, test profiles and simulated inputs.
- Run the menu checks on a new private desktop for each theme. The ordinary launch checks focus and accessible controls through Windows UI Automation. The instrumented launch records menu images, compares the live cue and layers, and checks menu bounds. The command check exercises draft changes, undo, group colors, motion, quick edit and multi-selection. The keyboard checks use local messages to the disposable application. No desktop switch, foreground override or global input is used.

~~~powershell
& .\tests\Design-Rehearsal.ps1 -App $app -Results "$root\MenusClassic" -Modes 'menu-keys,menu-commands,native-menu' -Classic
& .\tests\Design-Rehearsal.ps1 -App $app -Results "$root\MenusPax" -Modes 'menu-keys,menu-commands,native-menu'
~~~

- The optional on-screen check requires the left secondary monitor and at least 45 seconds of idle time. The verification window requests normal activation there and stops on operator activity. Windows may refuse focus. Record that separately. A pass on a private desktop only verifies the software path.

~~~powershell
& .\tests\Design\LeftMenu.ps1 -App $app -Results "$root\LeftClassic" -ShowOnIdleLeftMonitor -Classic
& .\tests\Design\LeftMenu.ps1 -App $app -Results "$root\Left" -ShowOnIdleLeftMonitor
~~~

- These runs leave physical audience and stage displays, real browser devices, network transport beyond loopback, live audio, capture hardware and external control devices unverified.
