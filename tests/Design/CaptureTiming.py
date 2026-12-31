"""Offline reader for the private synthetic --sustained trace, not a decoder."""
import csv
import itertools
import json
import sys
from pathlib import Path

FPS = 15
RED, BLUE, BLACK, GREEN = 0xFF0000, 0x0000FF, 0, 0x00FF00
COLUMNS = ('us scenario_us record_us stream_us step due recorded streamed encoder_progress '
           'engine_rev black gate_rev manual muted delay_done rgb pcm_nonzero pool_pending pool_threads processors').split()


def read_trace(path):
    with path.open(encoding='utf-8-sig', newline='') as f:
        data = csv.DictReader(f, delimiter='\t')
        if data.fieldnames != COLUMNS:
            raise ValueError('Unknown timing header')
        return [{key: value if key == 'step' else int(value) for key, value in row.items()} for row in data]


def waits(rows):
    # The sampler observes an existing 100 ms Task.Delay. An unobserved interval
    # cannot be attributed to the pool, UI, or either encoder.
    pending, spans = [], []
    for row in rows:
        if row['step'] == 'wait':
            pending = [row]
        elif pending:
            pending.append(row)
            if row['step'] == 'resume':
                start, end = pending[0]['us'], row['us']
                last_pending = max((r['us'] for r in pending if r['delay_done'] == 0), default=start)
                first_done = min((r['us'] for r in pending if r['delay_done'] == 1), default=end)
                spans.append(dict(resume_us=row['scenario_us'], gap_us=end-start,
                                  pending_beyond_100ms_us=max(0, last_pending-start-100000),
                                  completed_before_resume_us=end-first_done,
                                  pool_pending=row['pool_pending'], pool_threads=row['pool_threads']))
                pending = []
    return sorted(spans, key=lambda item: -item['gap_us'])


def inspect(rows):
    issues, strict = [], []
    report = dict(integrity_or_safety=issues, supplemental=strict, longest_waits=waits(rows)[:4])
    if not rows or any(a['us'] > b['us'] for a, b in zip(rows, rows[1:])):
        issues.append('Missing or nonmonotonic trace')
        return report
    # Several callbacks can share the same reported microsecond.
    rows = [dict(row, ordinal=i) for i, row in enumerate(rows)]
    report['processors'] = rows[0]['processors']
    marks = {}
    for step in ('stream-start', 'record-start', 'scheduled', 'blue-request', 'blue-return',
                 'protect-request', 'manual-mute', 'black-return', 'protected', 'release-request',
                 'manual-release', 'restored', 'stop-request', 'finalized'):
        entries = [r for r in rows if r['step'] == step]
        if len(entries) != 1:
            issues.append('Expected one '+step)
        elif marks and entries[0]['ordinal'] <= list(marks.values())[-1]['ordinal']:
            issues.append('Out of order '+step)
        else:
            marks[step] = entries[0]
    if any(row['step'] == 'failure' for row in rows):
        issues.append('Application reported a failed rehearsal')
    if any(row['step'] == 'release-blocked' for row in rows):
        issues.append('Release blocked by incomplete protection')
    if not report['longest_waits']:
        issues.append('No completed timer observation')
    report['deadline_delta_us'] = {
        step: marks[step]['scenario_us'] - due*1000000
        for step, due in [('blue-request', 6), ('protect-request', 12),
                          ('release-request', 17), ('stop-request', 22)] if step in marks}
    if 'scheduled' in marks:
        report['capture_clock_at_schedule_us'] = {key: marks['scheduled'][key] for key in ('record_us', 'stream_us')}
    if 'protect-request' not in marks or 'release-request' not in marks:
        return report
    start = marks['protect-request']['us']
    first, last = marks['protect-request']['ordinal'], marks['release-request']['ordinal']
    protected = rows[first:last]
    black = next((r for r in protected if r['step'] == 'published' and r['black'] == 1), None)
    mute = marks.get('manual-mute')
    if not black or not mute or not (mute['manual'] == mute['muted'] == 1) or mute['gate_rev'] <= marks['protect-request']['gate_rev']:
        issues.append('Missing blackout publication or manual mute transition')
    else:
        report['request_to_engine_publish_us'] = black['us']-start
        report['request_to_mute_return_us'] = mute['us']-start
        if any(r['manual'] != 1 or r['muted'] != 1 or r['gate_rev'] != mute['gate_rev']
               for r in protected if r['ordinal'] > mute['ordinal']):
            issues.append('Manual mute changed before release')
    if 'restored' in marks and any(marks['restored'][key] for key in ('black', 'manual', 'muted')):
        issues.append('Missing manual restoration')
    for route, count in [('record', 'recorded'), ('stream', 'streamed')]:
        frames = [r for r in rows if r['step'] == route+'-frame']
        mixes = [r for r in rows if r['step'] == route+'-mix']
        accepted = [r for r in rows if r['step'] == route+'-accepted']
        if not frames or len(frames) != len(mixes) or len(frames) != len(accepted):
            issues.append(route+' incomplete frame / mix / queue sequence')
            continue
        n = len(frames)
        phases = [(color, len(list(group))) for color, group in itertools.groupby(f['rgb'] for f in frames)]
        out = report[route] = dict(submitted=n, phases=phases)
        if n != 330:
            strict.append(route+' expected 330 frames')
        if [p[0] for p in phases] != [RED, BLUE, BLACK, GREEN]:
            issues.append(route+' unexpected raw picture order')
        elif any(abs(p[1]-expected) > 6 for p, expected in zip(phases, (90, 90, 75, 75))):
            strict.append(route+' phase length outside six frames')
        if n < 240 or any(m['pcm_nonzero'] != 0 for m in mixes[195:240]):
            issues.append(route+' raw input outside silence requirement [13,16)')
        if n < 240 or any(not (first <= a['ordinal'] < last and a['black'] == a['manual'] == a['muted'] == 1)
                          for a in accepted[195:240]):
            issues.append(route+' incomplete protected coverage [13,16)')
        if not any(m['pcm_nonzero'] == 1 for m in mixes[75:120]) or not any(m['pcm_nonzero'] == 1 for m in mixes[270:315]):
            issues.append(route+' missing raw input before or after mute')
        if 'stop-request' in marks:
            # A normal stop may still hand over what was due when it was asked for:
            # no more than four, all for one due count, and never past its own clock.
            # Both route clocks in this row come from the exact same stop boundary.
            stop = marks['stop-request']
            tail = [a for a in accepted if a['ordinal'] > stop['ordinal']]
            out['at_stop'] = dict(route_clock_us=stop[route+'_us'], before=stop[count], handed_over=len(tail))
            due_at_stop = stop[route+'_us']*FPS//1000000
            final = marks.get('finalized')
            if (stop[count]+len(tail) != n or len(tail) > 4 or any(a['due'] != n for a in tail)
                    or tail and n > due_at_stop
                    or final and any(a['ordinal'] >= final['ordinal'] for a in accepted)
                    or any(f['ordinal'] <= stop['ordinal'] < a['ordinal'] for f, a in zip(frames, accepted))):
                issues.append(route+' submission count mismatch')
            if due_at_stop != 330:
                strict.append(route+' stopped when other than 330 frames were due')
        for i, (f, m, a) in enumerate(zip(frames, mixes, accepted)):
            if not (f['ordinal'] < m['ordinal'] < a['ordinal'] and f[count] == m[count] == i and a[count] == i+1
                    and f['due'] == a['due'] and 1 <= f['due']-i <= 4):
                issues.append(route+' packet sequence mismatch')
                break
            if first <= a['ordinal'] < last:
                if not (a['black'] == a['muted'] == a['manual'] == 1 and f['rgb'] == 0 and m['pcm_nonzero'] == 0):
                    issues.append(route+' unsafe packet after request')
                    break
                if 'first_safe_index' not in out:
                    out.update(first_safe_index=i, nominal_video_seconds=i/FPS,
                               request_to_queue_us=a['us']-start, encoder_counter_at_accept=a['encoder_progress'])
        if 'first_safe_index' not in out:
            issues.append(route+' no protected packet before release')
    return report


if __name__ == '__main__':
    if len(sys.argv) != 2:
        raise SystemExit('Supply the path to sustained-timing.tsv from one isolated rehearsal')
    summary = inspect(read_trace(Path(sys.argv[1])))
    print(json.dumps(summary, indent=2))
    print('Submission trace only. Verify both decoded files, original result and operator controls separately.')
    sys.exit(1 if summary['integrity_or_safety'] or summary['supplemental'] else 0)
