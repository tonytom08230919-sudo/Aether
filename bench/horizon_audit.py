"""Audit the raw long-horizon positions, velocities and softened invariants.

The three runs are the application tree, the application pair loop, and the
separate kick-drift-kick reference in HorizonChecks.cs at half the step.
"""
import argparse
import hashlib
import json
from pathlib import Path
import sys

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from scale_audit import close, gap, need, norm, phase, rms


def conserved(state, masses, soft):
    r, v = state
    kt = .5 * np.dot(masses, np.sum(v*v, axis=1))
    potential = 0.
    # Direct target pairs only once. Tree output has no exact pair Hamiltonian.
    # Evaluating the same softened scalar at each snapshot allows a comparison
    # against both direct runs without treating it as a conserved tree energy.
    for start in range(0, len(masses), 128):
        stop = min(len(masses), start+128)
        d = r[start:stop, None, :] - r[None, start:, :]
        sq = np.einsum('ijk,ijk->ij', d, d)+soft**2
        phi = np.reciprocal(np.sqrt(sq))
        block = stop-start
        phi[:, :block] = np.triu(phi[:, :block], 1)
        potential -= np.dot(masses[start:stop], phi @ masses[start:])
    return (float(kt+potential), float(kt-potential),
            masses @ v, masses @ np.cross(r, v), masses @ r / np.sum(masses))


def distribution(a, b):
    delta = a - b
    n = a.shape[1]
    out = gap(a, b)
    for j, name in enumerate(("Position", "Speed")):
        values = np.sort(norm(delta[j]))
        out[name+"Median"] = float(np.median(values))
        out[name+"P95"] = float(values[int(np.ceil(n*.95))-1])
        out[name+"Relative"] = out[name+"Rms"]/rms(b[j])
    return out


def audit(directory, scale):
    clocks = json.loads((directory/'clocks.json').read_text(encoding='utf-8-sig'))
    rows = []
    need([(t['count'], t['dim']) for t in clocks['logs']] == [(2048, 2), (2048, 3), (6000, 2), (6000, 3)],
         'incomplete set of monitored systems')
    for cfg in clocks['logs']:
        n, dim, h, eps = (cfg[k] for k in ('count', 'dim', 'h', 'epsilon'))
        label = f'{dim}d-{n}'
        need(cfg['seed'] == 42 and h == 1/512 and cfg['theta'] == .55 and eps == .018 and
             cfg['name'] == 'track-'+label+'.bin', label+' initial conditions')
        short = json.loads((scale/f'cluster-{label}.json').read_text(encoding='utf-8-sig'))
        init = phase(short['starts'])
        mass = np.array([b['Mass'] for b in short['starts']])
        stops = [0, short['review']['Steps'], 128, 256, 512, 768, 1024]
        need([t['step'] for t in cfg['times']] == stops and
             all(t['time'] == h*t['step'] for t in cfg['times']), label+' observation epochs')
        path = directory/cfg['name']
        raw = np.fromfile(path, dtype='<f8').reshape(len(stops), 3, n, 2, 3).swapaxes(2, 3)
        need(np.isfinite(raw).all() and all(np.array_equal(init, sample) for sample in raw[0])
             and (dim != 2 or np.count_nonzero(raw[..., 2]) == 0), label+' identity')
        for j, key in enumerate(('tree', 'direct', 'half')):
            close(raw[1, j], phase(short['end'][-1][key]), label+' short replay '+key)
        E0, denom, P0, L0, R0 = conserved(init, mass, eps)
        times = []
        for step, data in zip(stops[1:], raw[1:], strict=True):
            ts = step*h
            conserved_error = []
            for sample in data:
                E, _, P, L, R = conserved(sample, mass, eps)
                conserved_error.append(dict(energy=(E-E0)/denom, momentum=float(norm(P-P0)),
                                            angular=float(norm(L-L0)),
                                            center=float(norm(R-R0-P0*(ts/np.sum(mass))))))
            for exact in conserved_error[1:]:
                need(max(exact['momentum'], exact['angular'], exact['center']) < 1e-10,
                     label+' reference invariant drift at '+str(ts))
            times.append(dict(time=ts, step=step, opening=distribution(data[0], data[1]),
                              resolution=distribution(data[1], data[2]),
                              combined=distribution(data[0], data[2]), checks=conserved_error))
        with path.open('rb') as f:
            sha = hashlib.file_digest(f, 'sha256').hexdigest()
        rows.append(dict(n=n, dim=dim, h=h, soft=eps, theta=cfg['theta'], seed=cfg['seed'], times=times,
                         E0=E0, denominator=denom, sha256=sha))
        print(label, 't =', times[-1]['time'], 'position RMS (tree / step / total)',
              *(f"{times[-1][k]['PositionRms']:.9g}" for k in ('opening', 'resolution', 'combined')), flush=True)
    return dict(passed=True, assembly=clocks['assembly'], rows=rows)


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('directory', type=Path, nargs='?', default=Path('horizon'))
    cli.add_argument('scale', type=Path, nargs='?', default=Path('scale'))
    cli.add_argument('--report', type=Path)
    args = cli.parse_args()
    report = audit(args.directory, args.scale)
    if args.report:
        args.report.write_text(json.dumps(report, indent=2, allow_nan=False)+'\n', encoding='utf-8')
    print('PASS 3 integrators x 4 systems x 7 matched clocks, including exact initial states.')
