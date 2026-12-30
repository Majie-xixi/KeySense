<div align="center">

[简体中文](README.md)　·　[English](README.en.md)　·　**日本語**

# KeySense

**完全オフラインの Windows 英文タイピング練習ソフト —— 実単語の段階解放・左右手ガイド・打鍵診断＆同指コーチング**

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
  <a href="https://github.com/Majie-xixi/KeySense/releases/latest"><strong>↓ Windows x64 版をダウンロード</strong></a>
  &ensp;·&ensp; <a href="docs/guide/ja-JP.md">操作ガイド</a>
  &ensp;·&ensp; <a href="CHANGELOG.md">変更履歴</a>
  &ensp;·&ensp; <a href="docs/语言包.md">言語パック</a>
</p>

![lie の先頭で L キーと右手の薬指が光ります](docs/images/keystroke.svg)

</div>

---

### 1. 6 文字の実単語から段階解放 · 左右手ガイドと連動

意味のない羅列を打ち続ける必要はありません。<kbd>E</kbd> <kbd>N</kbd> <kbd>I</kbd> <kbd>A</kbd> <kbd>R</kbd> <kbd>L</kbd> の 6 文字から `lie`・`ale`・`rail`・`line` などの英単語で練習し、サンプル数・初打正答率・相対速度が基準を満たすと新しい文字が自動で解放されます。60% 仮想キーボードと左右の手の図がカーソルに連動し、目に優しい紙質感ライトテーマ（ワンクリックでダーク切替も可能）で快適に続けられます。

<img src="docs/images/progressive-light.png" alt="紙質感ライトテーマでの段階練習と左右手ガイド" width="100%"/>

---

### 2. 誤打しても正しい指を案内 · 表示言語をリアルタイム切替

打ち間違えてもカーソルはその場に留まり、キーを赤く示しつつ手の図は正しい担当の指を点灯し続けます（大文字や記号では反対側の小指と Shift も自動点灯）。右上のメニューから **English / 簡体字中国語** を練習を止めずに即時切替でき、`Config/Languages/` に JSON を追加して任意の表示言語へ拡張できます。

<table>
  <tr>
    <td width="50%">
      <img src="docs/images/wrong-finger-en-light.png" alt="紙質感ライトテーマ・English UI での誤打ガイド表示" width="100%"/>
      <p align="center"><sub>English UI · 誤打しても正しい指ガイドを維持</sub></p>
    </td>
    <td width="50%">
      <img src="docs/images/wrong-finger-light.png" alt="簡体字中国語 UI へのリアルタイム切替" width="100%"/>
      <p align="center"><sub>進行中のまま即時言語切替・カスタム JSON 言語パック対応</sub></p>
    </td>
  </tr>
</table>

---

### 3. レッスン直後に打鍵ヒートマップを表示、そのまま弱点特訓

レッスン終了と同時にキーボードが当回の診断画面へ切り替わります。各キーの平均間隔（ms・緑＝速い／赤＝遅い）と、詰まりやすい遷移（例：`A → R · 350 ms`）や誤打方向を矢印で表示。右上のボタンからそのまま弱点特訓に入れるほか（段階練習中は解放済みキーの範囲内だけで出題）、次のレッスンの 1 文字目を打てばシームレスに続行できます。

<img src="docs/images/round-review-light.png" alt="レッスン直後のキーボードヒートマップとキー遷移矢印" width="100%"/>

---

### 4. 期間別の詳細打鍵分析・同指スマート矯正＆ローカル AI レポート

履歴の打鍵分析画面では **直前のレッスン / 今日 / 直近 7 日 / 直近 30 日** ごとに速度・誤打・キー遷移・指の負担・前回比較を確認できます。直近 10 回の練習から**同じ指で混同しやすいキー**を自動検出し、間隔を空けた復習も提案。外部 AI で振り返るための構造化レポートもローカル生成でき、データが自動送信されることはありません。

<img src="docs/images/analysis-light.png" alt="期間別の詳細打鍵分析画面" width="100%"/>

<p align="center"><sub>上記の画面はすべて v0.15.3 の紙質感ライトテーマにて架空のサンプルデータで描画しています（右上でダークモード切替可能）。</sub></p>

---

## 5 つの練習モード

| モード | 用途 | 特長 |
| --- | --- | --- |
| **段階練習（Progressive）** | 基礎習得・正しい運指の定着 | 6 文字の実単語から開始し、自動解放と復習を管理 |
| **全キー練習（All keys）** | 26 文字全体の速度と安定性向上 | 遅いキー遷移・同指混同・頻出する誤打を継続的に検出 |
| **標準運指（Fingering）** | ホームポジションと指の移動強化 | F・J から 6 打鍵 1 組で練習、中点 `·` でスペース表示＆別問題復習 |
| **英文ラウンド（Words）** | 単語リズムの強化 | ラウンド単位の英単語練習と復習 |
| **インポート特訓（Import）** | 独自課題・AI 作成メニューの練習 | ローカル JSON で指定キー・遷移・英文を集中練習 |

> 段階練習・全キー練習では **無限流**（10 語ごとにスペースで次セットへ進む連続練習）や、記録を残さず試せる **テストモード** も利用できます。

---

## インストール・更新・プライバシー

- **すぐ使える構成**：[リリースページ](https://github.com/Majie-xixi/KeySense/releases/latest)から `KeySense-バージョン-Setup-win-x64.exe` を導入（.NET 10 同梱・ポータブル `layout2.zip` 版も用意・ランチャーは Windows 標準の .NET Framework 4.8 を使用）。
- **バージョン別更新＆自動ロールバック**：v0.12 以降はアプリ内から SHA-256 検証付きで自動更新でき、起動検証に失敗した場合は旧バージョンへ自動復元します。v0.7～v0.11 からの更新は旧版を終了して新版 Setup を上書き実行してください。
- **完全オフライン・ローカル優先**：練習データベース・設定・レポートはすべてローカルの `Data` フォルダに保存され、アンインストール時も保持されます。通信は手動で更新確認を実行した際の GitHub Releases 参照のみです。
- **公開ビルドと SmartScreen について**：すべての配布ファイルは公開ソースから GitHub Actions で自動ビルドされ、`.sha256` チェックサムを添付しています。商用コード署名証明書は未導入のため、初回実行時に Windows SmartScreen の警告が出た場合は配布元を確認のうえ「詳細情報 → 実行」を選択してください。

---

**詳細ドキュメント：** [操作ガイド（日本語）](docs/guide/ja-JP.md) · [インストール・更新設計](docs/安装与更新.md) · [言語パック作成ガイド](docs/语言包.md) · [変更履歴](CHANGELOG.md) · [GPL-3.0 ライセンス](LICENSE)

<details>
<summary>ソースからの実行（Windows・.NET 10 SDK）</summary>

```powershell
dotnet test KeySense.slnx -c Release
dotnet run --project src/KeySense.App/KeySense.App.csproj -c Release
```

リリースビルドおよびインストーラー作成手順は [操作ガイド・ソースからの実行](docs/guide/ja-JP.md#build) を参照してください。

</details>
