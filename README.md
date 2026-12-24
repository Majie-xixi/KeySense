# KeySense · 键感

面向 Windows x64 的离线练习工具。当前版本 [v0.8.0](CHANGELOG.md) 默认进入渐进训练，另有全键训练、标准指法、英文逐轮训练和本地专项课程。中文跟打、代码练习和自定义文章属于后续版本。

## 启动

下载 `KeySense-版本号-Setup-win-x64.exe`，关闭旧版后双击安装。默认优先使用非系统固定盘，可在向导中更改。安装后从开始菜单或桌面打开 KeySense。在线升级继续使用 ZIP，无需每次重新安装。

### 渐进训练

首次可从 E N I A R L 开始，也可选已练到的最后一键。其后依次为 T O S U D Y C G H P M K B W F V Z X Q J。进度和标准指法独立。手动解锁和回退会保存已练部分，开始新的连续训练。旧记录保留。

- 按键条中灰色数字表示解锁顺序，白色表示已开放，亮底标出重点键，绿色表示达标。渐进训练从本地英文词库选词，重点键占字母数的 30%～40%。逐键更新熟练度，组间自动换键。
- 重点键最近 60 次首次准确率达到 95%，相对速度达到 60%，且本组无跳词时可自动解锁。相对速度取当前开放键的正确击键间隔中位数除以重点键的中位数，两者都至少需要 5 个有效间隔。样本不足显示横线。可在 Config/algorithm.json 设置 courseAccuracy 和 courseSpeed，默认值分别为 0.95 和 0.60。旧键明显退步时优先复习，已开放字母不会自动回锁。
- 熟练度用指数平滑后的正确表现乘样本上限。前 10 次上限每次增加 1 个百分点，其后线性升至 60 次时的 100%。此项只作反馈，解锁看真实样本。
- 测试模式独立使用内存，模拟进度、训练和用时不会写入正式记录。退出后回到之前的正式界面，必要时按 Esc 继续。测试前已经产生的正式训练不会被撤销。

### 分段课程与可选无限流

`渐进训练` 与 `全键训练` 默认改为 **分段课程**（每课默认 25 词，可在 `Config/algorithm.json` 调整 `lessonWords`）。课内保持连续流不打断，上方显示本课进度条与剩余词数；敲完自动结算并展示本课 WPM、首击准确率、得分、较上一课涨跌、重点键熟练度变化和今日已完成课数。按 `Enter` 开始下一课，`Esc` 休息/退出。每日目标按课累计（默认 15 课）。练到结算且完成至少 80% 才计一课，默认 25 词允许跳过 5 词。无限流只累计时长。

如需无限连续流，可在暂停卡片中开启 **无限流：开**（偏好保存于 `Config/endless.txt`，默认关闭）。分段仅是呈现与休息边界，熟练度、每键样本和解锁进度跨课连续累计。

全键训练直接开放全字母表，适合周测和自由练习。所有模式均采用**字符级阻塞**（`inputModel: "char-block"`）：光标停在当前目标字符，敲对变绿前进，敲错标红闪烁且不前进，不存在多敲、错位或需要退格纠错。空格也是普通字符，词敲完后在词尾高亮空格位按空格前进；提前按空格记为当前字母的误击。无限流每 10 词在后台保存一次并自动续题。主动结束时保存当前进度并显示本次总成绩。强制退出可能丢失未写入的记录。多个版本共享数据目录，请勿同时运行。

- F11 切换全屏，Esc 暂停，Tab 跳词。“显示键盘”影响两种连续模式，重启保留偏好。右上角可一键切换深色（曜石黑）/ 浅色（暖纸白）主题，偏好保存于 `Config/theme.txt`。
- 默认关闭退格回退（`allowBackspace: false`），按退格仅清除当前位置的红闪提示，不删除已敲对的绿色字符。如需允许词内回退重敲，可在 `Config/algorithm.json` 设为 `"allowBackspace": true`；回退重敲不会改变首击统计、击键间隔、得分、连对或 WPM。
- 速度按最近 30 秒有效时间滚动（含词间空格）。首击准确率按字符位置统计（不含空格），最近 100 个首次输入位置，显示正确数和样本数；停顿不会清除样本。每键速度采用正确击键间隔中位数，敲错后的恢复间隔不计入。
- 连续输入时周边信息淡出，停打 2.2 秒、移动鼠标或暂停时恢复。错键只在练习区提示。粘贴和整段上屏会被忽略。模拟工具逐字符发送时请保留单独的空格事件。
- 每个位置第一次敲对加 1 分，重点键额外加 2 分，无错词加 5 分。连续正确 25、50、100 个字符另加 10、25、60 分。错误和跳词中断连对。得分和连对跨组连续，开始新训练后重置。
- 全键训练保留原有最近 40 次的熟练度计算。每日目标默认 15 分钟，可在 Config/algorithm.json 添加或修改 dailyMinutes（1 到 240），重启生效。若文件完全匹配 v0.2 自动生成的默认配置，读取时按 15 分钟处理，保留原文件。要明确使用 20 分钟，可另添加 courseSpeed 字段。
- 新记录标注 `inputModel: "char-block"`（`version: 3`），旧的 `word-edit` 记录不会参与渐进/全键熟练度、解锁或近 7 天汇总报告计算。

### 其他模式

- 标准指法从 F、J 开始。按绿色高亮的键，每组六键，组间按空格前进（不计入字母误击）。按错时停在原位。可提前解锁下一组（需二次确认），下一轮生效。
- 英文盲打开放完整字母表，同样采用字符级阻塞。词间需按空格前进，末词敲完最后一个字母即完成本轮。复测排除上一轮已完成英文练习中的单词，不受指法解锁影响。旧版记录没有内置词库编号，升级后首次复测可能有重复词。
- Tab 跳过当前组或词，计为失败。Esc 暂停或继续。失焦自动暂停，返回后用 Esc 继续。结算后用 Enter 开始下一轮。
- “训练记录”可生成最近 7 天的报告，通过“打开数据目录”查看 Reports/weekly.md 和 AI/weaknesses.json。Logs/training 保存分月汇总。只有用户主动选择时才将材料交给外部 AI。

## 本地配置与课程

安装版默认在安装目录下的 `Data` 保存数据库、配置、AI 材料、日志和报告。首次安装会复制现有训练库，保留原件并切换数据位置。安装时若旧程序仍在运行，迁移推迟到首次启动。已有两个不同训练库时优先沿用当前库，不自动合并。卸载后保留数据，请单独备份，勿将安装目录加入 Git 或打包分享。

便携版默认使用 `%LocalAppData%\KeySense`。各版本通过此处的 `data-root.txt` 共享数据路径。可在“记录”中更改数据目录或预览和复制 AI 报告。

将以下两个 UTF-8 文件放在数据目录的 AI 子目录，再点击“导入专项”。示例只使用起始键。

training_plan.json

```json
{"version":1,"planId":"demo","targets":["fj"],"exerciseIds":["a","b"]}
```

exercises.json

```json
{"version":1,"planId":"demo","exercises":[{"id":"a","text":"fj jf fjfj","review":false},{"id":"b","text":"jfj fjj","review":true}]}
```

专项同样采用字符级阻塞校验。训练和复测题都需覆盖目标，文本不得重复。每题最多 140 个字符，每词最多 32 个字符。

- training_plan.json 未指定 mode 或设为 `"drill"` 时，沿用已解锁的指法键位和分词空格。
- 若要跨阶段练英文，在 training_plan.json 使用 `"mode":"english"`。允许可打印 ASCII，包括大小写、数字、英文单双引号和标点。目标覆盖忽略大小写，实际输入严格匹配。请使用直引号。

例如分别将以下内容写入 training_plan.json 和 exercises.json。

```json
{"version":1,"mode":"english","planId":"english-pl","targets":["pl"],"exerciseIds":["a","b"]}
```

```json
{"version":1,"planId":"english-pl","exercises":[{"id":"a","text":"Please reply quickly.","review":false},{"id":"b","text":"Don't play!","review":true}]}
```

结算只重新生成本轮所在月份的训练日志。“生成 AI 分析材料”会重建全部月日志，同时导出最近 7 天的报告。配置无效和训练日志写入失败时，Logs/application/events.log 仅记录时间、告警级别及事件代码。

## 本地构建与自动更新

- 应用默认离线运行，启动和训练期间不会联网。点击右下角“检查更新”或“记录”中的“检查更新”，才会查询 GitHub Releases（`Majie-xixi/KeySense`），发现新版本后支持下载、SHA-256 校验、退出覆盖并自动重启，一分钟内复用检查结果。遇到限流时按提示等待或打开发布页。文件替换失败时尝试回滚，记录保留在数据目录的 `Updates/update.log`。
- 本地发布统一覆盖到固定目录 `release/KeySense/`，不再堆积多个历史版本文件夹。推送 `v*` 标签（需与 `Directory.Build.props` 中的 `<Version>` 一致）将触发 `.github/workflows/release.yml` 自动测试、打包并发布 GitHub Release（含 `.sha256` 校验文件）。

Windows、.NET 10 SDK。首次恢复需要 NuGet。

```powershell
dotnet test KeySense.slnx -m:1
[xml]$props = Get-Content Directory.Build.props
$v = $props.Project.PropertyGroup.Version
dotnet publish src/KeySense.App -c Release -r win-x64 --self-contained true -o "dist/KeySense-$v-win-x64"
./src/Installer/Build.ps1
```

[设计与依赖边界](docs/superpowers/specs/2026-12-23-keysense-design.md) · [首版实施计划](docs/superpowers/plans/2026-12-23-first-release.md)

