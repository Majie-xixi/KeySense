<a id="guide"></a>

# KeySense · User guide

[← Back to overview](../../README.en.md)　 / 　<a href="zh-CN.md">简体中文</a>　·　<strong>English</strong>　·　<a href="ja-JP.md">日本語</a>

This guide covers v0.15.0. Finger guides require v0.13.0 or later. The English interface requires v0.14.0 or later.

**Getting started**　[Installation](#install) · [First lesson](#start) · [Finger guide](#fingers)

**Practice and review**　[Practice modes](#modes) · [Shortcuts](#keys) · [Lesson review](#review)

**Settings and support**　[Backups and privacy](#data) · [Troubleshooting](#faq) · [Settings and custom drills](#settings) · [Build from source](#build)

<a id="install"></a>

## Installation

Use 64-bit Windows with .NET Framework 4.8 for the launcher. The trainer includes its own .NET 10 runtime.

| If you want to… | Follow these steps |
| --- | --- |
| Install KeySense | Open [Releases](https://github.com/Majie-xixi/KeySense/releases/latest), run `KeySense-<version>-Setup-win-x64.exe`, then launch KeySense from the Start menu. |
| Use the portable build | Extract the entire `KeySense-<version>-win-x64-layout2.zip` to an empty, writable folder. Run `KeySense.exe` at the top level. |
| Upgrade from v0.7–v0.11 | [Back up your data](#data), close KeySense and run Setup once in the original installation folder. Keep `Data` and any custom data folder. Never extract the ZIP over the old installation. |
| Update from v0.12 or later | Select **History → Check for updates** (v0.12–v0.13 shows **记录 / 分析 → 训练记录 → 检查更新**). Use Setup for launcher upgrades. |

[Installation details in Chinese](../安装与更新.md)

<a id="start"></a>

## First lesson

**Choose your language.** Select **English** or **简体中文** at the top right. The change is immediate, keeps your current lesson and is remembered next time. Both interfaces use English practice material and US QWERTY fingering.

1. **Find the home row.** Switch to English input and turn off Caps Lock. Rest your index fingers on the raised marks on F and J. Place your other fingers on `A S D` and `K L ;`, with your thumbs over the space bar.
2. **Choose a starting point.** Select **Start with six keys** to practice words like `line` and `rain` using `E N I A R L`. You can also pick a later stage or select **All keys**.
3. **Type at the cursor.** Press Space for every middle dot `·`, even at a line break. If you miss a key, the cursor stays put. Type the correct character to continue.
4. **Review or keep going.** Lessons default to 25 words. If there’s no dot after the last word, its final letter finishes the lesson. Pause to inspect the keyboard analysis, or type the first character of the next lesson.

To try the controls, select **Test mode**. Practice stays in memory and leaves your history, daily goal and unlocks unchanged. Select **Exit test** to return to your previous session.

![Figure 1 · Progressive practice and finger guides](../images/progressive.svg)

*Figure 1. Green marks completed characters. Start `lie` with your right ring finger on L. Both diagrams use fictional data.* [↗ Open diagram](../images/progressive.svg)

<a id="fingers"></a>

## Finger guide

The **focus key** at the top is the letter you practice most in the lesson. The hands and text below the lesson follow the **current character**. Here’s how to type `lie·` in Figure 1.

| Character | Key | Suggested finger |
| :---: | :---: | --- |
| `l` | <kbd>L</kbd> | Right ring finger |
| `i` | <kbd>I</kbd> | Right middle finger |
| `e` | <kbd>E</kbd> | Left middle finger |
| `·` | <kbd>Space</kbd> | Right thumb |

- **Capitals and symbols.** Hold Shift with the little finger of the opposite hand. For uppercase `L`, hold left Shift with your left little finger and press L with your right ring finger. Follow the text for keys outside the diagram, such as the number row.
- **Mistakes.** The hand still points to the intended key. KeySense recommends a finger based on the character. It cannot tell which finger you actually used.
- **Visibility.** In progressive and all-letter practice, **Hide keyboard** hides the keyboard while keeping the text hint. Select **Show keyboard** to bring the hands back. Pausing clears the highlight. The lesson review takes the place of the hands at the end.

<a id="modes"></a>

## Practice modes

In every mode, press Space when the middle dot `·` lights up, even at the end of a line. If the unlock requirements are cut off after a fingering round, hover over them to read the full message.

| Mode | Best for | Continue with |
| --- | --- | --- |
| Progressive | Build up from six letters, one new key at a time | Automatic next lesson |
| All keys | Practice all 26 letters from the outset | Automatic next lesson |
| Fingering | Start on F and J, work in groups of six keystrokes and retest | Space between groups, Enter after a round |
| Words | Practice English words and retest with fresh words | Enter after a round |
| Import | Load [local exercises](#settings) for a key, a pair or a sentence | Enter after a round |

Progressive and all-letter practice default to **15 lessons a day**. Complete at least 80% of the words for a lesson to count. With 25 words, you can skip up to five. For timed practice, press Esc and enable **Endless**. Press Space after each group of ten words. Scores and streaks carry over. The default goal is 15 minutes a day, tracked separately from lessons.

<details>
<summary>Unlocks, reviews and proficiency</summary>

Progressive practice unlocks letters in this order. Finger drills track their own progress.

```text
E N I A R L  →  T O S U D Y C G H P M K B W F V Z X Q J
```

- The focus key accounts for 30–40% of the letters. By default, unlocking requires 60 samples, at least 95% first-try accuracy, 60% relative speed and no skipped words in the lesson.
- Relative speed divides the median correct interval for unlocked keys by the median for the focus key. Each needs at least five valid intervals. A dash means there’s too little data.
- A drop in performance can bring a key back for review. Unlocked letters stay available. Manually moving forward or back preserves your history.
- Proficiency reflects both performance and sample size. In progressive practice the maximum rises from 1% for one sample to 10% for ten and reaches 100% at 60 samples. All-letter practice uses the last 40 attempts per key.

</details>

<a id="keys"></a>

## Shortcuts

| Key | During practice |
| --- | --- |
| Space | Type the space marked by `·`. Pressing early counts as a mistake on the current letter. |
| Esc | Pause or resume. Switching away from the window also pauses practice. |
| Tab | Skip a word or finger drill group and end the streak. |
| Backspace | Clear the error indicator at the current position by default. |
| Enter | Continue after a finger drill, word round or custom drill. |
| F11 | Toggle full screen. |

KeySense checks one character at a time and ignores pasted text. Use the button at the top right to switch between light and dark themes.

<a id="review"></a>

## Lesson review

The top bar shows the previous lesson or group. **WPM** counts five characters as one word, including spaces between words. **First-try accuracy** counts the first attempt at each non-space position. Correcting a mistake keeps the original result.

![Figure 2 · Key pairs and targeted practice](../images/round-review.svg)

*Figure 2. The average interval for this lesson was 225 ms. The highlighted A → I transition took 350 ms on average.* [↗ Open diagram](../images/round-review.svg)

Keycaps show average intervals in milliseconds. Green is faster than the round average, red is slower, and `—` means no valid timing. The side panel shows up to three routes, or one in a compact window.

| Example | Meaning | What to practice |
| --- | --- | --- |
| Pairs · `A → I`, 350 ms, 5 samples | Five consecutive A and I pairs within words, both correct on the first try | The transition in `rail` or `rain` |
| Slips · `E → R`, 3 errors | The target was E, but the first attempt was R three times | The target E |

In progressive or all-letter practice, click an arrow or route and choose **Practice**. Press Enter when the drill ends to return. To skip the review, type the next lesson’s first character or press Tab to skip its first word.

Open **History → Key analysis** to select **Last lesson**, today, the last 7 days or the last 30 days. **Compare** compares the last complete recorded session with its predecessor, or a date range with the immediately preceding range of equal length. Select a key or route and choose **Start drill**.

<details>
<summary>Reading the charts and scores</summary>

- Larger dots indicate more first attempts. Charts cover the letters and `;`, `,`, `.` and `/`. Finger workload is an estimate based on standard fingering. Rankings favor pairs with at least three valid samples.
- Lesson WPM uses active time across the lesson. The top bar compares results in the same mode. Accuracy changes are in percentage points. A dash means no baseline yet.
- In progressive and all-letter practice, a correct first attempt earns 1 point, a focus key earns 2 extra and a flawless word earns 5 extra. Streaks of 25, 50 and 100 earn 10, 25 and 60 bonus points. Errors and skips break a streak. Scores reset with each regular lesson.

</details>

<a id="data"></a>

### Same-finger drills

KeySense checks the last 10 regular rounds locally for repeated mix-ups between two or three keys assigned to the same finger on a standard QWERTY keyboard. It cannot detect which finger you actually used. Look for a suggestion in the Progressive or Continuous summary, or open keyboard analysis to see the counts. Press Enter after the drill to return to your previous mode.

Review intervals range from 1 to 7 days. Regular practice determines whether a suggestion stays active. Drills and interrupted rounds are excluded from the mix-up rate.

## Backups and privacy

Open **History → Open data folder** to find the active library. The installed build defaults to `Data` inside the installation folder. The portable build defaults to `%LocalAppData%\KeySense`. Versions share the location through `data-root.txt`, so a previously selected folder can still be active.

1. **Back up.** Locate the folder, exit KeySense normally and wait for it to close. Copy the entire folder outside the installation and any Git repository. Check that the copy contains `Database/keysense.db`.
2. **Move.** In **History**, select **Change folder**. Choose an empty folder to copy the library and keep the original. Choosing an existing library switches to it without merging records.
3. **Restore.** Back up your current library first. Copy the backup you want to restore to a new, writable folder. Use **Change folder** to choose the folder containing `Database`. Verify your latest lesson after the app restarts.

Uninstalling keeps your data. Share the original release files only. Keep personal settings, history, reports, screenshots and backups private.

<details>
<summary>Network access, reports and update logs</summary>

Training, word selection, analysis and report generation work offline. **AI report** lets you preview and copy a report for today or the last 7 or 30 days. KeySense never sends it to an external AI service automatically. Reports go to `Reports/`, weakness summaries to `AI/weaknesses.json` and monthly logs to `Logs/training/`.

**Check for updates** contacts GitHub on request. The updater verifies the ZIP’s SHA-256 and file manifest and stages the new build in its own `Application/<version>` folder. It switches the default after the new build opens the library and main window. If startup validation fails, it tries to restart the previous build. See `Updates/update.log` under the installation folder. Reverting the program leaves database changes in place.

</details>

<a id="faq"></a>

## Troubleshooting

| Symptom | What to do |
| --- | --- |
| I want to add a language | Open **History → Open data folder**. Put a [JSON language pack](../../src/KeySense.Core/Languages/en-US.json) in `Config/Languages/` and restart. Give it a unique `code` and native `name`. Keep the keys and numbered placeholders. Missing strings fall back to Simplified Chinese. |
| The hands are missing | Check for v0.13.0 or later. Resume practice and select **Show keyboard**. If a review is open, type the next lesson’s first character. |
| The cursor stops at a word boundary | Press Space for `·`, even at the end of a line. |
| Proficiency is high but the next letter is locked | Check for 60 samples, both accuracy and speed thresholds, and a lesson with no skips. |
| Yesterday’s goal is still visible after midnight | Resume typing. The goal uses the local date, but an idle window can keep the old display until the next input. No restart is required. |
| A save failed | Reconnect the data drive, check write access and select **Retry save**. Forcing the app to close may lose unsaved practice. |
| An older version cannot find an x64 update | Choose **Open Releases** (打开发布页) and follow the [Setup upgrade steps](#install). |

<a id="settings"></a>

## Settings and custom drills

<details>
<summary>Lesson length, goals, unlock thresholds and editing</summary>

Edit these fields in `Config/algorithm.json` in the active data folder, then restart KeySense.

| Field | Default | Meaning |
| --- | --- | --- |
| `lessonWords` | `25` | 5–100 words per lesson |
| `dailyMinutes` | `15` | 1–240 lessons per day or minutes in endless mode |
| `courseAccuracy` | `0.95` | Minimum first-try accuracy |
| `courseSpeed` | `0.60` | Minimum relative speed |
| `allowBackspace` | `false` | Set to `true` to move back within a word. Retyping preserves first attempts and earns no duplicate points. |

Theme, keyboard visibility and endless mode are stored in `Config/theme.txt`, `Config/show-keyboard.txt` and `Config/endless.txt`.

</details>

<details>
<summary>Import a finger drill or an English exercise</summary>

Create the two UTF-8 files from **one** example in the data folder’s `AI/` subfolder. Select **Import**. Both files must use the same `planId`. Training and review texts must differ and cover the target. Limit each exercise to 140 characters and each word to 32 characters.

**Finger drill.** Use unlocked keys. This example uses F and J.

`training_plan.json`

```json
{"version":1,"planId":"demo","targets":["fj"],"exerciseIds":["a","b"]}
```

`exercises.json`

```json
{"version":1,"planId":"demo","exercises":[{"id":"a","text":"fj jf fjfj","review":false},{"id":"b","text":"jfj fjj","review":true}]}
```

**English exercise.** With `"mode":"english"`, you can use printable ASCII at any stage. Target matching ignores case when importing. Typing is case-sensitive.

`training_plan.json`

```json
{"version":1,"mode":"english","planId":"english-pl","targets":["pl"],"exerciseIds":["a","b"]}
```

`exercises.json`

```json
{"version":1,"planId":"english-pl","exercises":[{"id":"a","text":"Please reply quickly.","review":false},{"id":"b","text":"Don't play!","review":true}]}
```

</details>

<a id="build"></a>

## Build from source

On Windows, install the .NET 10 SDK. The first restore needs NuGet access. Run these commands from the repository root.

```powershell
dotnet test KeySense.slnx -c Release
dotnet run --project src/KeySense.App/KeySense.App.csproj -c Release
```

<details>
<summary>Package, test and build the installer</summary>

```powershell
[xml]$props = Get-Content Directory.Build.props
$v = $props.Project.PropertyGroup.Version
$out = "dist/KeySense-$v-win-x64-layout2"
./src/Installer/Publish.ps1
./tests/Deployment.ps1
$env:KEYSENSE_TEST_ZIP = (Get-Item "$out.zip").FullName
dotnet test KeySense.slnx -c Release -m:1
$smoke = Start-Process -FilePath "$out/KeySense.exe" -ArgumentList "--smoke" -WindowStyle Hidden -Wait -PassThru
if ($smoke.ExitCode -ne 0) { throw "Smoke test failed" }
./src/Installer/Build.ps1
```

The installer script downloads and verifies Inno Setup on first use. [Directory.Build.props](../../Directory.Build.props) sets the version. The [release workflow](../../.github/workflows/release.yml) runs for matching version tags and produces the ZIP, installer and SHA-256 files.

</details>

[↑ Back to contents](#guide)
