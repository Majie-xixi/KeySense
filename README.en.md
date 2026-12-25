<div align="center">

[简体中文](README.md)　·　**English**　·　[日本語](README.ja.md)

# KeySense

**An offline Windows desktop touch-typing trainer with live finger cues and keystroke diagnostics**

Start with six letters using real English words, build muscle memory with synchronized hand guides, and turn slow transitions or recurring typos into instant focused drills.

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

## Highlights

<table>
  <tr>
    <td width="50%" valign="top">
      <strong>Progressive Real-Word Unlocking</strong><br/>
      Start with <kbd>E</kbd> <kbd>N</kbd> <kbd>I</kbd> <kbd>A</kbd> <kbd>R</kbd> <kbd>L</kbd> and type real words like <code>line</code>, <code>rain</code>, and <code>lie</code> from minute one. New keys unlock based on sample count, first-hit accuracy, and relative speed, with automatic review when older keys slip.
    </td>
    <td width="50%" valign="top">
      <strong>Synchronized Live Hand Guides</strong><br/>
      Top-down left and right hand diagrams flank the 60% keyboard and light up in lockstep with the cursor. Miskeys keep the proper finger highlighted; uppercase letters and shifted symbols light the opposite little finger and Shift key.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>Post-Lesson Keystroke Diagnostics &amp; Weak-Spot Drills</strong><br/>
      Every lesson ends with a keyboard latency heatmap (green fast, red slow) plus directional arrows for slow <strong>bigrams</strong> (e.g. <code>A → I</code>) and <strong>mis-hits</strong> (e.g. <code>E → R</code>). Select any route and click <strong>Practice</strong> to drill it immediately.
    </td>
    <td width="50%" valign="top">
      <strong>Warm Paper &amp; Dark Themes · Uninterrupted Flow</strong><br/>
      Switch instantly between warm paper light and dark amber themes. Static paragraph layout, per-character checking, automatic lesson flow, optional <strong>Endless</strong> mode, and an in-memory <strong>Test mode</strong> for pressure-free warmups.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>Multi-Range Analytics &amp; Local AI Reports</strong><br/>
      Inspect speed, accuracy, finger load, and period-over-period comparisons across Last Lesson, Today, 7 Days, and 30 Days. Generate structured weakness reports locally to paste into any external AI—nothing is ever uploaded automatically.
    </td>
    <td width="50%" valign="top">
      <strong>Live UI Localization · Versioned Updates with Rollback</strong><br/>
      Switch between English and Simplified Chinese on the fly, or drop JSON language packs into <code>Config/Languages/</code>. Versioned installation layout verifies SHA-256 manifests and rolls back automatically if a new version fails startup checks.
    </td>
  </tr>
</table>

---

## Interface Preview

### Progressive Practice & Live Finger Cues (Light Paper Theme)

With `E N I A R L` unlocked, three static lines stay steady as you type. Completed words turn green; at `lie`, the focus key, keyboard <kbd>L</kbd>, and right ring finger light up together.

![Progressive practice preview with live finger guides](docs/images/progressive.svg)

### Post-Lesson Diagnostics & Bigram Routes (Dark Theme)

Finishing a lesson switches the keyboard into an instant round review: each cap shows average interval in milliseconds, while gold arrows highlight slower transitions like `A → I` (350 ms · 5 samples) for one-click targeted drills.

![Dark theme post-lesson keyboard analysis with A to I route](docs/images/round-review.svg)

---

## Five Practice Modes

| Mode | Best For | Flow & Progression |
| --- | --- | --- |
| **Progressive** | Beginners & rebuilding clean touch typing | Starts with 6 keys using real words; unlocks new letters automatically |
| **All Keys** | Experienced typists refining rhythm & speed | Practices all 26 letters while surfacing slow bigrams and frequent typos |
| **Home Row / Drill** | Reinforcing finger zones & reaches | Starts from F / J in 6-keystroke groups with fresh review sets |
| **English Rounds** | Building real-word fluency round by round | Word rounds followed by fresh review words |
| **Imported Drills** | Custom targets or AI-planned workouts | Load local JSON plans for specific keys, pairs, or English sentences |

> Progressive and All Keys also support **Endless mode** (10-word batches with continuous streaks and score) and **Test mode** (in-memory only, keeping your official history and unlock progress untouched).

---

## Install & Update

- **First-time install (recommended)**: Download `KeySense-<version>-Setup-win-x64.exe` from the [Releases page](https://github.com/Majie-xixi/KeySense/releases/latest). The app bundles .NET 10 self-contained (the launcher uses Windows' built-in .NET Framework 4.8).
- **Portable ZIP**: Extract `KeySense-<version>-win-x64-layout2.zip` into an empty writable folder and run `KeySense.exe` in the root.
- **In-app updates (v0.12+)**: Open **History → Check for updates** for SHA-256 verified downloads, side-by-side versioned installation, and automatic rollback.
- **Upgrading from v0.7–v0.11**: Exit the old app and run the new Setup in your original folder to keep your `Data` folder and safely clean up legacy files (see [upgrade steps](docs/guide/en-US.md#install)).

---

## Privacy & Documentation

KeySense is **local-first and offline by default**: your SQLite training database, settings, logs, and reports live strictly on your machine and are preserved on uninstall. The only network request happens when you manually click **Check for updates** (GitHub Releases).

| Guide | What's Inside |
| --- | --- |
| [Full User Guide](docs/guide/en-US.md) | First lesson, finger rules, shortcuts, scoring & unlock thresholds, backups, FAQ |
| [Install & Update Architecture](docs/安装与更新.md) | Versioned directory layout, two-phase update activation, rollback boundaries (zh-CN) |
| [Language Pack Guide](docs/语言包.md) | Installing and authoring custom JSON UI packs in `Config/Languages/` (zh-CN) |
| [Changelog](CHANGELOG.md) | Release history and feature notes |

<details>
<summary>Run & Build from Source (Windows · .NET 10 SDK)</summary>

```powershell
dotnet test KeySense.slnx -c Release
dotnet run --project src/KeySense.App/KeySense.App.csproj -c Release
```

For full self-contained packaging, deployment integration tests, and Inno Setup build commands, see [User Guide · Build from Source](docs/guide/en-US.md#build).

</details>
