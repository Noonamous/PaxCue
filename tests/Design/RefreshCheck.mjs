// Called only after the driver's loopback allowlist has accepted the URL.
// Never retain a request body or header in the timing evidence.
export function isStatusRead(remote, resource) {
    if (resource.method !== 'POST' || resource.url !== remote + 'command') return false;
    try { return JSON.parse(resource.postData).command === 'status'; }
    catch { return false; }
}

// The normal gate uses the first focused position, even if the browser moves
// again before the first poll. Settled runs are explicitly diagnostic only.
export function evaluateRefresh(mode, pax, before, after) {
    if (!['normal', 'settled'].includes(mode)) throw Error('Unknown refresh check');
    const diagnostic = mode === 'settled';
    const first = before[0], baseline = before.at(-1);
    const observations = [...before, ...after];
    const same = r => r.page === baseline.page && r.scroll === baseline.scroll;
    const stableFocus = observations.every(r =>
        r.focusIndex === 24 && r.focusVisible && r.cue === 5 && r.count === 27);
    // Last three observations must agree before a delayed local reply is allowed
    // to count. A status response during the observation phase invalidates it.
    const separate = diagnostic
        ? before.length >= 4 && before.every(r => r.polls === first.polls) && before.slice(-3).every(same)
        : before.length === 1;
    const replies = after.length > 0 && after[0].polls > baseline.polls &&
        after.every((r,i) => !i || r.polls >= after[i-1].polls) &&
        new Set(after.map(r => r.polls)).size >= (diagnostic ? 4 : 1);
    const route = !pax || baseline.scroll > 0 && !baseline.visible;
    const unchanged = after.every(same);
    return {
        mode, stableFocus, separate, replies, route, unchanged,
        preResponseMovement: diagnostic ? before.some(r => !same(r)) : null,
        outcome: stableFocus && separate && replies && route && unchanged
            ? (diagnostic ? 'DIAGNOSTIC PASS' : 'PASS') : 'FAIL'
    };
}
