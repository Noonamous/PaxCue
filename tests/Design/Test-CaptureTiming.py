"""In-memory fixtures for the trace reader. These are not Windows test results."""
from pathlib import Path
from runpy import run_path
import unittest

module = run_path(str(Path(__file__).with_name('CaptureTiming.py')))
inspect, waits = module['inspect'], module['waits']


def fixture(lengths=(90, 90, 75, 75), last=0, stop_us=22005000):
    rows = []
    state = dict.fromkeys(module['COLUMNS'], -1)
    state.update(black=0, manual=0, muted=0, gate_rev=0, recorded=0, streamed=0, processors=6)

    def mark(step, **fields):
        rows.append(dict(state, step=step, us=now, scenario_us=now, record_us=now, stream_us=now, **fields))

    now = 0
    for action in ('stream-start', 'record-start', 'scheduled', 'wait'):
        mark(action)
    for phase, (color, n) in enumerate(zip((0xff0000, 255, 0, 0xff00), lengths)):
        if phase == 1:
            mark('blue-request')
            mark('published')
            mark('blue-return')
        if phase == 2:
            mark('protect-request')
            state.update(manual=1, muted=1, gate_rev=1)
            mark('manual-mute')
            state.update(black=1)
            mark('published')
            mark('black-return')
            mark('protected')
        if phase == 3:
            mark('release-request')
            state.update(black=0, manual=0, muted=0, gate_rev=2)
            mark('manual-release')
            mark('restored')
        for k in range(n):
            if phase == 3 and k == n-last:
                # The rest was due at the stop and is handed over right after it.
                now = stop_us
                mark('stop-request')
            if state['recorded'] == 1:
                now = 100000
                mark('resume', delay_done=1)
            if not (phase == 3 and k >= n-last):
                now = (state['recorded']+1)*1000000//15
            for prefix, key in [('record','recorded'),('stream','streamed')]:
                # Deliberately identical microseconds exercise row ordering.
                due = sum(lengths) if phase == 3 and k >= n-last else state[key]+1
                mark(prefix+'-frame', due=due, rgb=color)
                mark(prefix+'-mix', pcm_nonzero=int(phase != 2))
                state[key] += 1
                mark(prefix+'-accepted', due=due)
    if not last:
        now = max(now, stop_us)
        mark('stop-request')
    mark('finalized')
    return rows


class Timing(unittest.TestCase):
    def test_nominal(self):
        data = inspect(fixture())
        self.assertEqual(data['integrity_or_safety']+data['supplemental'], [])
        for name in ('record','stream'):
            self.assertEqual(data[name]['first_safe_index'],180)

    def test_original_lengths_and_late_window_are_rejected(self):
        # Counts from the original incident. The command timestamps in this model
        # are hypothetical, since the earlier binary did not measure them.
        for lengths in [(125,78,77,63),(125,79,76,63)]:
            data = inspect(fixture(lengths))
            self.assertTrue(any('[13,16)' in issue for issue in data['integrity_or_safety']))
            # Two counts, two phase lengths, and since the normal-stop rule two late stops.
            self.assertEqual(len(data['supplemental']),6)

    def test_corruption(self):
        for step,key,value in [('record-mix','pcm_nonzero',1),('stream-frame','rgb',1),
                               ('stream-accepted','streamed',9),('manual-mute','muted',0),
                               ('protected','gate_rev',9),('protected','manual',0),
                               ('record-accepted','due',500),('finalized','step','failure')]:
            with self.subTest(step=step,field=key):
                rows=fixture()
                begin=next(i for i,r in enumerate(rows) if r['step']=='protect-request')
                target=next(row for row in rows[begin:] if row['step']==step)
                self.assertNotEqual(target[key],value)
                target[key]=value
                self.assertTrue(inspect(rows)['integrity_or_safety'])

    def test_incomplete_window_even_with_silent_pcm(self):
        for route in ('record','stream'):
            for index in (195,217,239):
                with self.subTest(route=route, index=index):
                    rows=fixture()
                    [r for r in rows if r['step']==route+'-accepted'][index]['black']=0
                    self.assertIn(route+' incomplete protected coverage [13,16)',inspect(rows)['integrity_or_safety'])

    def test_missing(self):
        for step in ('stream-start','manual-mute','published','release-request','record-frame','stream-mix','resume'):
            with self.subTest(step=step):
                self.assertTrue(inspect([r for r in fixture() if r['step']!=step])['integrity_or_safety'])

    def test_short_duration_is_separate(self):
        data=inspect(fixture((90,90,75,74)))
        self.assertEqual(data['integrity_or_safety'],[])
        self.assertEqual(len(data['supplemental']),2)

    def test_last_frames_at_the_stop(self):
        for last in (1, 2, 3, 4):
            with self.subTest(last=last):
                data = inspect(fixture(last=last))
                self.assertEqual(data['integrity_or_safety']+data['supplemental'], [])
                self.assertEqual(data['stream']['at_stop'], dict(route_clock_us=22005000, before=330-last, handed_over=last))
        # Five at once, a frame that was not due yet, and one that is not counted.
        self.assertIn('record submission count mismatch', inspect(fixture(last=5))['integrity_or_safety'])
        self.assertIn('record submission count mismatch', inspect(fixture(last=1, stop_us=21990000))['integrity_or_safety'])
        rows = fixture(last=1)
        next(r for r in rows if r['step'] == 'stop-request')['streamed'] = 330
        self.assertIn('stream submission count mismatch', inspect(rows)['integrity_or_safety'])

    def test_no_grace_or_split_submission_at_stop(self):
        for route in ('record', 'stream'):
            rows = fixture(last=1)
            mark = next(row for row in rows if row['step'] == 'stop-request')
            mark[route+'_us'] = 21999999
            data = inspect(rows)
            self.assertIn(route+' submission count mismatch', data['integrity_or_safety'])
            self.assertEqual(data['supplemental'], [route+' stopped when other than 330 frames were due'])
        rows = fixture(last=1)
        first = next(i for i, row in enumerate(rows) if row['step'] == 'stop-request')
        rows[first], rows[first+1] = rows[first+1], rows[first]
        self.assertIn('record submission count mismatch', inspect(rows)['integrity_or_safety'])
        rows = fixture(last=1)
        rows[-1], rows[-2] = rows[-2], rows[-1]
        self.assertIn('stream submission count mismatch', inspect(rows)['integrity_or_safety'])

    def test_stop_outside_the_window(self):
        for at in (21999999, 22066667):
            self.assertEqual(len(inspect(fixture(last=1, stop_us=at))['supplemental']), 2)
        for at in (22000000, 22066666):
            self.assertEqual(inspect(fixture(last=1, stop_us=at))['supplemental'], [])

    def test_completion_bounds(self):
        events=[dict(us=t,scenario_us=t,step=s,delay_done=d,pool_pending=0,pool_threads=6)
                for t,s,d in [(0,'wait',0),(140000,'record-frame',0),
                              (180000,'stream-frame',1),(270000,'resume',1)]]
        span,=waits(events)
        self.assertEqual(span['pending_beyond_100ms_us'],40000)
        self.assertEqual(span['completed_before_resume_us'],90000)


if __name__ == '__main__':
    unittest.main(verbosity=2)
