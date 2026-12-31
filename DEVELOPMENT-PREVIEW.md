# PaxCue Windows — development source preview (December 31, 2026)

**Experimental source snapshot only. Not a verified Windows ZIP release or a production-ready streaming build.** The existing Windows preview download remains available and unchanged.

## Changes in this preview
- Independent RTMP/RTMPS destinations and simultaneous local MP4 recording, with per-route state, stop and error handling.
- Live HD video input and stop handling, audio level/status reporting, audio/video synchronization and shared clock changes.
- Windows operator workflow and safety work in both Classic and Pax themes, including updated menus, local drafts and recovery, chart import and library handling.
- SRT remains experimental and off by default. Keep streaming and physical outputs off during evaluation; do not depend on this snapshot for a live service.

## Test results and known limitations
- Source candidate f7a987883c276912afa1e9553b2661bed10642eb compiled without errors. Six initial Classic checks passed (tests, mixed audio, guards, capture UI, input UI, playback).
- **Full HD live-video test FAILED:** a 30 fps input arrived, but the display showed only **4.7 fps** against a minimum **24 fps**. The test stopped at the first failure. The hidden test desktop may be contributing; the cause is not confirmed and a normal-desktop retest has not passed.
- Remaining live-video checks, both-theme full gate, strict endurance checks, packaged launch and real camera, sound device, streaming provider, and venue rehearsal are not verified. An earlier intermittent Classic timing failure also remains unresolved.
- Requires Microsoft .NET 10 Desktop Runtime x64 10.0.16 or later supported 10.0 patch. FFmpeg is optional and separately obtained; it is not included.
- This is a source-only developer preview. No automatic update, installer, or signed binary is supplied. Keep your previous copy intact.

See LICENSE and NOTICES.txt for rights and third-party prerequisites.