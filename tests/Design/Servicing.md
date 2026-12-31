# Windows runtime verification for review.5

**Source candidate only.** Review.4 accepted any 10.0.x installation and requested 10.0.0 in the generated runtime files. A successful rehearsal with a privately verified copy of 10.0.16 could not prove that an older installation would be refused. Keep the earlier archive and its results separate.

## Requirements

Use Microsoft's [Windows x64 .NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). At this checkpoint the minimum is stable **10.0.16**. A later supported servicing release on the same 10.0 line is allowed. Check Microsoft's [release metadata](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json), [support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core) and current security guidance again before distribution. Verify the selected Microsoft archives against their published SHA-512 values before using a private copy. Use independent trusted provenance for the SDK as well.

The launcher's inventory reads the installed host, folder names, version stamps, native image architecture and managed product versions. It does not contact Microsoft, install software or check a signing chain. These checks cannot establish the origin of a modified installation. Use only trusted installations and retain OS protections. Both frameworks must be present for the selected Desktop version. A newer serviced Core patch can coexist with that pair.

The two executable projects import `WindowsRuntime.props`. Both request Core and Desktop, 10.0.16 with `LatestPatch`. The worker references the WPF framework so the host resolves Desktop even on direct invocation. It does not create a UI. Both entry points check the loaded x64 runtime before opening a profile, starting a service or initializing COM. The direct-start error uses stderr. Worker stdout stays available for binary data.

## Focused verification on an authorized machine

1. Build a clean checkout with the pinned SDK and a local empty feed. Record the commit, toolchain, package hashes, host and framework versions. Inspect both generated runtime files with `tests/Check-Portable.ps1` and run the negative checks in `tests/Test-PortableGuards.ps1`. The latter also tests the runtime policy in memory independently of the ZIP manifest. Require rejection of a lowered minimum on either framework, prerelease, major roll-forward, missing Desktop, per-framework override and absent policy.
2. Use fresh private profiles and an isolated desktop. Run `& '.\Launch PaxCue.cmd' --check-runtime` in PowerShell and inspect `$LASTEXITCODE`. This path checks the runtime alone. It never starts dotnet and does not validate application files. Repeat with the no-argument launcher and the verification path. Retain a real standard-installation test separately from a private launch with a process-local `ProgramW6432` override. Never change machine or user environment settings.
3. For each matrix entry, use only trusted lab installations. Capture exit codes, stderr, child-process identities and resolved module locations. Confirm startup refusal leaves workspace, preferences, locks and recovery files untouched and creates no listener, output window or worker. For an unattended negative check use the verification path. The normal console deliberately waits for acknowledgement after errors.
4. For direct checks, use the absolute path to each lab's x64 host. Invoke `PaxCue.dll --verify --launch-create` only in a disposable folder with new evidence and launch IDs as in `Test-Preview.ps1`. Invoke `PaxCue.Worker.dll` with no arguments. A supported worker reaches usage exit 2 without opening a device. With an incompatible runtime, require host rejection or the early guard's exit 3, empty worker stdout and no side effects. A host error can have a different nonzero code. Distinguish it from the worker usage code and from a passing application run.
5. On supported hosts exercise setup restart and return in both themes, native menu focus, synthetic worker protocols, Windows PDF and 720p recording without the optional encoder. Confirm host roll-forward for each worker. Keep mute, privacy and local transport checks in the full verification of the exact candidate ZIP. Run it only in its assigned test slot.

| Installation or condition | Expected result |
|---|---|
| Absent, x86 or ARM64 host, incomplete data, Core only, Desktop only or unmatched pair | Inventory and verification launcher exit 3 with Microsoft guidance. |
| 10.0.14 or 10.0.15 alone | Reject before starting dotnet from the launcher. Direct host must refuse before any operator or device action. |
| Preview only, noncanonical version, different major only or renamed older files | Refuse. A directory name alone cannot satisfy the gate. |
| Authentic matching 10.0.16 x64 pair | Inventory exit 0. Verify the normal desk, direct checks and actual worker. |
| Later supported 10.0 pair, including an older pair installed alongside | Use the latest permitted stable patch. Confirm both selected modules and the worker. |
| Valid pair plus preview or different major | Keep the stable 10.0 pair. Test inherited roll-forward settings and double-check direct invocation against a newer major. |
| Matching pair plus a newer supported Core patch | Allow the newer Core with the complete Desktop installation. |
| Missing package file with runtime present | Normal and verification launchers exit 2. Inventory alone can still succeed. |

Retain failed logs and distinguish cases that were simulated, inspected, executed or left unrun. Archive membership, a prerequisite inventory or a clean source scan cannot certify a working installation. Approval for application identity, external codec use, signature policy and distribution remains separate.
