"""Run from the extracted Review directory, with optional NumPy and SciPy checks."""
import argparse
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import shutil
import subprocess
import sys
import tempfile

BASE = Path(__file__).resolve().parent


def need(ok, reason):
    if not ok:
        raise ValueError(reason)


def read(file):
    return json.loads((BASE / file).read_bytes())


def check_files():
    entries = read('manifest.json')
    need(len(entries) == len({name.casefold() for name in entries}), 'ambiguous archive entry')
    for name, expected in entries.items():
        path = PurePosixPath(name)
        item = BASE / name
        need(not path.is_absolute() and '..' not in path.parts and '\\' not in name and ':' not in name
             and name == str(path) and item.resolve().is_relative_to(BASE), 'unsafe filename')
        with item.open('rb') as f:
            need(hashlib.file_digest(f, 'sha256').hexdigest() == expected, 'file differs: ' + name)
    print('PASS', len(entries), 'manifest hashes', flush=True)
    return len(entries)


def review():
    m = read('results/delivery/metrics.json')
    unpacked = read('results/unpacked/result.json')
    qa = read('results/review/result.json')
    published = read('results/published/result.json')
    mac = read('results/macOS/structure.json')
    tests = read('results/core/tests.json')
    win = 'Aether-v060-Windows-x64'
    need(m['version'] == '0.6.0' and not m['preview'] and not qa['preview'] and qa['passed']
         and qa['sha256'] == m['report']['sha256'] and len(qa['records']) == 4, 'report mismatch')
    need(unpacked['passed'] and unpacked['rebuilt'] and m['archives'][win]['sha256'] == unpacked['binary']
         and m['archives'][win + '-source']['sha256'] == unpacked['source']
         and mac['structurePassed'] and mac['sha256'] == m['archives']['Aether-v060-macOS-arm64-test']['sha256']
         and mac['sharedCoreSha256'] == m['assembly'] == published['assembly'], 'archive mismatch')
    need(published['passed'] and published['matched'] == m['examples'] == mac['examples']
         and tests['passed'] == published['checks'] == unpacked['core'] == m['tests'] == len(tests['reports'])
         and not tests['failed'] and all(r['ok'] for r in tests['reports']), 'core checks')
    need(len(m['gui']) == 43 and m['uiRebuilt'] == len(unpacked['ui']) == 21, 'workflow count')
    counts = [0, 0]
    for name, expected in m['gui'].items():
        row = read(f'results/ui/{name}/result.json')
        need(row['passed'] and row['inputIsolated'] and row['unfocusable'] and row['run'] == expected['mode']
             and row['viewport'] == expected['render'] and row['native'] == expected['native']
             and len(row['checks']) == expected['count'], 'workflow ' + name)
        counts[name.endswith('-small')] += len(row['checks'])
    need(counts == [m['desktop'], m['small']], 'window totals')
    need(len(m['native']['windows']) == 6 and m['native']['ruler'] == read('results/native/playback/ruler.json'),
         'native playback')
    for name, expected in m['native']['windows'].items():
        row = read(f'results/native/{name}/result.json')
        need(row['passed'] and not row['canvas'] and row['inputIsolated'] and row['unfocusable']
             and row['viewport'] == row['native'] == expected['size'] and len(row['checks']) == expected['checks'],
             'native case ' + name)
    for name, expected in unpacked['ui'].items():
        for suffix, size in (('', 'viewport'), ('-native' if expected['fixedCanvas'] else '', 'nativeViewport')):
            row = read(f'results/unpacked/{name}{suffix}/result.json')
            need(row['passed'] and row['inputIsolated'] and row['unfocusable']
                 and row['viewport'] == expected[size] and len(row['checks']) == expected['count'], name + suffix)
    print('PASS', m['tests'], 'core tests,', sum(counts), 'UI checks,', len(unpacked['ui']), 'extracted app cases')
    return m


class Runner:
    def __init__(self, out):
        self.out = out
        self.passed = []

    def run(self, label, script, *args, science=False, result=None):
        # Never write into the measurement directories. Script path, report and inputs are explicit.
        target = self.out / (label + '.json') if not result else self.out / 'artifacts/evidence' / result
        cmd = [sys.executable] + ([] if science else ['-I']) + ['-B', '-X', 'utf8', str(BASE / (script + '.py')), *args]
        if not result:
            cmd += ([str(target)] if script == 'scale_audit' else ['--report', str(target)])
        environment = {**os.environ, 'OPENBLAS_NUM_THREADS': '1', 'OMP_NUM_THREADS': '1'}
        proc = subprocess.run(cmd, cwd=self.out if result else BASE, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                              text=True, encoding='utf-8', errors='replace', env=environment)
        if proc.returncode:
            raise RuntimeError(label + ' failed\n' + proc.stdout[-2600:])
        row = read(target)
        need(row['passed'], label)
        self.passed.append(label)
        print('PASS', label, flush=True)
        return row

    def replay(self):
        timing = self.run('playback', 'playback_audit', 'examples', 'cursor.aether')
        recorded = read('results/ui/playback/independent.json')
        need(timing['sha256'] == recorded['sha256'] and len(timing['negative']) == 10
             and timing['sample']['step'] == 400 and timing['saved']['step'] == recorded['saved']['step']
             and timing['pair']['samples'] == 192, 'timeline measurements')
        for name in ('example', 'history'):
            self.run(name, 'collision_audit', name + '.aether', '--negative')
        for name, question in [('solution', 'problem'), ('shared', 'question')]:
            self.run(name, 'solution_audit', name + '.aether', '--question', question + '.aether', '--negative')
        self.run('return', 'return_audit')
        self.run('transfer', 'transfer_audit')
        for key in ('interval', 'mixed-interval', 'law-interval', 'pair-interval', 'app-interval'):
            row = self.run(key, 'replay', key)
            if key == 'pair-interval':
                need(row['segments'] == row['half_step_checks'] == 2 and row['observations'] == 735, 'pair coverage')
        bad = self.run('invalid-intervals', 'test_replay', 'interval', '--mixed', 'mixed-interval')
        need(len(bad['rejected']) == 25, 'invalid interval coverage')
        self.run('classroom', 'classroom_csv', '--catalog', 'results/core/lab-catalog.json')
        self.run('direct', 'direct_audit', 'direct')

    def measurements(self, metrics):
        self.run('brush', 'brush_audit')
        frames = self.run('frames', 'frame_audit')
        need(frames == read('results/delivery/frames.json'), 'recomputed frame data differs')
        totals = [0, 0]
        for i in range(1, 4):
            data = self.run(f'scale-{i}', 'scale_frames', f'results/stress-{i}', f'results/artperf-{i}')
            need(data == read(f'results/delivery/scale-{i}.json'), 'recomputed scene timings differ')
            rows = data['systems'] + data['art']
            need(len(rows) == 19, 'scene coverage')
            totals[0] += sum(int(r['meetsTarget']) for r in rows)
            totals[1] += data['frames']
        need(totals == [metrics['perf']['passing'], metrics['perf']['count']], 'frame totals')
        print('Recomputed', totals[1], 'frame intervals,', totals[0], '/ 57 scenes met both targets.')
        return totals

    def science(self):
        measurements = self.out / 'artifacts/evidence'
        measurements.mkdir(parents=True)
        for key in ('numerical', 'encounter-refine', 'lab-catalog', 'force-review', 'velocity-study'):
            shutil.copyfile(BASE / 'results/core' / (key + '.json'), measurements / (key + '.json'))
        for tool, filename in [('reference', 'convergence'), ('laboratory_reference', 'lab-reference'),
                               ('encounter_reference', 'encounter-reference')]:
            self.run(tool, tool, science=True, result=filename + '.json')
        self.run('cluster', 'scale_audit', 'scale', science=True)
        self.run('horizon', 'horizon_audit', 'horizon', 'scale', science=True)
        self.run('opening', 'angle_audit', 'openings', 'horizon', science=True)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--science', action='store_true', help='also run the NumPy and SciPy reference calculations')
    cli.add_argument('--report', type=Path, help='save a summary at a new path')
    args = cli.parse_args()
    if args.report and args.report.exists():
        cli.error('use a new report filename')
    n = check_files()
    metadata = review()
    with tempfile.TemporaryDirectory(prefix='Aether060-') as directory:
        runner = Runner(Path(directory))
        runner.replay()
        totals = runner.measurements(metadata)
        if args.science:
            runner.science()
        if args.report:
            result = dict(passed=True, version=metadata['version'], manifest=n, science=args.science,
                          checks=runner.passed, metBoth=totals[0], scenes=57, frames=totals[1])
            with args.report.open('x', encoding='utf-8') as out:
                json.dump(result, out, ensure_ascii=False, indent=2)
                out.write('\n')
        print('PASS', len(runner.passed), 'independent checks, extended science:', args.science)


if __name__ == '__main__':
    main()
