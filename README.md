<div align="center">

**简体中文**　·　[English](README.en.md)　·　[日本語](README.ja.md)

# KeySense · 键感

**在 Windows 上 100% 离线练习英文盲打 —— 真词渐进、双手指法、课末击键诊断与同指纠错**

<p>
  <a href="https://github.com/Majie-xixi/KeySense/releases/latest">
    <img src="https://img.shields.io/github/v/release/Majie-xixi/KeySense?style=flat-square&color=b56e1a&label=Release" alt="Latest Release"/>
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%20x64-2b303b?style=flat-square" alt="Windows x64"/>
  <img src="https://img.shields.io/badge/.NET-10%20Self--Contained-3f4656?style=flat-square" alt=".NET 10 Self-Contained"/>
  <img src="https://img.shields.io/badge/Privacy-100%25%20Offline-2d6a4f?style=flat-square" alt="100% Offline"/>
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-GPL--3.0-4a5568?style=flat-square" alt="GPL-3.0 License"/>
  </a>
</p>

<p>
  <a href="https://github.com/Majie-xixi/KeySense/releases/latest"><strong>↓ 下载 Windows x64 安装包</strong></a>
  &ensp;·&ensp; <a href="docs/guide/zh-CN.md">完整使用手册</a>
  &ensp;·&ensp; <a href="CHANGELOG.md">更新记录</a>
  &ensp;·&ensp; <a href="docs/语言包.md">自定义语言包</a>
</p>

![练到 lie 时，L 键和右手无名指同时亮起](docs/images/keystroke.svg)

</div>

---

### 1. 从 6 个字母敲真词 · 实时双手指法联动

告别枯燥的无意义字母堆砌。从 <kbd>E</kbd> <kbd>N</kbd> <kbd>I</kbd> <kbd>A</kbd> <kbd>R</kbd> <kbd>L</kbd> 六键起步，全程练习 `lie`、`ale`、`rail`、`line` 等真实英文词；随着重点键样本量、首击准确率和相对速度达标，自动逐个解锁新字母。下方 60% 虚拟键盘与俯视双手实时联动，温润纸感浅色（亦支持一键切换深色主题）让长时间练习更舒适。

<img src="docs/images/progressive-light.png" alt="温润纸感浅色主题下的渐进训练与双手指法提示" width="100%"/>

---

### 2. 按错不丢正确指法 · 右上角中英实时切换

打错字符时，光标停在原位并用红色标记错按，但对应手形依然亮起正确的推荐手指（大写字母与组合符号还会自动亮起对侧小指 + Shift）。右上角可即时切换 **简体中文 / English**，切换过程保留当前进度与得分；也支持把自定义 JSON 放进 `Config/Languages/` 扩展任意界面语言。

<table>
  <tr>
    <td width="50%">
      <img src="docs/images/wrong-finger-light.png" alt="错按标红时左侧手形仍指向正确手指" width="100%"/>
      <p align="center"><sub>错按标红纠偏 · 左侧手形依然指向正确手指</sub></p>
    </td>
    <td width="50%">
      <img src="docs/images/wrong-finger-en-light.png" alt="右上角实时切换至 English 界面" width="100%"/>
      <p align="center"><sub>右上角一键切换 English · 进度与指法实时同步</sub></p>
    </td>
  </tr>
</table>

---

### 3. 课末自动出击键热力图，点一下专练慢键对

敲完一课无需跳转页面，下方键盘直接变身为**当轮击键诊断**：键帽标注各键平均毫秒耗时（绿快红慢），金色曲线标出拖慢节奏的键对（如 `A → R · 350 ms`）以及高频误触方向。点击右上 **「练此弱点」** 立刻进入专项强化（渐进模式下严格限定在已解锁键位范围内），或直接敲下一课首键无缝继续。

<img src="docs/images/round-review-light.png" alt="课末即时键盘热力与键对箭头分析" width="100%"/>

---

### 4. 多周期击键分析 · 同指智能纠错与本机 AI 报告

在「记录 / 分析 → 击键分析」中，可按 **上一课 / 今天 / 近 7 天 / 近 30 天** 查看速度、错误、键对、误触、手指负荷与历史对比；程序还会自动从最近 10 轮日常练习中识别**同一根手指常按混的键位**并安排间隔复习。也可在本机一键生成结构化弱点报告，复制给任意外部 AI 辅助复盘——所有数据留在本地 SQLite，绝不私自联网上传。

<img src="docs/images/analysis-light.png" alt="多周期深度击键分析面板" width="100%"/>

<p align="center"><sub>以上界面截图均由虚构样例数据在 v0.15.3 温润纸感浅色主题下实机渲染生成（右上角可随时切换深色模式）。</sub></p>

---

## 五种训练模式

| 模式 | 适合谁 / 练什么 | 特点 |
| --- | --- | --- |
| **渐进训练** | 零基础或重塑标准指法 | 6 键真词起步，达标自动解锁新键，旧键退步自动复习 |
| **全键训练** | 已有基础，提升流畅度与速度 | 覆盖 26 字母，持续捕捉慢速键对、同指混淆与高频误触 |
| **标准指法** | 巩固基准键与跨排移动 | 从 F / J 起步，每组 6 次击键，中点 `·` 提示空格，练完换题复测 |
| **英文逐轮** | 强化完整英文词组手感 | 逐轮单词练习与复测 |
| **导入专项** | 配合个人目标或 AI 计划精练 | 导入本地 JSON，自定义指定按键、键对或英文句子 |

> 渐进与全键模式还支持 **「无限流」**（每 10 词按空格换组、连对与得分持续累积）和仅内存运行的 **「测试模式」**（随时试手感，不计入正式记录与解锁进度）。

---

## 安装、更新与本地隐私

- **开箱即用**：在 [Releases 发布页](https://github.com/Majie-xixi/KeySense/releases/latest)下载 `KeySense-版本号-Setup-win-x64.exe` 安装（自带 .NET 10，无需额外环境；也提供免安装 `layout2.zip` 便携包）。
- **版本化在线更新与自动回滚**：v0.12 起可在「记录 / 分析 → 训练记录 → 检查更新」一键升级；自动校验 SHA-256 与逐文件清单，新版启动验证失败自动回退上一版本。从 v0.7～v0.11 升级请先退出旧版并用新版 Setup 覆盖原目录。
- **100% 离线本地优先**：所有训练库、配置与报告仅保存在本机 `Data`（或自定义目录），卸载默认保留数据；仅在你主动点击「检查更新」时访问 GitHub Releases。
- **构建透明与 SmartScreen 提示**：所有发布包均由 GitHub Actions 从公开源码自动构建并附带 `.sha256` 校验文件。因暂未购置商业代码签名证书，首次运行安装程序如遇 Windows SmartScreen 提示，核对来自本发布页后点击「更多信息 → 仍要运行」即可。

---

**延伸文档：** [完整使用手册](docs/guide/zh-CN.md) · [安装与更新架构](docs/安装与更新.md) · [界面语言包指南](docs/语言包.md) · [更新记录](CHANGELOG.md) · [GPL-3.0 许可证](LICENSE)

<details>
<summary>从源码运行（Windows · .NET 10 SDK）</summary>

```powershell
dotnet test KeySense.slnx -c Release
dotnet run --project src/KeySense.App/KeySense.App.csproj -c Release
```

完整打包与构建脚本见[使用手册 · 从源码运行](docs/guide/zh-CN.md#build)。

</details>
