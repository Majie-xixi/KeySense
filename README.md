# KeySense · 键感

**一款在 Windows 上离线运行的英文盲打练习工具。** 从六个字母和熟悉的英文词开始，逐步练到全键盘。每轮结束，虚拟键盘会显示哪些键按得慢、哪两个键之间容易停顿，以及想按哪个键时常按错。

[下载 Windows x64 版](https://github.com/Majie-xixi/KeySense/releases/latest) · [v0.11.0 更新记录](CHANGELOG.md) · [快速开始](#快速开始) · [从源码运行](#从源码运行)

## 练一轮是什么体验

- **读得懂的练习词**　渐进训练从 `E N I A R L` 开始，用已开放的字母组成 `line`、`rail`、`rain` 这样的真词。每课约三分之一的字母是当前重点键。
- **整段静止，连续输入**　默认每课 25 词。文字按词换行，打对变绿，打错时光标留在原位。顶部保留上一课成绩，敲完最后一个字母就能接着打下一课。
- **停下来就能看分析**　v0.11.0 会在课末把下方键盘切成当轮分析图。想继续就直接敲下一课的首键，想补练就点一条路线，再选「练此弱点」。
- **记录留在本机**　训练、选词和分析都可离线完成。想先试手感，可以打开「测试模式」，练习不会计入正式成绩或解锁进度。

## 快速开始

1. 在 [Releases](https://github.com/Majie-xixi/KeySense/releases/latest) 下载 `KeySense-版本号-Setup-win-x64.exe`，关闭旧版后双击安装。也可以下载 `KeySense-版本号-win-x64.zip`，解压后运行 `KeySense.App.exe`。两种包都自带运行环境。
2. 切换到英文输入法。第一次打开时选「从六键开始」，也可以选择已经练到的位置，或选「先练全键」。
3. 试着输入 `line·rail·rain`。看到中点 `·` 就按空格，换行前的中点也要敲。末词没有中点时，最后一个字母敲对就换课。

已有版本可在右下角点击「检查更新」。多个版本共享训练库，请先退出旧版再启动新版。

## 选哪种训练

| 模式 | 适合的练习 | 如何继续 |
| --- | --- | --- |
| 渐进训练 | 从六键起步，用真词练重点键，达标后逐个解锁 | 课末自动换课 |
| 全键训练 | 一开始就练全部 26 个字母，观察整体速度和准确率 | 课末自动换课 |
| 标准指法 | 从 F、J 基准键开始，每组六次，分组练习和复测 | 组间按空格，轮末按 Enter |
| 英文逐轮 | 用全字母表练英文单词，复测时换一批词 | 轮末按 Enter |
| 导入专项 | 用本地课程练特定按键、键对或英文句子 | 轮末按 Enter |

渐进和全键训练可按 **Esc**，在暂停菜单打开「无限流」。每组 10 词，组末按空格换组，得分和连对持续累积。分段课程默认每天 15 课，每课完成至少 80% 才计入目标。无限流默认每天 15 分钟，不计入课数。

## 看懂键盘分析

### 刚练完这一轮

键帽数字表示平均击键间隔，单位为毫秒。与本轮均值相比，绿色较快，红色较慢。右侧最多列出三条路线，小窗口优先显示一条。没有有效计时时显示 `—`。

| 看到的内容（示例） | 怎么读 | 选中后练什么 |
| --- | --- | --- |
| 本轮键对 `A → I  350 ms · 5 次` | 在同一个词里，A 和 I 连续首击正确了 5 次，平均间隔 350 毫秒 | 练从 A 到 I 的动作，例如 `rail`、`rain` |
| 误触 `E → R  误按 3 次` | 目标是 E，第一次却按到了 R，共 3 次 | 只练目标键 E |

渐进和全键训练会优先推荐反复偏慢的键对或常按错的目标键。也可以**点击箭头或右侧路线，再点「练此弱点」**。专项完成后按 Enter 回到原模式。

下一课首键一按，键盘就恢复指法提示，首键打错或按 Tab 跳词也会恢复。顶部的上一课成绩仍然保留。标准指法、英文逐轮和专项在开始下一轮时恢复。手动隐藏过键盘的用户可点「显示键盘」重新打开。

### 回顾一段时间

打开「记录 / 分析 → 击键分析」，或点击练习段落下方的「击键分析」，可查看今天、近 7 天或近 30 天的已保存记录。可切换速度、错误、键对、误触、手指负荷和历史对比。选中键位或路线后，点击「开始专项训练」即可练习。

- 圆点越大，首击次数越多。统计覆盖英文字母和 `;`、`,`、`.`、`/`。手指负荷按标准指法估算。
- 键对排名优先考虑至少 3 个有效样本的组合。本轮推荐的弱点会优先显示。旧记录只提供出错或超过 450 毫秒的次数。
- 历史对比使用紧邻的上一段等长日期。例如选「近 7 天」，就与此前 7 天比较。

## 操作与计分

| 按键 | 作用 |
| --- | --- |
| 空格 | 输入中点对应的空格。提前按会记为当前字母的误击 |
| Esc | 暂停或继续。窗口失焦后会自动暂停 |
| Tab | 跳过当前词或指法组，连对中断 |
| Backspace | 默认只清除当前位置的错误提示 |
| Enter | 标准指法、英文逐轮或专项结束后继续 |
| F11 | 切换全屏 |

所有模式都逐字符校验，敲错后直接补按正确字符即可。粘贴和整段输入会被忽略。右上角可以切换深色和浅色主题。

<details>
<summary>渐进解锁、复习与熟练度</summary>

渐进键条从左到右按解锁顺序排列，全键训练按 A–Z 排列。渐进训练与标准指法分别保存进度。

```text
E N I A R L  →  T O S U D Y C G H P M K B W F V Z X Q J
```

- 重点键占每课字母数的 30%～40%。默认在重点键最近 60 个样本中，首击准确率达到 95%、相对速度达到 60%，且本课无跳词时自动解锁。
- 相对速度取已开放键的正确击键间隔中位数除以重点键的中位数。两者都至少需要 5 个有效间隔，样本不足时显示横线。
- 旧键明显退步时会优先安排复习，已开放字母不会自动回锁。手动解锁和回退会保存已练部分，保留历史记录。
- 渐进熟练度综合近期表现和样本量，前 10 次的显示上限每次提高 1 个百分点，随后逐步升至 60 次时的 100%。解锁按实际样本判定。全键训练按每个键最近 40 次的表现计算熟练度。

</details>

<details>
<summary>WPM、首击准确率与得分</summary>

- **WPM** 按每 5 个字符折算一个英文词，以整课有效时间计算，包含词间空格。
- **首击准确率** 按每个非空格位置的第一次输入统计，纠正后仍保留首次结果。顶部涨跌与同模式前一课比较，准确率变化用百分点表示。首次完成前显示 `—`。
- **得分** 在渐进和全键训练中计算。每个位置首次敲对加 1 分，重点键额外加 2 分，无错词加 5 分。连对达到 25、50、100 时分别加 10、25、60 分。错误或跳词会中断连对。分段模式每课独立计分。
- **今日目标** 按完成词数计算，默认 25 词的一课最多跳过 5 词仍可计入。主动结束时保存已练部分。写入失败时点击「重试保存」，强制退出可能丢失未写入的记录。

</details>

## 本地数据与隐私

安装版默认使用安装目录下的 `Data`，便携版默认使用 `%LocalAppData%\KeySense`。各版本通过 `data-root.txt` 共享当前训练库的位置。可在「记录 / 分析 → 训练记录」打开或更改数据目录。首次安装会复制现有训练库并保留原件，已有两个不同训练库时优先沿用当前库，不自动合并。卸载会保留数据，请单独备份。

- **测试模式** 在内存中运行。退出后回到之前的正式界面，必要时按 Esc 继续。进入测试前已经产生的正式训练记录会保留。
- **AI 分析报告** 在本机生成，可预览和复制今天、近 7 天或近 30 天的报告。应用不会自动发送给外部 AI。报告写入 `Reports/`，弱点摘要写入 `AI/weaknesses.json`，分月日志保存在 `Logs/training/`。
- **检查更新** 由用户主动触发。应用查询 GitHub Releases，下载更新包后校验 SHA-256，再替换程序并重启。替换失败时尝试回滚，日志保存在 `Updates/update.log`。

请勿将训练库、个人配置、报告、截图或备份提交到仓库。分享程序时请使用发布页上的原始安装包或 ZIP。

## 配置与导入专项

<details>
<summary>调整课长、每日目标、解锁条件与退格行为</summary>

在数据目录的 `Config/algorithm.json` 中修改对应字段，重启应用后生效。

| 字段 | 默认值 | 含义 |
| --- | --- | --- |
| `lessonWords` | `25` | 每课 5～100 词。长课会缩小字号并增加行数 |
| `dailyMinutes` | `15` | 分段模式的每日课数或无限流的每日分钟数，范围 1～240 |
| `courseAccuracy` | `0.95` | 渐进训练的首击准确率门槛 |
| `courseSpeed` | `0.60` | 渐进训练的相对速度门槛 |
| `allowBackspace` | `false` | 设为 `true` 后允许词内回退，重敲不会重复计分或改写首击结果 |

主题、键盘显示和无限流偏好分别保存在 `Config/theme.txt`、`Config/show-keyboard.txt` 和 `Config/endless.txt`。

从旧版本升级时，完全未改动的 v0.2 默认配置按每日 15 分钟读取。要保留 20 分钟，可在设置 `dailyMinutes` 为 `20` 的同时添加 `"courseSpeed": 0.60`。早期的 `word-edit` 记录仍可查阅，逐键分析和 AI 报告只统计 `char-block` 记录。

</details>

<details>
<summary>导入指法或英文专项课程（含示例）</summary>

在数据目录的 `AI/` 下创建以下两个 UTF-8 文件，然后点击「导入专项」。两个文件的 `planId` 必须相同。训练题和复测题都要覆盖目标，文本不能重复。每题最多 140 个字符，每词最多 32 个字符。

**指法练习** 默认使用已解锁的指法键位。下面的例子只用起始键 F 和 J。

`training_plan.json`

```json
{"version":1,"planId":"demo","targets":["fj"],"exerciseIds":["a","b"]}
```

`exercises.json`

```json
{"version":1,"planId":"demo","exercises":[{"id":"a","text":"fj jf fjfj","review":false},{"id":"b","text":"jfj fjj","review":true}]}
```

**英文练习** 可用 `"mode":"english"` 跨阶段练英文。允许可打印 ASCII，包括大小写、数字、英文直引号和标点。检查目标覆盖时忽略大小写，实际输入时严格匹配。

`training_plan.json`

```json
{"version":1,"mode":"english","planId":"english-pl","targets":["pl"],"exerciseIds":["a","b"]}
```

`exercises.json`

```json
{"version":1,"planId":"english-pl","exercises":[{"id":"a","text":"Please reply quickly.","review":false},{"id":"b","text":"Don't play!","review":true}]}
```

</details>

## 从源码运行

开发环境为 Windows 和 .NET 10 SDK，首次还原依赖需要访问 NuGet。在仓库根目录运行以下命令。

```powershell
dotnet test KeySense.slnx -c Release
dotnet run --project src/KeySense.App/KeySense.App.csproj -c Release
```

<details>
<summary>构建 Windows x64 自包含包、运行冒烟测试和生成安装程序</summary>

```powershell
[xml]$props = Get-Content Directory.Build.props
$v = $props.Project.PropertyGroup.Version
$out = "dist/KeySense-$v-win-x64"
dotnet publish src/KeySense.App/KeySense.App.csproj -c Release -r win-x64 --self-contained true -o $out
if ($LASTEXITCODE -ne 0) { throw "发布构建失败" }
$smoke = Start-Process -FilePath "$out/KeySense.App.exe" -ArgumentList "--smoke" -WindowStyle Hidden -Wait -PassThru
if ($smoke.ExitCode -ne 0) { throw "冒烟测试失败" }
./src/Installer/Build.ps1
```

安装脚本首次运行时会下载并校验 Inno Setup 工具包。版本号取自 [Directory.Build.props](Directory.Build.props)。推送匹配的 `v*` 标签后，[发布工作流](.github/workflows/release.yml) 会测试并生成 ZIP、安装程序和对应的 SHA-256 校验文件，发布说明取自 [CHANGELOG.md](CHANGELOG.md)。

</details>

[设计与依赖边界](docs/superpowers/specs/2026-12-23-keysense-design.md) · [首版实施计划](docs/superpowers/plans/2026-12-23-first-release.md)

