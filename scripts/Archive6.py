"""Package reproducible evidence for Aether 0.6 without photos, video or binaries."""
import argparse
import hashlib
import json
import re
import runpy
import zipfile
from pathlib import Path, PurePosixPath

SCRIPTS = Path(__file__).resolve().parent
ROOT = SCRIPTS.parent
R = runpy.run_path(str(SCRIPTS / 'Review6.py'))
EV, DELIVERY, APP = R['EV'], R['DELIVERY'], R['APP']
check, read, digest, evidence = (R[k] for k in ('check', 'read', 'digest', 'evidence'))
CORE = evidence('core/artifacts/evidence')
UNPACKED = EV / 'stage6-unpacked'
KIT = ROOT / 'artifacts/Aether-v060-数值复核.zip'


def single(paths):
    item, = paths
    return item


def inventory(final=True):
    """Select explicit data files. Never copy whole app data directories or the tool cache."""
    sources = {}

    def add(name, path):
        normalized = PurePosixPath(name)
        check(str(normalized) == name and not normalized.is_absolute() and '..' not in normalized.parts
              and not re.search(r'[:\\]', name) and name != 'manifest.json', name)
        check(name not in sources and path.is_file() and path.resolve().is_relative_to(ROOT), str(path))
        sources[name] = path

    def include(target, folder, globs='*.json'):
        for pattern in globs.split():
            paths = sorted(folder.glob(pattern))
            check(paths, f'missing {folder}/{pattern}')
            for path in paths:
                add(f'{target}/{path.name}', path)

    add('复核步骤.txt', ROOT / 'docs/复核步骤.txt')
    add('Verify.py', SCRIPTS / 'VerifyReview6.py')
    add('SecondDevice.ps1', SCRIPTS / 'SecondDevice.ps1')
    tools = ('playback_audit collision_audit solution_audit transfer_audit return_audit replay test_replay '
             'direct_audit scale_frames frame_audit scale_audit horizon_audit angle_audit classroom_csv '
             'brush_audit laboratory_reference reference encounter_reference')
    for tool in tools.split():
        add(tool + '.py', ROOT / 'bench' / (tool + '.py'))
    add('requirements.txt', ROOT / 'bench/requirements.txt')

    # Pair history, playhead files, challenge transfers and original collision example.
    for name in ('时间轴 · 合并前回放', '天体观测 · 任意配对'):
        add(f'examples/{name}.aether', APP / 'Examples' / (name + '.aether'))
    for label, name in [('solution', '穿过光环 · 两次尝试'), ('problem', '穿过光环 · 空白题目'),
                        ('example', '相遇与合并 · 双时间线')]:
        add(label + '.aether', APP / 'Examples' / (name + '.aether'))
    for label, name in [('cursor', 'playback/cursor'), ('history', 'history/accepted'),
                        ('shared', 'sharing/accepted'), ('question', 'sharing/question')]:
        add(label + '.aether', evidence(name + '.aether'))
    add('return.aether', single(evidence('solution-reopen/data/Universes').glob('*.aether')))
    include('results/transfer', evidence('transfer'), '*.json narrow-*.aether')
    for name in ('law-interval', 'mixed-interval', 'pair-interval'):
        include(name, CORE / name, 'replay.json *.csv')
    original = single(p for p in CORE.glob('interval-*') if p.is_dir())
    include('interval', original, 'replay.json *.csv')
    include('app-interval', single(p for p in evidence('interval/data/Exports').iterdir() if p.is_dir()),
            'replay.json *.csv')

    # All raw inputs needed for the independent energy, trajectory and classroom calculations.
    include('results/core', CORE)
    for name in ('direct', 'horizon', 'openings'):
        include(name, evidence(name), '*.json *.bin')
    include('scale', evidence('published/scale'))
    for name in ('published', 'win-release', 'portability'):
        include('results/' + name, evidence(name))
    for name in R['DESKTOP'] + R['SMALL']:
        include('results/ui/' + name, evidence(name))
    for name in R['NATIVE']:
        include('results/native/' + name, EV / ('stage6-native-' + name))
    for s in ('', '-small'):
        for name in ('lawlesson', 'classroom', 'laws'):
            include('results/' + name + s, evidence(name + s), '*.csv')
        d = evidence('lawlesson' + s)
        add('results/lawlesson' + s + '/result.json', d / 'result.json')
        add('results/lawlesson' + s + '/brush.aether', single(d.glob('*/Universes/续存 · 手绘一条力曲线*.aether')))
    add('results/manual/report-check.json', evidence('manual/report-check.json'))
    add('results/macOS/structure.json', EV / R['MAC'] / 'structure.json')
    if not final:
        return sources

    m = read(DELIVERY / 'metrics.json')
    reader = read(EV / 'stage6-review-qa/result.json')
    check(not m['preview'] and not reader['preview'] and reader['passed'] and len(reader['records']) == 4
          and reader['sha256'] == m['report']['sha256'] == digest(R['REPORT']), 'report reader checks incomplete')
    for key, item in m['archives'].items():
        check(R['zip_info'](key) == item, 'stale report: ' + key)
    check(len(m['archives']) == 3 and m['uiRebuilt'] == 21, 'delivery coverage')
    add('results/review/result.json', EV / 'stage6-review-qa/result.json')
    include('results/delivery', DELIVERY, 'metrics.json frames.json scale-?.json')
    for n in range(1, m['first'] + 3):
        key = 'perf-' + str(n)
        include('results/' + key, evidence(key), '*.json godot.log')
    for key in m['profiles']:
        include('results/' + key, evidence(key))
    for n in range(1, 4):
        for key in ('stress-', 'artperf-'):
            label = key + str(n)
            include('results/' + label, evidence(label))
    add('results/unpacked/result.json', UNPACKED / 'result.json')
    for name, row in read(UNPACKED / 'result.json')['ui'].items():
        d = UNPACKED / name
        add(f'results/unpacked/{name}/result.json', d / 'result.json')
        if row['fixedCanvas']:
            add(f'results/unpacked/{name}/canvas.cfg', d / 'canvas.cfg')
            add(f'results/unpacked/{name}-native/result.json', UNPACKED / (name+'-native') / 'result.json')
    d = UNPACKED / 'lawlesson'
    include('results/brush-720', d, 'result.json brush.csv')
    add('results/brush-720/brush.aether', single(d.glob('*/Universes/续存 · 手绘一条力曲线*.aether')))
    return sources


def pack():
    sources = inventory()
    check(len({k.casefold() for k in sources}) == len(sources), 'case-insensitive name collision')
    tmp = KIT.with_suffix('.zip.part')
    manifest = {}
    with zipfile.ZipFile(tmp, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for name, path in sorted(sources.items()):
            blob = path.read_bytes()
            if path.suffix in ('.json', '.csv', '.log', '.cfg'):
                check(not re.search(rb'(?i)[A-Z]:[\\/]+(?:users|windows|aether)[\\/]', blob),
                      'unexpected absolute path in ' + name)
            manifest[name] = hashlib.sha256(blob).hexdigest()
            z.writestr('Review/' + name, blob)
        z.writestr('Review/manifest.json', json.dumps(manifest, indent=2, ensure_ascii=False) + '\n')
    with zipfile.ZipFile(tmp) as z:
        expected = set(manifest) | {'manifest.json'}
        check(len(z.namelist()) == len(expected) and set(z.namelist()) == {'Review/'+f for f in expected},
              'archive inventory mismatch')
        check(json.loads(z.read('Review/manifest.json')) == manifest, 'archive manifest mismatch')
        for key, sha in manifest.items():
            check(hashlib.sha256(z.read('Review/' + key)).hexdigest() == sha, 'archive data mismatch ' + key)
    tmp.replace(KIT)
    sha = digest(KIT)
    Path(str(KIT) + '.sha256').write_text(sha + '  ' + KIT.name + '\n', encoding='utf-8')
    R['write'](DELIVERY / 'kit.json', dict(file=KIT.name, bytes=KIT.stat().st_size, sha256=sha,
                                          payloads=len(sources), passed=True))
    print('PASS', KIT, len(sources), 'data and verification files plus manifest,', KIT.stat().st_size, 'bytes')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--list-inputs', action='store_true', help='inspect pre-packaging measurements only')
    if parser.parse_args().list_inputs:
        inputs = inventory(False)
        print(len(inputs), 'inputs,', sum(f.stat().st_size for f in inputs.values()), 'bytes before compression')
    else:
        pack()
