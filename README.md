# KeySense · 键感

面向 Windows x64 的离线练习工具。当前版本 [v0.2.1](CHANGELOG.md) 默认进入连续训练，另有标准指法、英文逐轮训练和本地专项课程。中文跟打、代码练习和自定义文章属于后续版本。

## 启动

在完整发布目录中双击 KeySense.App.exe。请保留相邻的运行库。使用英文输入布局，关闭大写锁定。

### 连续训练

直接开放全字母表，无须重新过指法关卡。按绿色光标处的字符开始，Space 提交当前词。每 10 词在后台保存一次并自动续题。主动结束时保存当前进度并显示本次总成绩。强制退出可能丢失未写入的记录。多个版本共享数据目录，请勿同时运行。

- F11 切换全屏，Esc 暂停，Tab 跳词。“显示键盘”只影响连续训练，重启保留偏好。
- 速度按最近 30 秒有效时间滚动。首击准确率按最近 100 个首次输入位置统计，显示正确数和样本数，停顿不会清除样本。结束时使用整次训练的词级对齐成绩，漏字、多字、跳词也参与，两个数字可能不同。
- 逐键输入时顶部自动调暗，停打 1.6 秒、移动鼠标、暂停或进入纠错时恢复。粘贴和整段上屏会被忽略。模拟工具逐字符发送时请保留单独的空格事件。
- 每个位置第一次敲对加 1 分，重点键额外加 2 分，无错词加 5 分。连续正确 25、50、100 个字符另加 10、25、60 分。错误和跳词中断连对。得分和连对跨组连续，开始新训练后重置。
- 字母条反映连续模式最近最多 40 次尝试的正确表现，样本不足 20 次时按样本量折减。它是训练反馈，不能据此判断实际用指。每日目标默认 20 分钟，可在 Config/algorithm.json 添加或修改 dailyMinutes（1 到 240），重启生效。

### 其他模式

- 标准指法从 F、J 开始。按绿色高亮的键，每组六键，组间自动前进。按错时停在原位。可提前解锁下一组，下一轮生效。
- 英文盲打开放完整字母表。按 Space 提交单词，错误会定位到首个问题。可直接覆盖、退格或用左右方向键调整。末词也能用 Enter 提交。复测排除上一轮已完成英文练习中的单词，不受指法解锁影响。旧版记录没有内置词库编号，升级后首次复测可能有重复词。
- Tab 跳过当前组或词，计为失败。Esc 暂停或继续。失焦自动暂停，返回后用 Esc 继续。结算后用 Enter 开始下一轮。
- “训练记录”可生成最近 7 天的报告，通过“打开数据目录”查看 Reports/weekly.md 和 AI/weaknesses.json。Logs/training 保存分月汇总。只有用户主动选择时才将材料交给外部 AI。

## 本地配置与课程

数据位于 %LocalAppData% 下的 KeySense 文件夹。应用关闭后备份整个文件夹。SQLite 为唯一训练记录来源。修改 Config/algorithm.json 后重启生效。threshold 是解锁准确率，samples 是每个重点键最少尝试次数，idleSeconds 是自动暂停秒数。

将以下两个 UTF-8 文件放在数据目录的 AI 子目录，再点击“导入专项”。示例只使用起始键。

training_plan.json

```json
{"version":1,"planId":"demo","targets":["fj"],"exerciseIds":["a","b"]}
```

exercises.json

```json
{"version":1,"planId":"demo","exercises":[{"id":"a","text":"fj jf fjfj","review":false},{"id":"b","text":"jfj fjj","review":true}]}
```

专项采用英文词级校验。训练和复测题都需覆盖目标，文本不得重复。每题最多 140 个字符，每词最多 32 个字符。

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

## 本地构建

Windows、.NET 10 SDK。首次恢复需要 NuGet。

```powershell
dotnet test KeySense.slnx -m:1
$version = dotnet msbuild src/KeySense.App -getProperty:Version
dotnet publish src/KeySense.App -c Release -r win-x64 --self-contained true -o "release/KeySense-$version-win-x64"
```

[设计与依赖边界](docs/superpowers/specs/2026-12-23-keysense-design.md) · [首版实施计划](docs/superpowers/plans/2026-12-23-first-release.md)

