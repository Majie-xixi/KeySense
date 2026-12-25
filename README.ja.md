<div align="center">

[简体中文](README.md)　·　[English](README.en.md)　·　**日本語**

# KeySense

**Windows 向け・完全オフラインの英文タッチタイピング練習＆打鍵診断デスクトップソフト**

6 文字の実在する英単語からスタートし、左右の手ガイドで正しい運指を習得。レッスン後には遅いキー組み合わせや誤打の傾向を可視化し、ワンクリックで弱点を集中特訓できます。

<p>
  <a href="https://github.com/Majie-xixi/KeySense/releases/latest">
    <img src="https://img.shields.io/github/v/release/Majie-xixi/KeySense?style=flat-square&color=b56e1a&label=Release" alt="Latest Release"/>
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%20x64-2b303b?style=flat-square" alt="Windows x64"/>
  <img src="https://img.shields.io/badge/.NET-10%20Self--Contained-3f4656?style=flat-square" alt=".NET 10 Self-Contained"/>
  <img src="https://img.shields.io/badge/Privacy-100%25%20Offline-2d6a4f?style=flat-square" alt="100% Offline"/>
</p>

<p>
  <a href="https://github.com/Majie-xixi/KeySense/releases/latest"><strong>↓ Windows x64 版をダウンロード</strong></a>
  &ensp;·&ensp; <a href="docs/guide/ja-JP.md">操作ガイド</a>
  &ensp;·&ensp; <a href="CHANGELOG.md">変更履歴</a>
  &ensp;·&ensp; <a href="docs/语言包.md">言語パック</a>
</p>

![lie の先頭で L キーと右手の薬指が光ります](docs/images/keystroke.svg)

</div>

---

## 主な特長

<table>
  <tr>
    <td width="50%" valign="top">
      <strong>実在する英単語で段階的にキーを解放</strong><br/>
      <kbd>E</kbd> <kbd>N</kbd> <kbd>I</kbd> <kbd>A</kbd> <kbd>R</kbd> <kbd>L</kbd> の 6 文字から <code>line</code>・<code>rain</code>・<code>lie</code> などの英単語で練習。サンプル数・初打正答率・相対速度をもとに新しい文字を少しずつ解放し、定着が落ちた文字は自動で復習します。
    </td>
    <td width="50%" valign="top">
      <strong>リアルタイム左右手ガイド</strong><br/>
      60% 仮想キーボードの両側に手の図を表示し、次に押すキーと担当の指が連動して点灯。打ち間違えても正しい指を示し続け、大文字や記号では反対側の小指と Shift キーが点灯します。
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>レッスン後の打鍵診断と弱点特訓</strong><br/>
      各レッスン終了時にキーごとの平均間隔（緑＝速い／赤＝遅い）を表示し、詰まりやすい<strong>キー遷移</strong>（例：<code>A → I</code>）や<strong>誤打方向</strong>（例：<code>E → R</code>）を矢印で可視化。矢印を選んでそのまま集中練習に入れます。
    </td>
    <td width="50%" valign="top">
      <strong>紙質感ライト＆ダークテーマ・途切れない入力体験</strong><br/>
      温かみのある紙面ライトとダークアンバーの 2 テーマを即時切替。静止した 3 行段落レイアウト、1 文字ごとの判定、自動レッスン移行に加え、連続練習の「無限流」や記録を残さない「テストモード」も搭載。
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <strong>期間別分析とローカル AI レポート</strong><br/>
      直前のレッスン・今日・直近 7 日・30 日の速度、正答率、指の負担、前回比を確認可能。外部 AI での振り返り用に構造化された弱点レポートをローカル生成でき、自動送信は一切行いません。
    </td>
    <td width="50%" valign="top">
      <strong>表示言語切替・バージョン別配置と自動ロールバック</strong><br/>
      画面右上で簡体字中国語 / English を即時切替でき、<code>Config/Languages/</code> に JSON 言語パックを追加可能。バージョン別ディレクトリ構成と SHA-256 検証により、起動失敗時は旧バージョンへ安全に自動復元します。
    </td>
  </tr>
</table>

---

## 画面イメージ

### 段階練習と左右手ガイド（ライトテーマ）

`E N I A R L` の 6 文字で 3 行の静止テキストを入力。入力済みの単語は緑になり、`lie` の先頭ではキーボードの <kbd>L</kbd> と右手の薬指が同時に光ります。

![段階練習と左右手ガイドのイメージ](docs/images/progressive.svg)

### レッスン後の打鍵分析（ダークテーマ）

レッスン終了と同時にキーボードが分析画面へ切り替わります。各キーの平均間隔（ms）と、`A → I`（350 ms・5 回）のような遅い遷移を矢印で表示し、そのまま弱点特訓へ移行できます。

![ダークテーマのレッスン後キーボード分析イメージ](docs/images/round-review.svg)

---

## 5 つの練習モード

| モード | 向いている用途 | 進め方 |
| --- | --- | --- |
| **段階練習（Progressive）** | 基礎からの習得・運指の矯正 | 6 文字の実単語から開始し、条件達成で文字を順次解放 |
| **全キー練習（All Keys）** | 26 文字全体の速度・安定性向上 | 全アルファベットを対象に遅い組み合わせや誤打を特定 |
| **標準運指（Drill）** | ホームポジションと指の移動定着 | F・J から 6 打鍵 1 組で練習し、別問題で復習 |
| **英文ラウンド（English）** | 英単語の連続入力リズム強化 | ラウンド単位で単語を練習し、復習セットへ進行 |
| **インポート特訓（Import）** | 独自課題や AI 作成メニューの練習 | ローカル JSON を読み込み、指定キー・遷移・英文を集中練習 |

> 段階練習と全キー練習では、ポーズ画面から **無限流**（10 語ごとにスペースで次セットへ進む連続練習）や、成績・解放進度に影響しない **テストモード** も利用できます。

---

## インストールと更新

- **初回インストール（推奨）**：[リリースページ](https://github.com/Majie-xixi/KeySense/releases/latest) から `KeySense-バージョン-Setup-win-x64.exe` をダウンロードして実行します。.NET 10 ランタイム同梱のため追加導入は不要です（ランチャーは Windows 標準の .NET Framework 4.8 を使用）。
- **ポータブル版**：`KeySense-バージョン-win-x64-layout2.zip` を書き込み可能な空フォルダへ展開し、ルート直下の `KeySense.exe` を起動します。
- **アプリ内アップデート（v0.12 以降）**：履歴画面から更新確認を実行すると、SHA-256 検証・新バージョン配置・起動確認まで自動で行います。
- **v0.7～v0.11 からの更新**：旧版を終了し、同じフォルダへ新版 Setup を上書きインストールしてください。`Data` を保持したまま新構成へ移行します（詳細は[更新手順](docs/guide/ja-JP.md#install)）。

---

## プライバシーとドキュメント

KeySense は **完全オフライン・ローカル優先** で動作します。練習データベース・設定・ログ・レポートはすべてお使いの PC 内にのみ保存され、アンインストール時も訓練データは保持されます。通信が発生するのは、手動で更新確認を行った際の GitHub Releases 参照のみです。

| ドキュメント | 内容 |
| --- | --- |
| [操作ガイド（日本語）](docs/guide/ja-JP.md) | 初期手順、運指ルール、ショートカット、採点・解放条件、バックアップ、FAQ |
| [インストール・更新設計](docs/安装与更新.md) | バージョン別ディレクトリ構造、更新切替、ロールバック仕様（簡体字中国語） |
| [言語パック作成ガイド](docs/语言包.md) | `Config/Languages/` へのカスタム JSON 言語パック追加方法（簡体字中国語） |
| [変更履歴](CHANGELOG.md) | 各バージョンの機能追加・修正内容 |

<details>
<summary>ソースからの実行・ビルド（Windows・.NET 10 SDK）</summary>

```powershell
dotnet test KeySense.slnx -c Release
dotnet run --project src/KeySense.App/KeySense.App.csproj -c Release
```

リリース用パッケージ生成・統合検証・Inno Setup ビルド手順は [操作ガイド・ソースからの実行](docs/guide/ja-JP.md#build) を参照してください。

</details>
