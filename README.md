# Aether 宇宙实验室

Aether 是一间可以离线使用的中文桌面物理实验室。放置天体、改变引力定律，在二维和三维中观察轨道。拖动时间轴回到碰撞之前，再决定是否保留另一条演化路线。

**[下载 Windows x64 免安装版](https://github.com/tonytom08230919-sudo/Aether/releases/download/v0.6.0/Aether-v060-Windows-x64.zip)**　·　[查看 v0.6.0 全部文件](https://github.com/tonytom08230919-sudo/Aether/releases/tag/v0.6.0)　·　[快速开始](docs/快速开始.txt)　·　[下载离线交互演示](https://github.com/tonytom08230919-sudo/Aether/releases/download/v0.6.0/Aether-v060-Review.html)

![Aether 工作台，左侧选择天体，中央查看三维轨道，右侧有新手引导](docs/images/workspace.png)

## 运行

完整解压 Windows ZIP 后，双击 `Aether.exe`。请保留同目录中的运行库与资源。无需另外安装 Godot、.NET 或 Python。程序内含十份示例和离线实验手册。

[Apple Silicon 测试包](https://github.com/tonytom08230919-sudo/Aether/releases/download/v0.6.0/Aether-v060-macOS-arm64-test.zip) 仅完成架构、资源与文件检查，尚未通过 Mac 实机验收，未做 Developer ID 签名或公证。详见 [macOS 说明](docs/macOS.md)。

[版本说明与验收结果](docs/第六阶段交接.md) · [源码包](https://github.com/tonytom08230919-sudo/Aether/releases/download/v0.6.0/Aether-v060-Windows-x64-source.zip) · [数值复核包](https://github.com/tonytom08230919-sudo/Aether/releases/download/v0.6.0/Aether-v060-Verification.zip) · [复核步骤](docs/复核步骤.txt) · [SHA-256 校验值](https://github.com/tonytom08230919-sudo/Aether/releases/download/v0.6.0/SHA256SUMS.txt)

## 先试着回到碰撞前

![拖动金色时间指针，查看两颗行星合并前的位置](docs/images/timeline.png)

1. 按 **Ctrl + K** 搜索「合并前回放」，回车打开。画面停在第 400 步，时间轴末端已经记录到第 1,280 步。
2. 按住底部时间条往右拖，越过金色事件标记，观察两颗行星合并。再拖回左边，原来的行星就会重新出现。松手暂停，原有记录和分支数保持不变。
3. 点击底栏的步号，输入 **646**。按一下 → 查看合并，再按 ← 回到合并之前。滚轮放大，双击时间条还原范围。按 Esc 取消正在进行的拖动或定位。
4. 按空格沿原记录播放，到最新一步会自动暂停。再按空格继续演化。按 End 可直接回到最新，R 回到最早保留步。按 **L** 查看历史、事件、分支和自动暂停条件。
5. 想保留两条路线时再点「创建分支」。在过去修改参数时先确认选择。「取消」回到表单，「改写后续」舍弃当前时间线的后续记录，「创建分支再修改」会保留原路线。
6. 回看时也可以按 **Ctrl + S** 保存。重新打开可从当时位置继续，后面的记录仍在。格式 5 可读 0.1–0.5 的旧工程。旧版程序无法打开新格式，建议把旧工程另存为新文件。

这里的回放按完整计算步定位。遇到较长的记录或大星团，拖动时先显示附近快照，待「定位中」消失再读数。同一时刻的编辑可从时间线里的快照分别查看。

## 再选一件事试试

| 目标 | 入口 | 建议操作 |
| --- | --- | --- |
| 放置第一颗行星 | F1 → 动手练习 | 跟随引导放置恒星和行星，观察一个周期 |
| 查参数、工具或天体 | Ctrl + K | 搜索「开角」「自动暂停」「任意配对」或输入 #4 |
| 观测指定的一对天体 | I → 观测台 | 先选参照与目标看瞬时值，需要连续记录时再点「跟踪这对」 |
| 比较四种初态或引力 | C → 平行对照 | 分别修改 A 到 D 的指数，或选择一颗天体给位置或速度加微扰，再创建对照分支 |
| 学习经典力学和定律 | F2 | 用两档偏心率比较椭圆轨道，试着手绘力曲线 |
| 制作壁纸和无声短片 | F3 → 轨道艺术 | 先看「日冕花」，再试「琉璃天球」的导出画幅与镜头 |
| 比较星团算法 | K → 如何选择 | 从 768 颗开始，暂停后扫描开角，复核短程轨道并做本机测速 |
| 做挑战或分享题目 | F4 → 入门挑战 | 尝试「穿过光环」，改变次星 Y 向速度，比较两次轨迹。要分享空题，用「导出空白题目」 |
| 管理工程 | Ctrl + O → 收藏馆 | 星标、复制、查看回放位置，或切换到示例 |

白色和浅蓝色用于工作台，蓝色表示主要操作，金色标出时间指针、事件和提示。星空和轨道作品保留各自的背景与配色。离线「实验手册.html」有 14 张实验卡、84 组积分样本和 106 个词条。浏览器内试改不会写回桌面工程。

自引力星团支持 8 到 6,000 个相互施力的天体。双引力源星尘环最多有 60,000 个被动粒子，粒子之间没有引力，也不会反作用于引力源。步长、软化和近似算法都会影响结果。建议先在相同初态和软化下比较力，再用同步长与半步长的逐对积分复核轨道。

## 本地开发

在独立 Windows x64 目录用 PowerShell 7.4 或更高版本执行。工具在 `.tools`，下载和临时目录在 `.cache`，开发证据在 `artifacts`，交付文件在 `dist`。脚本只调整当前进程及子进程的环境。

```powershell
pwsh -File scripts/Setup.ps1
pwsh -File scripts/Build.ps1
pwsh -File scripts/Start.ps1 -NoBuild
pwsh -File scripts/Check.ps1 -Name local-test
pwsh -File scripts/Verify.ps1 -Editor -Mode playback -Name local-drag -Size 1000x660
```

首次安装从 Godot 与微软获取按摘要锁定的工具。已有缓存可运行 `pwsh -File scripts/Setup.ps1 -Offline -VerifyOnly`。日常构建不需要 Python。窗口测试使用独立存档目录、隐藏窗口和隔离输入，省略 `-Editor` 即测试发行程序。复测时请用新名字。

## 重建 0.6.0

在新解压的源码目录里依次运行以下步骤。以下使用 Python 3.12、Godot 4.8 .NET 和 .NET 10。若 Python 未加入 PATH，请将 `$py` 设为解释器路径。仅需 Windows 应用时可跳过 ExportMac。

```powershell
$py = (Get-Command python -CommandType Application).Source
pwsh -File scripts/Setup.ps1 -Science -Python $py
pwsh -File scripts/Build.ps1
pwsh -File scripts/Check.ps1 -Name stage6-final-core -Reference -Python $py
pwsh -File scripts/Portability.ps1 -Name stage6-final-portability
pwsh -File scripts/Export.ps1
pwsh -File scripts/TestPublished.ps1 -Python $py
pwsh -File scripts/Portability.ps1 -Target Aether-v060 -Name stage6-final-win-release
pwsh -File scripts/ExportMac.ps1 -Python $py
pwsh -File scripts/Build.ps1
pwsh -File scripts/Bundle.ps1
```

- Check 启用独立积分和异常输入检查，生成示例、课堂数据和手册。Export 从 `stage6-final-core` 与 `stage6-final-portability` 取数据。首次导出每个平台都需要对应运行库。
- TestPublished 直接加载 Windows 发行物中的物理库，比较十份示例，检查碰撞和多体积分。再次 Build 恢复开发依赖。Bundle 不包含个人存档、工具或缓存。许可声明在程序的 Notices 目录。
- `checks/fixtures` 提供 0.1–0.5 五份原始存档。兼容性测试会打开并继续计算。再次生成压缩包后要使用新的摘要重新验收。

## 复现发行验收

下面仅供重新制作完整报告使用。先完成上述 Windows 和 Mac 打包。窗口与性能各组串行运行，避免其他录像或计算干扰。正式流程读取 `artifacts/evidence/stage6-final-*`，开发中可用 `-Prefix` 指定另一组目录。

```powershell
pwsh -File scripts/ReleaseChecks.ps1 -Group desktop
pwsh -File scripts/ReleaseChecks.ps1 -Group small
pwsh -File scripts/ReleaseChecks.ps1 -Group native
pwsh -File scripts/ReleaseChecks.ps1 -Group replay -Python $py
pwsh -File scripts/Transfer.ps1 -Python $py
pwsh -File scripts/Direct.ps1 -Python $py
pwsh -File scripts/Horizon.ps1 -Python $py
pwsh -File scripts/Openings.ps1 -Python $py
pwsh -File scripts/ReleaseChecks.ps1 -Group performance
pwsh -File scripts/ReleaseChecks.ps1 -Group history
foreach ($round in 1..3) {
    pwsh -File scripts/ReleaseChecks.ps1 -Group scale -First $round
    if ($LASTEXITCODE) { throw "第 $round 轮未完成" }
}
pwsh -File scripts/TestUnpacked.ps1 -Name stage6-unpacked -Rebuild -IncludePrior
```

- desktop 覆盖 29 组流程，small 在 1000 × 660 复测 14 组。native 另用系统分配的窗口复测 6 组，默认写入 `stage6-native-*`。大窗受系统限制时在指定画幅渲染，记录实际窗口和画幅。解压复测先运行原包，若窗口受限，再用另一份副本固定画幅重跑，两次检查数必须相同。
- replay 独立核对回放、观测、挑战和区间导出。Transfer 在同一台电脑的三个进程中传递工程。Direct 检查五种处理器配置。Horizon 和 Openings 对比七个共同物理时刻，分开观察树近似和步长误差。
- 性能测试单独核对窗口、视口与渲染纹理。performance 录三轮各 60 秒，history 测三种画面各 35 秒。scale 每轮测 13 档模拟各 30 秒和 6 幅作品各 18 秒。结果分别核对帧间隔与模拟推进速度。

离线网页复测使用本机 Chrome、Node.js 和可由 Node 加载的 Playwright。下面的步骤生成带交互图表和实际窗口截图的单页报告，再制作不含照片和视频的数值复核包。

```powershell
$env:AETHER_CHROME = "C:\Program Files\Google\Chrome\Application\chrome.exe"
node scripts/CheckStudy4.cjs
& $py -I -B -X utf8 scripts/Review6.py
node scripts/CheckReview6.cjs
& $py -I -B -X utf8 scripts/Archive6.py
```

解压复核包，进入 Review，运行 `python -I -B -X utf8 Verify.py`。可选的高阶复算和第二台 Windows 电脑的实测步骤见 [复核步骤](docs/复核步骤.txt)。

## 目录

| 路径 | 内容 |
| --- | --- |
| core | 双精度积分、引力树、定律、挑战、时间线与存档迁移 |
| engine | Godot 工作台、星空、轨迹、创作、导出和窗口测试 |
| checks | 核心检查、旧版样本、半步长对照和跨进程传递 |
| bench | 独立积分、守恒量、逐帧核对、挑战与碰撞复算 |
| scripts | 环境、构建、打包、手册与报告 |
