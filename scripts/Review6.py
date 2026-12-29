"""Verify 0.6 release evidence, and make a self-contained interactive report.
Run with --preview to exercise the reader before device timings are complete.
The final report requires the archived, independently rebuilt source as well.
"""
import argparse
import base64
import hashlib
import json
import re
import runpy
import statistics
import struct
import zipfile
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
SCRIPT=ROOT/'scripts'
DIST=ROOT/'dist'
EV=ROOT/'artifacts/evidence'
APP=DIST/'Aether-v060'
MAC='Aether-v060-macOS-arm64-test'
WIN='Aether-v060-Windows-x64'
PRE=EV/'stage6-preview'
DELIVERY=EV/'stage6-delivery'
REPORT=DIST/'Aether-v060-验收报告.html'
DESKTOP=('playback workspace observer restore6 cursor-reopen output scale art sharing restore5 solution-reopen '
         'laws lawlesson restore4 lesson-reopen classroom guide history restore3 reopen builder flow compatibility '
         'interval physics lab compare screens particles').split()
SMALL=[name+'-small' for name in 'playback workspace observer restore6 scale art sharing classroom laws lawlesson guide history builder interval'.split()]
NATIVE='playback workspace observer restore6 saved guide'.split()
MODES={'cursor-reopen':'restore6','output':'export','solution-reopen':'restore5','lesson-reopen':'restore4','reopen':'restore3'}
GALLERY=[
    ('工作台','guide/01-start','左侧选择天体，右侧查看属性和新手引导。星空保留深色，操作区使用浅色背景。'),
    ('拖动回看','playback/02-held','金色圆点表示手柄，细竖线是事件。按住时同步查看当时的天体，松手暂停。'),
    ('修改过去','playback/05-decision','此时原记录还在。可以返回表单、改写后续，或把这次修改放在新分支里。'),
    ('自动暂停','workspace/03-stop','可以选择步号、模拟时刻或轨道事件。多组实验可指定某组，或允许任意一组触发。'),
    ('快速查找','observer/01-quick','按 Ctrl+K 查找操作、示例和参数。输入 #编号 可以直接选中天体。'),
    ('跟踪天体','observer/04-watching','选中任意一对后，所有相对观测统一使用这两个编号。切换参照不会改变天体受力。'),
    ('平行对照','observer/06-powers','调整四组指数，或指定天体施加小幅的位置或速度扰动。创建前可以检查各组参数。'),
    ('收藏馆','restore6/03-examples','保存时同时保留回放位置和原始记录。点击「示例」可找到这次新增的两份工程。'),
    ('小窗口','observer-small/02-pair','最小窗口下的观测台。通过名称和编号选择对象，也可以只看一次瞬时读数。')
]


def check(test,reason):
    if not test:
        raise ValueError(reason)


def read(file):
    return json.loads(Path(file).read_bytes())


def write(file,data):
    file.parent.mkdir(exist_ok=True,parents=True)
    file.write_text(json.dumps(data,ensure_ascii=False,indent=2,allow_nan=False)+'\n',encoding='utf-8')


def digest(file):
    with Path(file).open('rb') as stream:
        return hashlib.file_digest(stream,'sha256').hexdigest()


def evidence(label):
    return EV/('stage6-final-'+label)


def valid(label):
    d=read(evidence(label)/'result.json')
    check(d['passed'],label)
    return d


def picture(item):
    title,key,caption=item
    path=evidence(key+'.png')
    raw=path.read_bytes()
    check(raw[:8]==b'\x89PNG\r\n\x1a\n',key)
    w,h=struct.unpack('>II',raw[16:24])
    check((w,h)==((1000,660) if '-small/' in key else (1600,900)),f'{key} {w}x{h}')
    return dict(name=title,caption=caption,width=w,height=h,src='data:image/png;base64,'+base64.b64encode(raw).decode('ascii'))


def windows():
    out={}
    for name in DESKTOP+SMALL:
        row=valid(name)
        view=(1000,660) if name in SMALL or name=='screens' else (1440,880) if name=='output' else (1440,900) if 'reopen' in name else (1600,900)
        mode=MODES.get(name,name.removesuffix('-small'))
        check(row["run"]==mode and row["viewport"]==str(view) and row["inputIsolated"] and row["unfocusable"] and
              row["renderer"]=='forward_plus' and row["checks"],"incomplete GUI "+name)
        check(not re.search('^ERROR:|^WARNING:|CHECK FAILED|Unhandled exception',
                           (evidence(name)/'godot.log').read_text(encoding='utf-8-sig'),re.M),'unexpected log '+name)
        out[name]=dict(mode=mode,count=len(row['checks']),native=row['native'],render=row['viewport'])
    for label in ('playback','playback-small'):
        mark=read(evidence(label)/'compare.json')
        check(not mark.pop('shared') and all(mark.values()),'stored collision state')
        t=read(evidence(label)/'ruler.json')
        check(t['steps']==3200 and t['branches']==16 and t['samples']==len(t['ms'])==36 and t['max']==max(t['ms'])
              and t['median']==sorted(t['ms'])[18] and t['p95']==sorted(t['ms'])[34] and min(t['ms'])>0,'scrub timings')
    check(len([k for k in valid('compatibility')['checks'] if k.startswith('open original v0.')])==5,'prior releases')
    return out


def native_windows():
    out={}
    for key in NATIVE:
        root=EV/('stage6-native-'+key)
        row=read(root/'result.json')
        check(row['passed'] and row['checks'] and row['run']==('restore6' if key=='saved' else key)
              and row['inputIsolated'] and row['unfocusable'] and row['renderer']=='forward_plus'
              and row['viewport']==row['native'] and not row['canvas'],'native '+key)
        out[key]=dict(size=row['viewport'],checks=len(row['checks']))
    t=read(EV/'stage6-native-playback/ruler.json')
    check(t['steps']==3200 and t['branches']==16 and t['samples']==len(t['ms'])==36
          and t['median']==sorted(t['ms'])[18] and t['p95']==sorted(t['ms'])[34]
          and t['max']==max(t['ms']) and min(t['ms'])>0,'native scrub timings')
    return dict(windows=out,ruler=t)


def zip_info(name):
    f=DIST/(name+'.zip')
    sha=digest(f)
    check(Path(str(f)+'.sha256').read_text().strip()==sha+'  '+f.name,'stale digest '+name)
    return dict(bytes=f.stat().st_size,sha256=sha)


def archives(published,preview):
    info={MAC:zip_info(MAC)}
    structure=read(EV/MAC/'structure.json')
    check(structure['structurePassed'] and structure['version']=='0.6.0' and structure['architecture']=='arm64' and
          structure['sha256']==info[MAC]['sha256'] and structure['sharedCoreSha256']==published['assembly'] and
          structure['examples']==published['matched'] and structure['arm64BinariesChecked']>=10,'Mac packaging')
    with zipfile.ZipFile(DIST/(MAC+'.zip')) as z:
        check(z.testzip() is None,'Mac archive')
        for name in ('快速开始.txt','实验手册.html','collision_audit.py','solution_audit.py','replay.py','Portability/reference.json','Portability/continuation.aether'):
            check(z.read('Aether/'+name)==(APP/name).read_bytes(),'shared file differs '+name)
        check(z.read('Aether/Mac.command')==(SCRIPT/'Mac.command').read_bytes().replace(b'\r\n',b'\n'),'Mac verification script')
    if preview:
        return info,{}
    info.update({key:zip_info(key) for key in (WIN,WIN+'-source')})
    results=read(EV/'stage6-unpacked/result.json')
    check(results['binary']==info[WIN]['sha256'] and results['source']==info[WIN+'-source']['sha256'] and
          results['passed'] and results['rebuilt'] and results['core']==published['checks'] and len(results['ui'])==21,
          'unpacked release or rebuilt source')
    for key in ['compatibility','playback','restore6','cursor-reopen','workspace','observer','restore5','solution-reopen']:
        check(results['ui'][key]['count']>=5,'missing release test '+key)
    with zipfile.ZipFile(DIST/(WIN+'.zip')) as z:
        expected={'Aether/'+p.relative_to(APP).as_posix():p for p in APP.rglob('*') if p.is_file()}
        check(len(z.namelist())==len(expected) and set(z.namelist())==set(expected),'Windows inventory')
        check(all(z.read(k)==p.read_bytes() for k,p in expected.items()),'Windows binary mismatch')
    with zipfile.ZipFile(DIST/(WIN+'-source.zip')) as z:
        names=z.namelist()
        check(len(set(names))==len(names) and not any('/.cache/' in k or '/.godot/' in k for k in names),'source inventory')
        for key in names:
            check(key.startswith('Aether/') and '..' not in key.split('/') and z.read(key)==(ROOT/key[7:]).read_bytes(), 'source mismatch '+key)
        for key in ('core/Playback.cs','engine/PlaybackPanel.cs','engine/PairPanel.cs','bench/playback_audit.py','engine/WorkspaceTest.cs','docs/第六阶段交接.md','scripts/Review6.py'):
            check('Aether/'+key in names,key)
    return info,results


def performance(first,profiles):
    frame=runpy.run_path(str(ROOT/'bench/frame_audit.py'))
    scale=runpy.run_path(str(ROOT/'bench/scale_frames.py'))
    frames=frame['audit'](evidence,first,profiles)
    series=[scale['audit'](evidence('stress-'+str(i)),evidence('artperf-'+str(i))) for i in range(1,4)]
    check(len({str(s['meta']) for s in series})==1,'inconsistent display or host')
    rows=[]
    for k in ('systems','art'):
        for group in zip(*(record[k] for record in series)):
            check(len(set(t['experiment'] for t in group))==1,'scene order')
            rows.append(dict(name=group[0]['experiment'],p95=max(t['p95'] for t in group),
                             longest=max(t['max'] for t in group),over=sum(t['over16'] for t in group),
                             actual=statistics.median(t['actual'] for t in group),requested=group[0]['requested'],
                             ok=sum(t['meetsTarget'] for t in group)))
    check(len(rows)==19,'system and art coverage')
    write(DELIVERY/'frames.json',frames)
    for i,s in enumerate(series,1):
        write(DELIVERY/f'scale-{i}.json',s)
    return dict(gpu=series[0]['meta']['gpu'],frames={k:frames['runs'][k] for k in frames['accepted']},
                stress=rows,passing=sum(t['ok'] for t in rows),
                count=sum(s['frames'] for s in series),seconds=sum(s['seconds'] for s in series))

def collect(preview=False,first=1,profile_count=1):
    core=evidence('core/artifacts/evidence')
    tests=read(core/'tests.json')
    published=valid('published')
    check(tests['passed']==published['checks']==len(tests['reports']) and published['checks']>=150 and
          tests['failed']==0 and all(r['ok'] for r in tests['reports']),'source and release tests')
    check(digest(APP/'data_Aether_windows_x86_64/Aether.Physics.dll')==published['assembly'],'shipping assembly')
    check(published['impacts']==1024 and published['scale'] and len(published['matched'])==10 and
          published['matched']=={p.name:digest(p) for p in (APP/'Examples').glob('*.aether')},'matched archives')
    check((APP/'快速开始.txt').read_bytes()==(ROOT/'docs/快速开始.txt').read_bytes(),'outdated help')
    for name in ('collision_audit.py','solution_audit.py','replay.py'):
        check((APP/name).read_bytes()==(ROOT/'bench'/name).read_bytes(),'shipping '+name)
    for name in ('studio','laws','encounter','playback'):
        check(read(evidence('win-release')/(name+'.json'))['passed'],'portable '+name)
    for name in ('pair-replay','mixed-replay','law-replay','interval-review','interval-negative','collision-review',
                 'lab-reference','solution-review','playback','studio','impact-sweep'):
        check(read(core/(name+'.json'))['passed'],'core '+name)
    check(len(valid('win-release')['observations'])==20,'portability')
    timeline=read(evidence('playback')/'independent.json')
    plot=read(evidence('playback')/'chart.json')
    model=runpy.run_path(str(ROOT/'bench/playback_audit.py'))
    calc={}
    retrieved=model['audit'](APP/'Examples',evidence('playback')/'cursor.aether',calc)
    check(json.loads(json.dumps(retrieved))==timeline and calc==plot,'offline replay differs')
    check(len(plot['frames'])==1281 and len(plot['frames'][646])==3 and len(plot['frames'][647])==2 and
          len(plot['pair'])==192 and len(timeline['negative'])==10,'chart series')
    obs=read(core/'pair-replay.json')
    lab=read(core/'lab-reference.json')
    manual=read(evidence('manual')/'report-check.json')
    check(manual['passed'] and not manual['review'] and manual['sha256']==digest(APP/'实验手册.html') and
          len(manual['records'])==4 and all(r['terms']==106 and r['offline'] and not r['errors'] for r in manual['records']),'handbook QA')
    check(lab['readings']==129276 and len(lab['runs'])==84 and obs['observations']==735 and obs['segments']==2,'science')
    for mode in ('interval','history','sharing'):
        check(read(evidence(mode)/'independent.json')['passed'],'app '+mode)
    transfer=valid('transfer')
    direct=valid('direct')
    horizon=valid('horizon')
    check(len(direct['profiles'])==5 and len(horizon['rows'])==4 and
          all(t['assembly'].lower()==published['assembly'] for t in (direct,horizon,transfer)),'solver assembly')
    gui=windows()
    info,unpacked=archives(published,preview)
    profiles=['profile']+['profile-'+str(i) for i in range(2,profile_count+1)]
    perf={}
    if not preview:
        openings=valid('openings')
        check(openings['assembly'].lower()==published['assembly'],'opening scan assembly')
        perf=performance(first,profiles)
    return dict(version='0.6.0',preview=preview,first=first,profiles=profiles,tests=tests['passed'],
                assembly=published['assembly'],examples=published['matched'],archives=info,gui=gui,native=native_windows(),
                desktop=sum(gui[m]['count'] for m in DESKTOP),small=sum(gui[m]['count'] for m in SMALL),
                gpu=valid('playback')['gpu'],ruler=read(evidence('playback')/'ruler.json'),
                uiRebuilt=len(unpacked.get('ui',{})),timeline=timeline,intervalRows=obs['observations'],
                pairChecks=obs['half_step_checks'],directSteps=direct['states'],directMax=direct['maxRelative'],perf=perf)


def scene_name(key):
    artwork = {'bloom':'日冕花', 'silk':'潮汐纱', 'lace':'共转花结',
               'orbits':'琉璃天球', 'encounter':'双星潮', 'rings':'薄暮之环'}
    if key in artwork:
        return artwork[key]
    label, size = key.split('-')
    return {'pair':'逐对', 'tree':'树近似', 'disc':'平面树近似', 'belt':'双星测试粒子'}[label] + f' · {int(size):,}'


def display(m):
    plot=read(evidence('playback')/'chart.json')
    ui=m['gui']
    sample=m['timeline']['sample']
    saved=m['timeline']['saved']
    pair=m['timeline']['pair']
    times=m['ruler']
    direct=m['native']['ruler']
    native=m['native']['windows']
    check(m['desktop']>0 and m['small']>0,'window checks')
    stats=[
        ('核心检查',str(m['tests'])+' / '+str(m['tests']),'源码和 Windows 发行物分别执行'),
        ('窗口流程',str(len(ui))+' 组',f"{m['desktop']+m['small']:,} 个检查点，含最小窗口"),
        ('工程兼容','0.1 – 0.5','五版原始存档可读取并续算'),
        ('完整分支列表',str(times['samples'])+' 次拖动','已有 16 条分支，回看后条数不变')]
    details=[
        dict(title='回溯与观测',cols=['验证项目','实际操作','结果'],rows=[
            ['合并回放','拖到第 646 步，再向前一步','3 颗变成 2 颗。回到之前仍可看到原来的 3 颗。'],
            ['另存回放',f"在第 {saved['step']} 步保存并独立重开",f"与第 {sample['step']} 步示例保留同一份 1,280 步记录。两份都只有一条时间线。"],
            ['连续拖动','3,200 步记录，16 条保留分支',f"松手至定位完成的中位数 {times['median']:.1f} ms，P95 为 {times['p95']:.1f} ms。"],
            ['原生窗口复测',f"实际窗口 {native['playback']['size']}，同一套操作",f"另测 36 次。中位数 {direct['median']:.1f} ms，P95 为 {direct['p95']:.1f} ms。"],
            ['快速改向','在 256 颗天体的星团中连续拖动','仅最后一次定位生效。按 Esc 可取消，拖回合并前可恢复跟随。'],
            ['自动暂停','A 组忽略接触，其余组允许合并','选任意组时 B 组触发暂停。仅选 A 时回放到末尾。'],
            ['天体观测','独立复算 #4 相对 #3 的位置和速度',f"共 {pair['samples']} 组。位置、速度差向量的模长，按各自内部单位计，最大数值为 {pair['vectorError']:.2e}。"],
            ['切换观测对象','独立复算两段观测记录',f"核对 {m['intervalRows']} 行采样，含 {m['pairChecks']} 组半步长终点对照。"],
            ['异常输入','改动时刻、编号、终点或观测值等','独立核对程序识别出 10 类改动。']
        ],note='两轮拖动耗时均来自本机隐藏窗口的双天体实验，包含帧调度时间。长时段、大星团或自定义定律的定位可能更慢。'),
        dict(title='程序与存档',intro=[
             f"Windows x64 在 {m['gpu']} 上运行。桌面组 {len(DESKTOP)} 个流程共 {m['desktop']} 个检查点。最小窗口复测 {len(SMALL)} 个流程共 {m['small']} 个检查点。",
             f"另用系统实际分配的窗口复测 {len(native)} 个流程，共 {sum(v['checks'] for v in native.values())} 个检查点，单独统计。",
             '界面检查用独立资料目录和隔离输入。部分大窗口受桌面限制，采用指定尺寸渲染。下表分别列出渲染画面与系统窗口，尺寸单位为像素。'],
             cols=['流程','检查点','渲染画面','系统窗口'],
             rows=[[name,row['count'],row['render'],row['native']] for name,row in ui.items()],
             note='收藏、星标与新生成的工程仅写入测试目录。线上服务和个人存档没有参与检查。'),
        dict(title='数值复核',intro=[
             '10 个示例由发行物中的物理库重新生成后，文件摘要与交付版本一一相符。另做 1,024 组接触检查。经典实验与定律课堂覆盖 84 组、129,276 个读数。',
             f"逐对积分在五种处理器配置下各核对 {m['directSteps']:,} 个天体步，独立能量复核的最大相对差为 {m['directMax']:.2e}。二维和三维星团在 7 个时刻比较树近似、逐对与半步长结果。",
             '内置太阳系是教学模型。回放按实际计算步展示，近心、近遇或接触等事件可能发生在两步之间。不同积分步长和近似选项会影响结果。'])]
    if m['perf']:
        perf=m['perf'];times=perf['frames']
        frame_names=['四组对照 · 1','四组对照 · 2','四组对照 · 3','分屏','相图','位置差']
        frame_rows=list(zip(frame_names,times.values(),strict=True))
        peak_name, peak=max(frame_rows,key=lambda row:row[1]['longest'])
        details.append(dict(title='2560 × 1440 性能',intro=[
            '使用真实渲染的窗口回调间隔和每帧完成的物理步计时。P95 表示 95% 的回调间隔不超过这一数值。目标为 P95 ≤ 16.7 ms，实际模拟推进倍率与要求相差不超过 1%。',
            '四组同步对照连续测试三轮，每轮 60 秒。长历史下的分屏、相图和位置差各测 35 秒。',
            f"这六次测量中最长的帧间隔为 {peak['longest']:.2f} ms，出现在「{peak_name}」。帧时间达标仍可能有短暂卡顿。"],
            cols=['场景','帧数','P95','P99','最长帧','超过 16.7 ms','实际 / 目标 (T/s)'],
            rows=[[key,f"{v['frames']:,}",f"{v['p95']:.2f} ms",f"{v['p99']:.2f} ms",f"{v['longest']:.2f} ms",
                   str(v['over'])+' 帧',f"{v['actual']:.4f} / 1.5"] for key,v in frame_rows],
            note='本机隐藏窗口使用原生 2560 × 1440 客户区和渲染纹理。回调计时不含显示器扫描输出，不能据此推断其他硬件的刷新表现。'))
        details.append(dict(title='天体规模与轨道作品',intro=[
            f"13 组模拟场景各测 30 秒，6 幅动态作品各测 18 秒。重复三轮，共 {perf['passing']} / 57 次达到帧时间与推进倍率两个目标。",
            '每项列出三轮中最慢的 P95、最长单帧、三轮累计超时帧数与推进速度中位数。星团按相互施力的天体计数，双星周围的测试粒子只受力。'],
            cols=['场景','最慢 P95','最长帧','超过 16.7 ms','实际 / 目标 (T/s)','达标轮次'],
            rows=[[scene_name(r['name']),f"{r['p95']:.2f} ms",f"{r['longest']:.2f} ms",str(r['over'])+' 帧',
                   f"{r['actual']:.4f} / {r['requested']}",str(r['ok'])+' / 3'] for r in perf['stress']]))
    delivery=['Apple Silicon 包通过文件、架构和资源检查，仍待 Mac 实机验证。跨配置传递实验在同一台 Windows 电脑完成，第二台物理设备尚未验证。']
    if m['preview']:
        delivery.append('开发预览。性能测试和压缩包复核仍在进行。')
    else:
        delivery.insert(0,f"Windows 免安装包独立解压后通过 {m['uiRebuilt']} 组窗口复测。源码包用本地缓存离线重建后，{m['tests']} 项核心检查全部通过。")
    details.append(dict(title='交付与限制',intro=delivery))
    return dict(**plot,shots=[picture(x) for x in GALLERY],stats=stats,details=details,contact=sample['contact'])


def render(m):
    content=(SCRIPT/'Review6.html').read_text(encoding='utf-8')
    logo=(ROOT/'engine/aether.svg').read_text(encoding='utf-8')
    js=(SCRIPT/'Review6.js').read_text(encoding='utf-8')
    data=json.dumps(display(m),allow_nan=False,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c')
    content=content.replace('@@LOGO@@',logo).replace('@@DATA@@',data).replace('@@SCRIPT@@',js)
    target=PRE/'预览.html' if m['preview'] else REPORT
    target.parent.mkdir(parents=True,exist_ok=True)
    target.write_text(content,encoding='utf-8',newline='\n')
    m['report']=dict(file=target.name,sha256=digest(target),bytes=target.stat().st_size)
    write((PRE if m['preview'] else DELIVERY)/'metrics.json',m)
    print("Rendered",target,m['report']['bytes'],"bytes")


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--preview',action='store_true')
    parser.add_argument('--first',type=int,default=1)
    parser.add_argument('--profiles',type=int,default=1)
    args=parser.parse_args()
    render(collect(args.preview,args.first,args.profiles))
