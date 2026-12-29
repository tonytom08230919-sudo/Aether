"""Bundle the 18 unmodified Godot camera exports and the local gallery."""
import argparse
import hashlib
import json
import shutil
import struct
import subprocess
import sys
from pathlib import Path
from zipfile import ZipFile, ZIP_STORED, ZIP_DEFLATED

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from Review import ROOT, DIST, EVIDENCE, require, load, digest, seal

ID = 'Aether-v050-壁纸'
ASPECTS = {'large': (3840, 2160, '桌面'), 'portrait': (2160, 3840, '手机'), 'panorama': (5040, 2160, '超宽')}
ART = {
    'bloom': ('日冕花', '把幂律指数从 2 调到 2.09，近心方向就会一点点转动。五条相近的轨道在长曝光中沿花心依次展开。', '从起点观察。只把 p 从 2.09 改为 2，同样的初速度会画出什么？'),
    'silk': ('潮汐纱', '两个略有倾角的粒子束同时出发。内侧的粒子转得更快，同一束里的亮点慢慢拉开。', '缩短轨迹的留存时长，寻找两束粒子的前缘。'),
    'lace': ('共转花结', '参照星每转七圈，内侧的粒子约转十九圈。偏心率从 0.39 到 0.69 的二十三条椭圆在共转视角下织成花结。', '调亮「粒子光点」找出轨迹末端，再换回主星参考系观察。'),
    'orbits': ('琉璃天球', '七十二条空间椭圆共享同一个焦点。环绕观察时，近侧与远侧的弧线不断交错。', '在工作室试试「定格环绕一整圈」，观察不同轨道面的倾角。'),
    'encounter': ('双星潮', '两颗恒星近距离相遇。一万六千颗测试粒子分别受它们的引力，尘盘外缘伸出两条潮汐臂。', '从起点重新播放。留意粒子不反作用于恒星，也不会彼此吸引。'),
    'rings': ('薄暮之环', '斜阳落在巨行星的环面上，行星背后的环段沉入阴影。远处还有一颗卫星。', '在三维镜头中沿着环面缓慢旋转，比较亮面、背光面和投影。')
}


def frame(encoder, src, width, height, preview):
    with src.open('rb') as raw:
        header = raw.read(24)
    require(header[:8] == b'\x89PNG\r\n\x1a\n' and header[12:16] == b'IHDR'
            and struct.unpack('>II', header[16:24]) == (width, height), 'wrong PNG size '+src.name)
    out_w = 896 if height > width else 1800
    cmd = [encoder, '-nostdin', '-hide_banner', '-loglevel', 'error', '-threads', '2', '-xerror',
           '-i', str(src), '-filter_threads', '2', '-vf', f'scale={out_w}:-2:flags=lanczos',
           '-frames:v', '1', '-c:v', 'libwebp', '-quality', '94', '-compression_level', '5',
           '-y', str(preview)]
    subprocess.run(cmd, check=True)
    require(preview.stat().st_size > 8000, 'missing detail '+src.name)
    return dict(width=width, height=height, size=src.stat().st_size, sha256=digest(src),
                preview=preview.name, previewSha256=digest(preview))


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--encoder', type=Path)
    a = cli.parse_args()
    encoder = a.encoder or next((ROOT/'.tools/science/imageio_ffmpeg/binaries').glob('ffmpeg-win-x86_64*.exe'))
    prefix = 'stage5-final-'
    evidence = EVIDENCE/(prefix+'wallpaper')
    evidence.mkdir(exist_ok=True)
    dest = DIST/ID
    dest.mkdir(exist_ok=True)
    files = []
    cards = {}
    hashes = set()
    for aspect, (width, height, title) in ASPECTS.items():
        source = EVIDENCE/(prefix+aspect)
        result = load(source/'result.json')
        require(result['passed'] and result['run']=='plates', 'not an app export')
        records = load(source/'plates.json')
        require([r['Id'] for r in records] == list(ART), 'incomplete plate collection')
        sub = title+f' {width}×{height}'
        (dest/sub).mkdir(exist_ok=True)
        for index, r in enumerate(records, 1):
            p = r['Id']
            name, text, hint = ART[p]
            require(name==r['Title'] and r['Time']==r['Steps']*r['Dt'] and r['view']['Art']['Enabled']
                    and r['count']>=r['sources'] and r['points']>0, 'missing physical data')
            card = cards.setdefault(p, dict(meta=r, text=text, hint=hint, files={}))
            require(card['meta']==r, 'inconsistent source across aspect ratios')
            src = source/(p+'.png')
            row = frame(encoder, src, width, height, evidence/f'{p}-{aspect}.webp')
            row.update(path=f'{sub}/{index:02d} {name}.png', title=title)
            target = dest/row['path']
            shutil.copyfile(src, target)
            require(digest(target)==row['sha256'] and row['sha256'] not in hashes, 'duplicate or stale plate')
            hashes.add(row['sha256'])
            card['files'][aspect] = row
            files.append(target)
    catalog = list(cards.values())
    output = json.dumps(catalog, ensure_ascii=False, indent=2, allow_nan=False)
    page = dest/'打开画廊.html'
    page.write_text((HERE/'Artwork.html').read_text(encoding='utf-8').replace('/*CATALOG*/', output),
                    encoding='utf-8')
    metadata = dest/'拍摄参数.json'
    metadata.write_text(output+'\n', encoding='utf-8')
    files.extend((page,metadata))
    archive = dest.with_suffix('.zip')
    with ZipFile(archive.with_suffix('.tmp'), 'w') as z:
        for path in files:
            z.write(path, 'Aether/'+path.relative_to(dest).as_posix(),
                    compress_type=ZIP_STORED if path.suffix == '.png' else ZIP_DEFLATED)
    with ZipFile(archive.with_suffix('.tmp')) as z:
        require(len(z.namelist())==20 and not z.testzip(), 'incomplete wallpaper ZIP')
        for path in files:
            key='Aether/'+path.relative_to(dest).as_posix()
            require(hashlib.sha256(z.read(key)).hexdigest()==digest(path), 'ZIP bytes differ')
    archive.with_suffix('.tmp').replace(archive)
    seal(archive)
    report=dict(passed=True, photos=len(hashes), images=catalog, sha256=digest(archive), page=digest(page))
    (evidence/'artwork.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print('Verified',len(hashes),'PNG exports and matching ZIP:',archive)


if __name__=='__main__':
    main()
