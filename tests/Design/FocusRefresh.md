# Show more cues in the Windows browser rehearsal

## Original observation

The review.4 application came from commit `33216b2`. Two unchanged runs of the Classic script on Edge 152.0.4191.53 failed the exact check **Passive status refresh preserves browsing position after Show more cues** at 1366 × 768. A separate instrumented run reproduced it. The original Chrome 159 checks passed both themes. Edge passed Pax. Only a diagnostic driver that waited for focus placement completed all 30 Classic Edge layouts.

A separate observation of the original Classic page recorded the following values. These are historical measurements. They are also useful as input to the offline test.

| Elapsed ms | Completed command responses | Page Y | List Y | Focused cue | Focused bottom |
|---|---|---|---|---|---|
| 1 | 5 | 672 | 0 | 25 | 768.484375 |
| 60 | 5 | 672 | 0 | 25 | 768.484375 |
| 92 | 5 | 678 | 0 | 25 | 762.484375 |
| 405 | 6 | 678 | 0 | 25 | 762.484375 |
| 1,461 | 7 | 678 | 0 | 25 | 762.484375 |
| 2,448 | 8 | 678 | 0 | 25 | 762.484375 |
| 3,437 | 9 | 678 | 0 | 25 | 762.484375 |

The six-pixel movement was real. It occurred before the first new completed response and stayed stable through four responses. The trace does not establish that a status reply moved the list. A request may already have been in flight.

In review.4 and review.5 `Studio.Core/WebControl.cs` the explicit Show more action grows the grid and calls `focus()` on the first added button. The browser can scroll to reveal it. Classic uses the page scroller. A 3 px outline and 2 px offset at a fractional lower edge make a focus adjustment plausible. The trace does not identify an exact browser mechanism. Status reads pass `reveal=false` to `render`. Only an explicit Previous, Next or Take can request a list reveal in that function. Pax has its own scrolling list on a wide display. Both presentations of a cue retain the same button where the key and disabled state match.

The leading explanation is that the original test compared a still-moving focus position with a later one. A genuine delayed visual jump remains possible. That initial investigation left the production client unchanged.

## Review.5 follow-up and proposed change

The unchanged application at `c892d4e` failed all three immediate Edge Classic checks at 1366 x 768. The page moved from 672 to 678. With a held response it moved from 672 to 682, 679 and 682 respectively, starting 19.0, 29.3 and 17.3 ms into observation. Adding time **before** pressing the button changed the result and is unsuitable for a release test. Both engines retained cue 25 focus and cue 5 live after Tab and Enter. The Classic bottom outline was 5.484375 CSS px below the viewport and the Pax outline was 3.8125 px below the scrolling panel. Edge Classic Space showed the same clipping.

The proposed client requests focus without an implicit scroll, then asks the browser for one instant nearest-edge reveal. An 8 px scroll margin covers either outline, offsets and fractional rounding. The Pax panel keeps its sticky heading clearance and adds edge padding. Expansion focuses the first newly available cue. If all added cues are disabled it focuses the next expansion button or the Cues heading. Passive rendering and service actions are unchanged. Exact live colors and disabled state remain independently checked.

Run `node .\tests\Design\Test-ShowMore.mjs` alongside the original refresh test. It exercises the actual embedded handler with a minimal offline DOM stand-in and rejects the recorded clipped bounds. Native browser motion and real outlines require the tests below.

## Desktop wheel input at the lower edge

A held response on the Windows Classic page at commit `6c3cb7e` showed a second movement after the explicit reveal. A wheel input reached the document limit at 664 px. Clicking Show more cues after the usual 180 ms moved to 680 px, then to 690 or 686 while the completed response count stayed at five. Giving the wheel another 450 ms before the click eliminated that movement in two diagnostic trials. Turning off scroll anchoring and restricting scroll chaining still reproduced the motion. Two trials disabling vertical overscroll at the document edge stayed at 680 px.

The desktop operator page now suppresses vertical overscroll at the document edge while the operator controls are active. Ordinary scrolling, the focus reveal, the mobile layout and the independently scrolling cue list keep their behavior. Test both themes at the original timing. A held request or extra delay is useful only for diagnosis.

## Two separate checks

Run `node .\tests\Design\Test-RefreshCheck.mjs` for offline assertion checks. This deliberately fails the original comparison on the recorded 672 to 678 movement and rejects even a fractional change in either checked offset. It also verifies that only a matching local status read qualifies for a diagnostic hold. Offline checks cannot certify a browser.

For a future authorized private test slot, start with the [desktop fixture](README.md). Use the same candidate and the same synthetic 27-cue show for both themes. Run each combination into a new folder at least twice. Do not treat a missing requested browser as a pass. A failed normal case must stay in the report even if a diagnostic case passes.

```powershell
$failed = @()
foreach ($engine in 'Edge','Chrome') {
    foreach ($theme in 'Classic','Pax') {
        foreach ($mode in 'Normal','Settled') {
            $folder = Join-Path $root "Web-$engine-$theme-$mode"
            try {
                & .\tests\Design\Browser.ps1 -App $app -Fixture $pax -Results $folder -Theme $theme -Engine $engine -RefreshCheck $mode
            } catch {
                $failed += "$engine $theme $mode. $($_.Exception.Message)"
            }
        }
    }
}
if ($failed.Count) { throw ($failed -join [Environment]::NewLine) }
```

**Normal** is the default. It keeps the immediate focus baseline, the next completed response and the original exact page and list equality assertion. It also inspects two later paint frames. Cue 25 must remain focused and visible, and cue 5 must remain live. No new delay precedes the baseline. A moved baseline cannot be substituted.

**Settled** is diagnostic only. The test holds one periodic status request at the browser's existing loopback request interceptor before pressing Show more. It records the first focused sample and twelve rendering frames. It requires the last three samples to agree and the response count to remain unchanged before release. It then checks exact positions for four distinct completed refreshes and the frames following each one. It never edits the page or supplies a focus or scroll command. The test fails if the hold cannot be established. A successful run ends with `DIAGNOSTIC PASS` and cannot issue the normal `ALL PASS` result.

Repeat the normal combinations with `-MoreActivation Pointer` (default), `-MoreActivation Enter` and `-MoreActivation Space`. Each needs a separate results directory. The keyboard routes tab through the actual controls. They send the native keypress character and require a visible focus indicator. Every observation must leave room for the whole ring on all four sides, including the sticky heading. The pointer route uses the original wheel timing. Recheck at compact widths, 125% and 150% zoom, high contrast and reduced motion, including a disabled first cue and an entirely disabled final page, with an independent reviewer. Confirm there is no accidental take or moving position on later polls.

Retain `browser-refresh.json`, `focus-after.png`, keyboard `tab-path.json`, `browser.txt`, the layout, navigation, contrast and color tables and the paired screenshots. The timing file stores geometry, indices, counters and verdicts only. Review the actual selected engine version, target bounds and screenshot. A focus ring should remain visible at the bottom edge. Check keyboard and pointer activation separately before deciding that the motion is acceptable.

## Interpreting remaining failures

- If the normal comparison fails and the same move appears while the controlled request is held, investigate native focus reveal and clipping. The server could not have produced that movement by applying the held reply. If the visual jump or clipping persists, capture wheel and reveal timestamps against the page and nested scroll positions. Retain native focus, current and next colors, a full focus ring and exact offset checks. Test high contrast, zoom and reduced motion, the Pax sticky heading and both mobile layouts before adopting the change.
- If position changes only after release or focus or live identity changes, investigate cue replacement, layout and passive `render` in the application. Contents, focus and live selection must be compared together. Never correct it by scrolling back after a poll.
- If the only failure is an intermediate native focus position, investigate the input sequence independently while keeping the normal timing gate intact. Keep both raw normal and controlled runs for comparison. A delay, larger pixel tolerance, skipped comparison or a passing diagnostic cannot clear the original failure on its own.
