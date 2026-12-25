<div align="center">

**简体中文**　·　[English](README.en.md)　·　[日本語](README.ja.md)

# KeySense · 键感

**一款在 Windows 上 100% 离线运行的英文盲打训练与击键诊断桌面软件**

从六个字母起步敲真词，跟着双手指法提示建立肌肉记忆，课后自动标出慢速键对与误触方向，一键专练薄弱环节。

<p>
  <a href="https://github.com/Majie-xixi/KeySense/releases/latest">
    <img src="https://img.shields.io/github/v/release/Majie-xixi/KeySense?style=flat-square&color=b56e1a&label=Release" alt="Latest Release"/>
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%20x64-2b303b?style=flat-square" alt="Windows x64"/>
  <img src="https://img.shields.io/badge/.NET-10%20Self--Contained-3f4656?style=flat-square" alt=".NET 10 Self-Contained"/>
  <img src="https://img.shields.io/badge/Privacy-100%25%20Offline-2d6a4f?style=flat-square" alt="100% Offline"/>
</p>

<p>
  <a href="https://github.com/Majie-xixi/KeySense/releases/latest"><strong>↓ 下载 Windows x64 安装包</strong></a>
  &ensp;·&ensp; <a href="docs/guide/zh-CN.md">完整使用手册</a>
  &ensp;·&ensp; <a href="CHANGELOG.md">更新记录</a>
  &ensp;·&ensp; <a href="docs/语言包.md">多语言包</a>
</p>

![练到 lie 时，L 键和右手无名指同时亮起](docs/images/keystroke.svg)

</div>

---

## 核心特色

<table>
  <tr>
    <td width="50%" valign="top">
      <strong>真词渐进解锁，告别枯燥乱码</strong><br/>
      从 <kbd>E</kbd> <kbd>N</kbd> <kbd>I</kbd> <kbd>A</kbd> <kbd>R</kbd> <kbd>L</kbd> 六键起步，全程使用 <code>line</code>、<code>rain</code>、<code>lie</code> 等真实英文单词。综合重点键样本量、首击准确率与相对速度科学解锁新键，旧键退步时自动安排复习。
    </td>
    <td width="50%" valign="top">
      <strong>实时双手指法联动</strong><br/>
      60% 虚拟键盘两侧同步呈现俯视双手，下一键与对应手指同时亮起。按错时仍保留正确指法提醒，大写字母和组合符号自动亮起对侧小指与 Shift，空格默认提示右手拇指。
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>课末击键诊断与一键专项</strong><br/>
      每课结束自动在键盘上展示各键平均耗时（绿快红慢），用箭头标出拖慢节奏的<strong>键对</strong>（如 <code>A → I</code>）和<strong>误触方向</strong>（如 <code>E → R</code>）。点选箭头再点「练此弱点」即可直奔专项训练。
    </td>
    <td width="50%" valign="top">
      <strong>深浅纸感双主题 · 专注连续输入</strong><br/>
      内置温润纸面浅色与炭黑暗金深色两套视觉。整段静止排版、逐字符校验、敲完末词无缝衔接下一课，支持连续「无限流」模式与不入账的「测试模式」。
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>多周期历史复盘与本机 AI 报告</strong><br/>
      支持查看上一课、今天、近 7 天、近 30 天的速度、错误率、手指负荷及历史对比；可在本机一键生成结构化弱点分析报告，复制给外部 AI 辅助复盘，程序绝不私自联网上传。
    </td>
    <td width="50%" valign="top">
      <strong>实时多语言 · 分层安装与自动回滚</strong><br/>
      右上角无缝切换简体中文 / English，支持放入自定义 JSON 语言包扩展任意语言；采用版本化分层目录与两阶段启动校验，在线更新校验 SHA-256，启动异常自动回退上一版本。
    </td>
  </tr>
</table>

---

## 界面一览

### 渐进练习与双手指法（浅色纸感）

开放 `E N I A R L` 六键后，整段三行静止呈现。绿色代表已完成，读到 `lie` 时，重点键、键盘 <kbd>L</kbd> 键与右侧无名指同步亮起。

![渐进训练示意图。前五个词已完成，下一词是 lie，L 键和右手无名指同时亮起。](docs/images/progressive.svg)

### 课末击键诊断与弱点路线（深色主题）

敲完一课自动切换为当轮键盘分析：键帽标注平均击键间隔（毫秒），金色箭头标出偏慢的 `A → I`（350 ms · 5 次），直接点击「练此弱点」进入针对训练，或敲下一课首键立刻继续。

![深色课末分析示意图。金色箭头从 A 指向 I，右侧显示 5 次有效样本，平均间隔 350 毫秒。](docs/images/round-review.svg)

---

## 五种训练模式

| 模式 | 适用场景 | 节奏与进阶方式 |
| --- | --- | --- |
| **渐进训练** | 零基础或重塑标准指法 | 从 6 键起步练真词，达标自动解锁新字母，课末无缝换课 |
| **全键训练** | 已有基础，提升整体流畅度 | 覆盖全部 26 字母，持续定位慢键对与高频误触 |
| **标准指法** | 专项巩固基准键与跨排移动 | 从 F / J 起步，6 次击键一组，先练后换题复测 |
| **英文逐轮** | 强化完整英文词组手感 | 逐轮练习英文单词并自动换题复测 |
| **导入专项** | 配合个人目标或 AI 计划精练 | 导入本地 JSON 课程，定制指定按键、键对或英文句子 |

> 渐进与全键模式还可在暂停菜单切换 **「无限流」**（每 10 词按空格换组、持续累计连对与得分），并随时开启 **「测试模式」** 试手感（仅内存运行，不影响正式记录与解锁进度）。

---

## 安装与升级

- **首次安装（推荐）**：前往 [Releases 发布页](https://github.com/Majie-xixi/KeySense/releases/latest) 下载 `KeySense-版本号-Setup-win-x64.exe` 安装运行。程序自带 .NET 10 运行环境，无需额外配置（启动器使用 Windows 自带 .NET Framework 4.8）。
- **便携免安装**：下载 `KeySense-版本号-win-x64-layout2.zip` 解压到可写空目录，双击根目录 `KeySense.exe` 即可运行。
- **应用内在线更新（v0.12+）**：打开「记录 / 分析 → 训练记录 → 检查更新」，自动完成 SHA-256 校验、版本化目录切换与启动验证。
- **从旧版（v0.7～v0.11）升级**：先退出旧版，下载新版 Setup 覆盖安装到原目录即可自动保留 `Data` 训练库并归档清理旧文件（详见[升级步骤](docs/guide/zh-CN.md#install)）。

---

## 本地隐私与文档

KeySense 坚持 **本地优先、离线可用**：所有训练数据库、配置文件、分析日志与报告均只保存在你指定的本机目录，卸载程序默认保留训练数据；联网操作仅发生在你手动点击「检查更新」时访问 GitHub Releases。

| 文档 | 内容说明 |
| --- | --- |
| [完整使用手册](docs/guide/zh-CN.md) | 第一课上手、指法规则、快捷键、计分与解锁算法、数据备份迁移、FAQ |
| [安装与更新说明](docs/安装与更新.md) | 版本化目录结构、两阶段更新提交、异常回滚与恢复边界 |
| [界面语言包指南](docs/语言包.md) | 如何在 `Config/Languages/` 添加和制作自定义界面语言包 |
| [更新记录](CHANGELOG.md) | 各版本功能演进与变更明细 |

<details>
<summary>从源码运行与构建（Windows · .NET 10 SDK）</summary>

```powershell
dotnet test KeySense.slnx -c Release
dotnet run --project src/KeySense.App/KeySense.App.csproj -c Release
```

完整自包含打包、部署集成演练与 Inno Setup 构建命令见[使用手册 · 从源码运行](docs/guide/zh-CN.md#build)。

</details>
