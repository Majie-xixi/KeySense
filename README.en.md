<div align="center">

[简体中文](README.md)　·　**English**　·　[日本語](README.ja.md)

# KeySense

**100% offline Windows touch-typing trainer — real-word progression, live hand guides & post-lesson keystroke diagnostics**

<p>
  <a href="https://github.com/Majie-xixi/KeySense/releases/latest">
    <img src="https://img.shields.io/github/v/release/Majie-xixi/KeySense?style=flat-square&color=b56e1a&label=Release" alt="Latest Release"/>
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%20x64-2b303b?style=flat-square" alt="Windows x64"/>
  <img src="https://img.shields.io/badge/.NET-10%20Self--Contained-3f4656?style=flat-square" alt=".NET 10 Self-Contained"/>
  <img src="https://img.shields.io/badge/Privacy-100%25%20Offline-2d6a4f?style=flat-square" alt="100% Offline"/>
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

Skip meaningless gibberish drills. Start with <kbd>E</kbd> <kbd>N</kbd> <kbd>I</kbd> <kbd>A</kbd> <kbd>R</kbd> <kbd>L</kbd> and type real English words like `ale`, `lie`, `rail`, and `line` from minute one. New letters unlock automatically once sample count, first-hit accuracy, and relative speed meet target thresholds—backed by a live 60% keyboard, top-down hand diagrams, and instant warm-paper light / dark themes.

<img src="docs/images/progressive-light.png" alt="Progressive typing practice and live hand guide in warm paper light theme" width="100%"/>

---

### 2. Miskeys Keep the Proper Finger Lit · Instant UI Language Switching

When you mistype, the caret stays put and marks the key red while the hand diagram keeps highlighting the right finger to press (uppercase letters and shifted symbols automatically highlight the opposite little finger and Shift key). Switch live between **English** and **Simplified Chinese** at the top right without losing lesson progress, or drop custom JSON packs into `Config/Languages/`.

<table>
  <tr>
    <td width="50%">
      <img src="docs/images/wrong-finger-en.png" alt="English UI in dark theme keeping proper finger highlighted on miskey" width="100%"/>
      <p align="center"><sub>English UI · Dark theme with proper finger cue retained on typo</sub></p>
    </td>
    <td width="50%">
      <img src="docs/images/wrong-finger-dark.png" alt="Simplified Chinese UI switched on the fly" width="100%"/>
      <p align="center"><sub>Switch live to Simplified Chinese or custom JSON language packs</sub></p>
    </td>
  </tr>
</table>

---

### 3. Instant Post-Lesson Heatmap & One-Click Bigram Drills

Finish a lesson and the keyboard immediately turns into a round diagnostic: each key shows its average interval in milliseconds (green fast, red slow), while gold arrows trace slow transitions (e.g. `A → R · 350 ms`) and recurring slips. Click the highlighted weak-spot drill button to practice that exact transition right away, or simply type the first key of the next lesson to keep flowing.

<img src="docs/images/round-review-dark.png" alt="Post-lesson keyboard heatmap and bigram arrows in dark theme" width="100%"/>

---

### 4. Multi-Range Keystroke Analytics & Local AI Reports

Open **History → Key analysis** to review Speed, Errors, Pairs, Slips, Finger load, and session-over-session comparisons across **Last lesson, Today, Last 7 days, and Last 30 days**. Generate structured weakness reports locally to paste into any external AI—your SQLite history stays strictly on your computer.

<img src="docs/images/analysis-dark.png" alt="Multi-range keystroke analytics panel" width="100%"/>

<p align="center"><sub>All screenshots above are rendered from v0.14.0 using synthetic demo data.</sub></p>

---

## Five Practice Modes

| Mode | Best For | Highlights |
| --- | --- | --- |
| **Progressive** | Beginners & rebuilding clean touch typing | Starts with 6 keys using real words; auto-unlocks & schedules review |
| **All keys** | Refining full-keyboard fluency & speed | Covers all 26 letters while surfacing slow pairs & slips |
| **Fingering** | Build home-row accuracy and reach | Start with F and J in groups of six. Press Space at each highlighted `·`, then retest with new groups |
| **Words** | Building word-by-word rhythm | Round-based English word practice and review |
| **Import** | Custom targets or AI-designed plans | Load local JSON plans for targeted keys, bigrams, or sentences |

> Progressive and All keys also support **Endless mode** (10-word batches with continuous score & streak) and in-memory **Test mode** (warm up without affecting history or unlock progress).

---

## Install, Updates & Privacy

- **Ready out of the box**: Download `KeySense-<version>-Setup-win-x64.exe` from [Releases](https://github.com/Majie-xixi/KeySense/releases/latest) (.NET 10 bundled; portable `layout2.zip` also available; launcher uses built-in .NET Framework 4.8).
- **Versioned updates with rollback**: From v0.12+, update in-app via **History → Check for updates** with SHA-256 verification, side-by-side versioned deployment, and automatic rollback on startup failure. Upgrading from v0.7–v0.11 only requires running the new Setup in your original folder.
- **100% offline & local-first**: All databases, settings, and reports stay in your local `Data` folder and survive uninstalls. The only network call is checking GitHub Releases when you click **Check for updates**.

---

**More Docs:** [Full User Guide](docs/guide/en-US.md) · [Install & Update Architecture](docs/安装与更新.md) · [Language Pack Guide](docs/语言包.md) · [Changelog](CHANGELOG.md)

<details>
<summary>Run from Source (Windows · .NET 10 SDK)</summary>

```powershell
dotnet test KeySense.slnx -c Release
dotnet run --project src/KeySense.App/KeySense.App.csproj -c Release
```

For full packaging and installer commands, see [User Guide · Build from Source](docs/guide/en-US.md#build).

</details>
