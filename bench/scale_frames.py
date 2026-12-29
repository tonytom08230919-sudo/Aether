"""Recompute every published scale / art trial from callbacks and step commits.

Only the Python standard library is required. This measures the application
callback, not display scan-out. The raw traces are retained in the review kit.
"""
from pathlib import Path
import argparse
import json
import math

ART = {
    'bloom': (1, 5, 1024, 3.60), 'silk': (1, 112, 512, .38),
    'lace': (1, 24, 1024, 1.35), 'orbits': (1, 72, 512, .36),
    'encounter': (2, 16000, 256, .15), 'rings': (5, 0, 512, .025),
}
SYSTEMS = {}
for kind, sizes in (('pair', [8, 64, 256, 768, 2048, 6000]), ('tree', [768, 2048, 6000]), ('disc', [6000])):
    for size in sizes:
        SYSTEMS[f'{kind}-{size}'] = (size, 0, 2048 if size <= 128 else 1024 if size <= 512 else 512, .16)
for size in (2048, 10000, 60000):
    SYSTEMS[f'belt-{size}'] = (2, size, 256, .15)


def require(ok, detail):
    if not ok:
        raise ValueError(detail)


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def run(folder, art):
    report = read(folder/'result.json')
    info = read(folder/'scale.json')
    timing = read(folder/'timings.json')
    target = '(2560, 1440)'
    require(report['passed'] and report['run'] == ('artperf' if art else 'stress')
            and report['inputIsolated'] and report['unfocusable'] and report['viewport'] == target,
            'wrong capture '+str(folder))
    require(info['resolution'] == info['client'] == info['texture'] == target and
            info['frequency'] > 0 and info['quality'] == 1 and info['renderer'] == 'forward_plus'
            and info['gpu'] == report['gpu'], 'wrong viewport or renderer')
    layout = ART if art else SYSTEMS
    require(list(layout) == [row['experiment'] for row in info['rows']] and set(timing) == set(layout),
            'missing simulation tier')
    results = []
    for row in info['rows']:
        name = row['experiment']
        intervals = timing[name]
        steps = read(folder/(name+'-steps.json'))
        sources, passive, freq, requested = layout[name]
        h = 1 / freq
        tree = name.startswith(('tree-', 'disc-'))
        count = len(intervals)
        require(row['unchanged'] and row['requested'] == requested and row['h'] == h and
                row['sources'] == sources and row['passive'] == passive and
                row['tree'] == row['quadrupole'] == tree and row['opening'] == (.55 if tree else 0),
                name+' inputs')
        # Cosmos.Draw culls points outside the camera and sends large objects to
        # individual meshes. The physics count above includes all of them.
        batch = row['batched']
        require(type(batch) is int and 0 <= batch <= sources+passive and
                (passive < 10000 or batch > 0), name+' visible point instances')
        if not art:
            require(row['seed'] == 42 and row['planar'] == name.startswith('disc-') and
                    (passive or row['soft'] == .018), name+' initial conditions')
        if tree:
            for label in ('audit', 'finalAudit'):
                a = row[label]
                require(a['Sources'] == a['Targets'] == sources and a['Quadrupole'] and
                        a['Opening'] == .55 and a['RelativeRms'] >= 0 and
                        0 <= a['DeepRefined'] <= a['Refined'] <= sources, name+' force sample')
        require(len(steps) == count == row['frames'] and all(math.isfinite(t) and t > 0 for t in intervals)
                and all(type(s) is int and s >= 0 for s in steps), name+' trace')
        ticks = [t*info['frequency']/1000 for t in intervals]
        require(all(abs(t-round(t)) < 1e-6 for t in ticks) and
                sum(map(round, ticks)) == row['elapsedTicks'], name+' clock')
        actual_time = math.fsum(intervals)/1000
        require(actual_time >= (18 if art else 30) and
                sum(steps) == row['steps'] == row['finalStep']-row['initialStep'] and
                row['initialTime'] == row['initialStep']*h and row['finalTime'] == row['finalStep']*h,
                name+' fixed step accounting')
        ordered = sorted(intervals)

        def pct(p):
            return ordered[math.ceil(count*p)-1]

        actual = h*sum(steps)/actual_time
        values = dict(seconds=actual_time, actual=actual, fps=count/actual_time,
                      median=pct(.50), p95=pct(.95), p99=pct(.99), max=ordered[-1])
        for key, value in values.items():
            require(math.isclose(row[key], value, rel_tol=1e-10, abs_tol=1e-11), name+' '+key)
        pause = row['pauses']
        require(all(1 <= p['frame'] <= count and 0 < p['milliseconds'] < 1000 for p in pause)
                and len({p['frame'] for p in pause}) == len(pause), name+' pause log')
        clock = sim_time = max_gap = 0
        for dt, commits in zip(intervals, steps):
            clock += dt
            sim_time += commits*h
            max_gap = max(max_gap, abs(clock-sim_time*1000/requested))
        relative = abs(actual/requested-1)
        results.append(dict(**values, experiment=name, frames=count, steps=sum(steps), h=h, requested=requested,
                            sources=sources, passive=passive, batched=batch, relative=relative, over16=sum(t>16.7 for t in intervals),
                            over33=sum(t>33.34 for t in intervals), maxGapMs=max_gap, maxBatch=max(steps),
                            advancingFrames=sum(c>0 for c in steps), pauseMs=sum(p['milliseconds'] for p in pause),
                            workingMiB=row['workingMiB'], retained=row['retained'],
                            meetsTarget=pct(.95) <= 16.7 and relative <= .01))
    return {k: v for k,v in info.items() if k != "rows"}, results


def audit(stress, gallery):
    meta, systems = run(Path(stress), False)
    other, art = run(Path(gallery), True)
    require(meta == other, 'display or process configuration changed between runs')
    all_rows = systems+art
    return dict(passed=True, meetsTarget=all(r['meetsTarget'] for r in all_rows),
                frames=sum(r['frames'] for r in all_rows), seconds=sum(r['seconds'] for r in all_rows),
                steps=sum(r['steps'] for r in all_rows), meta=meta, systems=systems, art=art)


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('stress', nargs='?', default='results/stress-1')
    cli.add_argument('art', nargs='?', default='results/artperf-1')
    cli.add_argument('--report', type=Path)
    args = cli.parse_args()
    data = audit(args.stress, args.art)
    for r in data['systems']+data['art']:
        print(f"{r['experiment']:>12} {r['fps']:7.2f} FPS {r['p95']:6.2f} ms "
              f"{r['actual']:9.6f} T/s  {r['relative']:6.3%}  {'OK' if r['meetsTarget'] else 'REVIEW'}")
    if args.report:
        args.report.write_text(json.dumps(data, indent=2, allow_nan=False)+'\n', encoding='utf-8')
    print('PASS', data['frames'], 'intervals and commits. All within timing and speed targets:', data['meetsTarget'])
