<div align="center">

[简体中文](README.md)　·　**English**　·　[日本語](README.ja.md)

# KeySense

**100% offline Windows touch-typing trainer — real-word progression, live hand guides, post-lesson diagnostics & same-finger coaching**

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
  <a href="https://github.com/Majie-xixi/KeySense/releases/latest"><strong>↓ Download for Windows x64</strong></a>
  &ensp;·&ensp; <a href="docs/guide/en-US.md">User Guide</a>
  &ensp;·&ensp; <a href="CHANGELOG.md">Changelog</a>
  &ensp;·&ensp; <a href="docs/语言包.md">Language Packs</a>
</p>

![The L key and right ring finger light up for lie](docs/images/keystroke.svg)

</div>

---

### 1. Real-Word Progression from 6 Keys · Synchronized Hand Guides

Skip meaningless gibberish drills. Start with <kbd>E</kbd> <kbd>N</kbd> <kbd>I</kbd> <kbd>A</kbd> <kbd>R</kbd> <kbd>L</kbd> and type real English words like `lie`, `ale`, `rail`, and `line` from minute one. New letters unlock automatically once sample count, first-hit accuracy, and relative speed meet target thresholds—backed by a live 60% keyboard, top-down hand diagrams, and a calm warm-paper light theme (with one-click dark mode toggle).

<img src="docs/images/progressive-light.png" alt="Progressive typing practice and live hand guide in warm paper light theme" width="100%"/>

---

### 2. Miskeys Keep the Proper Finger Lit · Instant UI Language Switching

When you mistype, the caret stays put and marks the key red while the hand diagram keeps highlighting the right finger to press (uppercase letters and shifted symbols automatically highlight the opposite little finger and Shift key). Switch live between **English** and **Simplified Chinese** at the top right without losing lesson progress, or drop custom JSON packs into `Config/Languages/`.

<table>
  <tr>
    <td width="50%">
      <img src="docs/images/wrong-finger-en-light.png" alt="English UI keeping proper finger highlighted on miskey" width="100%"/>
      <p align="center"><sub>English UI · Proper finger cue stays lit on miskey</sub></p>
    </td>
    <td width="50%">
      <img src="docs/images/wrong-finger-light.png" alt="Simplified Chinese UI switched on the fly" width="100%"/>
      <p align="center"><sub>Switch live to Simplified Chinese or custom JSON packs</sub></p>
    </td>
  </tr>
</table>

---

### 3. Instant Post-Lesson Heatmap & One-Click Bigram Drills

Finish a lesson and the keyboard immediately turns into a round diagnostic: each key shows its average interval in milliseconds (green fast, red slow), while amber arrows trace slow transitions (e.g. `A → R · 350 ms`) and recurring slips. Click the weak-spot drill button to practice that exact transition right away (strictly within unlocked keys during Progressive mode), or type the first key of the next lesson to keep flowing.

<img src="docs/images/round-review-light.png" alt="Post-lesson keyboard heatmap and bigram arrows in warm paper light theme" width="100%"/>

---

### 4. Multi-Range Analytics, Same-Finger Coaching & Local AI Reports

Open **History → Key analysis** to review Speed, Errors, Pairs, Slips, Finger load, and session-over-session comparisons across **Last lesson, Today, Last 7 days, and Last 30 days**. KeySense also detects recurring **same-finger key confusions** across your recent lessons and schedules spaced reviews. Generate structured weakness reports locally to paste into any external AI—your SQLite history stays strictly on your computer.

<img src="docs/images/analysis-light.png" alt="Multi-range keystroke analytics panel in warm paper light theme" width="100%"/>

<p align="center"><sub>All screenshots above are rendered from v0.15.3 in the warm paper light theme using synthetic demo data (dark mode available at the top right).</sub></p>

---

## Five Practice Modes

| Mode | Best For | Highlights |
| --- | --- | --- |
| **Progressive** | Beginners & rebuilding clean touch typing | Starts with 6 keys using real words; auto-unlocks & schedules review |
| **All keys** | Refining full-keyboard fluency & speed | Covers all 26 letters while surfacing slow pairs, same-finger slips & typos |
| **Fingering** | Reinforcing home-row anchors & reaches | Starts from F / J in 6-keystroke drills with dot `·` space cues & fresh retests |
| **Words** | Building word-by-word rhythm | Round-based English word practice and review |
| **Import** | Custom targets or AI-designed plans | Load local JSON plans for targeted keys, bigrams, or sentences |

> Progressive and All keys also support **Endless mode** (10-word batches with continuous score & streak) and in-memory **Test mode** (warm up without affecting history or unlock progress).

---

## Install, Updates & Privacy

- **Ready out of the box**: Download `KeySense-<version>-Setup-win-x64.exe` from [Releases](https://github.com/Majie-xixi/KeySense/releases/latest) (.NET 10 bundled; portable `layout2.zip` also available; launcher uses built-in .NET Framework 4.8).
- **Versioned updates with rollback**: From v0.12+, update in-app via **History → Check for updates** with SHA-256 verification, side-by-side versioned deployment, and automatic rollback on startup failure. Upgrading from v0.7–v0.11 only requires running the new Setup in your original folder.
- **100% offline & local-first**: All databases, settings, and reports stay in your local `Data` folder and survive uninstalls. The only network call is checking GitHub Releases when you click **Check for updates**.
- **Transparent builds & SmartScreen**: Releases are built automatically by GitHub Actions from this public repository with `.sha256` checksums. Because the project does not yet use a commercial code-signing certificate, Windows SmartScreen may warn on first install—verify the release URL and choose **More info → Run anyway**.

---

**More Docs:** [Full User Guide](docs/guide/en-US.md) · [Install & Update Architecture](docs/安装与更新.md) · [Language Pack Guide](docs/语言包.md) · [Changelog](CHANGELOG.md) · [GPL-3.0 License](LICENSE)

<details>
<summary>Run from Source (Windows · .NET 10 SDK)</summary>

```powershell
dotnet test KeySense.slnx -c Release
dotnet run --project src/KeySense.App/KeySense.App.csproj -c Release
```

For full packaging and installer commands, see [User Guide · Build from Source](docs/guide/en-US.md#build).

</details>
