![](Documents/debugx.png)

<p align="center">
  <img alt="GitHub Release" src="https://img.shields.io/github/v/release/blurfeng/debugx?color=blue">
  <img alt="GitHub Downloads (all assets, all releases)" src="https://img.shields.io/github/downloads/blurfeng/debugx/total?color=green">
  <img alt="GitHub Repo License" src="https://img.shields.io/badge/license-MIT-blueviolet">
  <img alt="GitHub Repo Issues" src="https://img.shields.io/github/issues/blurfeng/debugx?color=yellow">
</p>

<p align="center">
  🌍
  <a href="./README.md">中文</a> |
  <a href="./README_EN.md">English</a> |
  日本語
</p>

<p align="center">
  📥
  <a href="#upm-を使う">インストール</a> |
  <a href="#パッケージをダウンロード">ダウンロード</a>
</p>

# Debugx - Unity デバッグログ管理プラグイン
Debugx は `Unity` 向けのデバッグログ拡張プラグインで、すぐに使えます。`Debug.Log` の出力を**デバッグメンバー**（開発者や機能モジュール）単位で分類・管理し、ログをローカルファイルに出力できます。  
多人数で開発するプロジェクトでは、全員が `UnityEngine.Debug.Log()` を使うとログの区別と管理が難しくなります。また自分の機能をテストするとき、他人のログ出力に邪魔されたくありません。Debugx は**メンバー分類 + 多段スイッチ**によって、各自が自分のログだけに集中でき、互いに干渉しません。  
すべての出力メソッドはマクロ `DEBUG_X` で制御されます。マクロを追加すると有効になり、リリース時にマクロを外すと、すべてのログ呼び出しが**コンパイル時**に取り除かれ、Release ビルドでオーバーヘッドゼロ・残留ゼロを実現します。  
自動生成されるメンバー専用メソッド（例：`DebugxLogger.LogBlur("...")`）と、ラップされた `DebugxLog.dll` により、Key を覚えることなく出力でき、コンソールのログをダブルクリックするとプラグイン内部ではなく業務側の呼び出し箇所へ直接ジャンプできます。  
さらに Debugx には **Debugx Console** ログビューア（エディターウィンドウ + ゲーム内実行時オーバーレイ）が組み込まれており、メンバー単位でログをフィルター・閲覧でき、Unity 標準 Console への依存を置き換えます。

![](Documents/overview.png)

## 📜 目次
- [概要](#概要)
  - [特徴](#特徴)
- [💻 動作環境](#-動作環境)
- [🌱 クイックスタート](#-クイックスタート)
  - [1.プラグインのインストール](#1プラグインのインストール)
  - [2.DEBUG_X マクロの追加](#2debug_x-マクロの追加)
  - [3.デバッグメンバーの設定](#3デバッグメンバーの設定)
  - [4.コードでログを出力](#4コードでログを出力)
- [⚙️ 設定ガイド](#-設定ガイド)
  - [設定 UI と Tooltip](#設定-ui-と-tooltip)
  - [ProjectSettings プロジェクト設定](#projectsettings-プロジェクト設定)
  - [Preferences ユーザー設定](#preferences-ユーザー設定)
- [✍️ コードでのログ出力](#-コードでのログ出力)
  - [出力メソッド](#出力メソッド)
  - [プリセットメンバーと Key](#プリセットメンバーと-key)
  - [実行時スイッチ](#実行時スイッチ)
- [🎛️ Debugx Console コンソール](#-debugx-console-コンソール)
  - [エディターウィンドウ](#エディターウィンドウ)
  - [ツールバーとフィルター](#ツールバーとフィルター)
  - [リストと詳細パネル](#リストと詳細パネル)
  - [歯車メニュー](#歯車メニュー)
  - [ゲーム内実行時オーバーレイ](#ゲーム内実行時オーバーレイ)
- [🧩 DebugxManager マネージャー](#-debugxmanager-マネージャー)
- [⚠️ 注意事項](#-注意事項)

## 概要
Debugx を使うと、多人数開発のプロジェクトでログをデバッグメンバー単位で分類・一元管理でき、全員の `Debug.Log` が混ざって区別しづらくなるのを防げます。  
Debugx は `ProjectSettings` と `Preferences` の両方に設定 UI を用意しています。`ProjectSettings` の設定は**プロジェクト全体**に影響し、`Preferences` のユーザー設定は**自分のローカル環境のみ**に影響し、プロジェクトや他の開発者には影響しません。さらに `Debugx Console` は組み込みのログビューア（エディターウィンドウ + ゲーム内実行時オーバーレイ）で、ログの閲覧・フィルターや、プロジェクトの**実行時**の出力スイッチ管理に使います。  
業務向けの出力メソッドはすべて `[Conditional("DEBUG_X")]` が付いているため、`DEBUG_X` マクロが無い場合、これらの呼び出しはコンパイル時に丸ごと取り除かれ、実行時オーバーヘッドは一切発生しません。

### 特徴
| 特徴 | 説明 |
| --- | --- |
| メンバー別ログ | 「デバッグメンバー」（開発者 / モジュール）単位で分類出力。各メンバーは個別のスイッチ・署名・色を持ち、ログが見やすく干渉しません。 |
| 3 段階スイッチ | プロジェクト単位（`ProjectSettings`）、ローカルユーザー単位（`Preferences`）、実行時単位（`DebugxConsole` / コード）の 3 段を自由に組み合わせ。 |
| DEBUG_X マクロで一括 ON/OFF | すべての出力メソッドは `[Conditional("DEBUG_X")]` 付き。マクロを外せば全ログ呼び出しがコンパイル時に消え、Release でオーバーヘッド・残留ゼロ。 |
| メンバーメソッドの自動生成 | メンバー設定から `DebugxLogger.LogXxx()` などの専用メソッドを生成。Key を覚えずに `LogBlur("...")` と呼べます。 |
| 正確なスタックジャンプ | コアコードを `DebugxLog.dll` にラップし、`Logger` 命名と `[HideInCallstack]` と組み合わせることで、コンソールのログをダブルクリックするとプラグイン内部ではなく業務側の呼び出し箇所へ直接ジャンプ。 |
| ローカルログ出力 | 実行時にログをローカルファイルへ自動記録。エディターはプロジェクトの `Logs/` へ、各プラットフォームは対応ディレクトリへ出力。各レベルのスタックトレースや Debugx 以外のログを記録するかなどを設定可能。 |
| 豊富な出力オプション | タイムスタンプ、ネットワークタグ（Server / Client）、色、署名、Header に対応。`Log` / `LogWarning` / `LogError` を提供。 |
| 組み込みログコンソール | `Debugx Console` ログビューア。**エディターウィンドウ**と**ゲーム内実行時オーバーレイ**の 2 形態：メンバー / タイプ / 検索による多次元フィルター、折りたたみ重複除去、タイムスタンプ、スタックジャンプ、コンパイルログのミラーリングで、標準 Console への依存を置き換え。 |
| エディター親和性 | `ProjectSettings` と `Preferences` に統合され、各フィールドに Tooltip 付き。Dark / Light スキンに対応し、UI はシステム言語に応じて中国語 / 英語を切り替え。 |

## 💻 動作環境
- `Unity 2022.3` 以降（それより古いバージョンは未検証）。
- 機能を有効にするには、プロジェクトに `DEBUG_X` マクロを追加する必要があります（[2.DEBUG_X マクロの追加](#2debug_x-マクロの追加) を参照）。
- サードパーティ依存なし。

## 🌱 クイックスタート
好きな方法でプラグインをインストールし、以下の手順で Debugx をプロジェクトに追加します。

### 1.プラグインのインストール
#### UPM を使う
UPM（Unity Package Manager）でプラグインをインストールします：
```
https://github.com/BlurFeng/Debugx.git?path=Assets/Plugins/Debugx
```
1. 上記のリンクをコピーします。
2. `Window -> Package Manager` を開きます。
3. 左上の `+` ボタンをクリックし、`Add package from git URL...` を選択します。
4. リンクを貼り付け、`Install` をクリックしてプラグインをプロジェクトに追加します。

#### パッケージをダウンロード
[Releases](https://github.com/blurfeng/debugx/releases) ページから最新の `.unitypackage` をダウンロードし、プロジェクトにインポートします。

### 2.DEBUG_X マクロの追加
マクロ `DEBUG_X` が定義されていないと Debugx は何も出力しないため、最初に追加します：
1. `Window -> Debugx -> DebugxConsole` を開きます。
2. 上部の黄色い帯にある `Add for Windows…`（ボタンには現在のプラットフォーム名が入ります）をクリックし、確認します。2 つの設定ページの上部にも同じ帯があります。
3. スクリプトのコンパイルが終わると帯が消えます。

追加されるのは現在のプラットフォームだけで、既存のシンボルは変わりません。未定義のプラットフォームに切り替えると、帯が再び表示されます。変更はプロジェクトの保存時に `ProjectSettings/ProjectSettings.asset` へ書き込まれるので、コミットしてください。`Project Settings -> Player -> Other Settings -> Scripting Define Symbols` に自分で追加することもできます。  
リリース時にマクロ `DEBUG_X` を外すと、Debugx の全機能を素早く無効化できます（関連する呼び出しはコンパイル時に取り除かれます）。  
![](Documents/qs_macro_1.png)

### 3.デバッグメンバーの設定
Debugx Console の `Configure Members…`（ログがまだないときはリストの中央、歯車メニューにもあります）をクリックするか、`Editor -> Project Settings -> Debugx` を開き、**Members** の右にある `Add Member` を押して名前を入力します。まず試すだけなら、この手順は省略できます。プリセットメンバー `Normal` はいつでも使えます。  
各メンバーは一意の `Key`、`Signature`（署名 / 名前）、色、スイッチなどの属性を持ちます。**最も重要なのはメンバーの `Key`** で、ログ出力時に使用します。各メンバーは自分の `Key` だけ覚えておけば十分です。  
保存すると、Debugx は各メンバーの専用出力メソッドを**自動生成**します（[4.コードでログを出力](#4コードでログを出力) を参照）。  
![](Documents/qs_member_1.png)

### 4.コードでログを出力
これでコードからログを出力できます。手早く試すには、Debugx Console のリスト中央にある `Copy This Line` をクリックし、`DebugxLogger.LogNormal("Hello");` をスクリプトに貼り付けて Play を開始します。ログが Debugx Console に表示されます。

**メンバー専用メソッド**（Key 不要）でも、**汎用メソッド**（Key を渡す）でも使えます：

```csharp
using DebugxLog;

// メンバー専用メソッド（推奨、Key を覚える必要なし）。メソッド名はメンバーの Signature から生成されます。
DebugxLogger.LogBlur("Hello from Blur.");
DebugxLogger.LogWarningBlur("Something looks off.");
DebugxLogger.LogErrorBlur("Something went wrong.");

// 汎用メソッド（メンバーの Key が必要）。
Debugx.Log(1, "Hello from key 1.");
Debugx.LogWarning(1, "Warning from key 1.");
Debugx.LogError(1, "Error from key 1.");
```

> [!TIP]
> `DebugxLogger` クラスはメンバー設定から**自動生成**されます。プラグイン更新後に `DebugxLogger` が生成されない場合や、メンバーを追加したのに対応メソッドが無い場合は、メニュー `Tools -> Debugx -> Regenerate DebugxLogger Class` で強制的に再生成してください。

> [!TIP]
> ここまでで Debugx は正常に動作します。各種設定や使い方をより詳しく知りたい場合は、下の[設定ガイド](#-設定ガイド)と[コードでのログ出力](#-コードでのログ出力)を読み進めてください。

## ⚙️ 設定ガイド
Debugx の設定は 2 か所に分かれています：`ProjectSettings`（プロジェクト全体に影響）と `Preferences`（自分のローカル環境のみに影響）。以下では主要なオプションを説明します。各フィールドにマウスを重ねると Tooltip で詳細を確認できます（1 行目はコード上のフィールド名です）。

2 つの設定ページとエディターの Debugx Console は表示言語を共有します。既定ではシステムに従い（中国語以外は英語）、`Preferences -> Debugx` の **Interface** で 中文 または English に変更できます（このマシンのすべてのプロジェクト共通）。3 つの画面は互いに開けます：各設定ページの上部にもう一方のページと Console を開くボタンがあり、Console の[歯車メニュー](#歯車メニュー)に `Configure Members…`（Project Settings）と `My Settings…`（Preferences）があります。以下では英語の表示名を使い、括弧内はコード上の名前です。

### 設定 UI と Tooltip
フィールドにマウスを重ねると Tooltip が表示され、Debugx に慣れる助けになります。Tooltip で詳細を確認できるため、ここでは一つ一つ繰り返し説明しません。  
![](Documents/cfg_tooltip_1.png)

### ProjectSettings プロジェクト設定
`Editor -> Project Settings -> Debugx` を開きます。プロジェクト設定はプロジェクト全体に影響します。デバッグメンバーを追加したり、グローバルな既定動作を調整したりする際はここで設定します。  
![](Documents/cfg_projectsettings_1.png)

タイトルバーはページの上部に固定されています：
- **Auto save**：変更のたびに設定アセットへ書き込み、`DebugxLogger` を再生成します。オフのときは「Unsaved changes」と表示され、`Save` を押すと書き込まれます。ページを離れるときにも保存されます。
- **Reset**：`Reset Switches and Log Files…`（各メンバーの Print、Lowest level、Write name in logs もリセット）、`Reset Member Switches Only…`、`Restore Preset Members…`（`Normal` と `Master` のみ）。どれも先に確認があり、元に戻せます。

バージョン管理によって設定アセットが読み取り専用になっている場合は、まずチェックアウトを依頼します。できなければファイルには書き込まず、ページに理由を表示して変更を保持します。チェックアウトしてから `Save` を押してください。ページの一番下にアセットのパスがあり、クリックすると Project ウィンドウで表示されます。

#### Member デバッグメンバー設定
メンバーは 1 行に 1 人の表で、色、名前、Key、Print、Lowest level が並びます。色、Print、Lowest level はその場で変更できます。**行をクリックすると、残りの項目を表の下で編集でき**、削除もできます。
- 先頭は**プリセットメンバー**（[プリセットメンバーと Key](#プリセットメンバーと-key) を参照）です。削除できず、名前と Key も変更できません。それ以外はプロジェクトが追加したメンバーです。
- 左側のハンドルをドラッグして並べ替えます。メンバーが 8 人以上になると、見出しの横に検索欄が表示され、名前または Key で探せます。検索中は並べ替えできません。
- 名前と Key は、Enter を押すか別の場所をクリックすると確定します。Key を変えると、そのメンバーの[メンバールール](#member-rules-メンバールール)も追従します。
- 2 つの名前が同じメソッド名になる場合（`Net Work` と `Net-Work` など）、先のメンバーが `LogNetWork`、後のメンバーが `LogNetWork_2` になります。並べ替えで入れ替わるときは、先に確認があります。
- **More** メニュー：`Reassign Colors…`、`Adapt Colors to Editor Skin…`（全員が共有するプロジェクト設定を変更します）、`Regenerate DebugxLogger`。

メンバーごとに設定できる主な属性：
- `Key`：メンバーの一意識別子。出力時に使用します。**各メンバーは自分の Key だけ覚えておけば十分です。** Key が必要なコードでは、数値の代わりに生成された定数 `DebugxLogger.Keys.Xxx`（`Xxx` は署名。例：`DebugxLogger.Keys.Blur`）を使えます。
- **Name**（`Signature`、署名）：`DebugxLogger` のメソッド名の生成にも使われます（例：`Blur` -> `LogBlur`）。
- **Color**：ログの色。コンソールでメンバーを素早く見分けられます。
- **Header text**（`Header`）：任意のログ接頭ラベル。
- **Print**（`EnableDefault`）：このメンバーのログの既定スイッチ。**Write name in logs**（`LogSignature`）は、ログ文字列にメンバー名を書き込むかを決めます。
- **Lowest level**（`MinLevelDefault`）：このメンバーの既定の**最低ログレベル**。これより低いログは出力されず、ログファイルにも残りません。**All**（既定）、**Warnings + errors**、**Errors only** から選びます。メンバーのスイッチが優先され、オフのメンバーは何も出力しません。Debugx Console の `Log / Warning / Error` フィルターは表示を隠すだけで、これとは別のものです。[メンバールール](#member-rules-メンバールール)でメンバーに振り分けられたログは Debugx が出力したものではないため、対象外です。

![](Documents/cfg_member_1.png)

#### Member Rules メンバールール
**Debugx 以外のログ**（サードパーティのプラグイン、エンジン、通常の `Debug.Log`）を Debugx Console 上でメンバーに割り当てます。割り当てたログはすべて `Uncategorized` に入る代わりに、そのメンバーのログと一緒にフィルター、検索、折りたたみができます。ルールはプロジェクトと一緒にコミットされ、エディターウィンドウとゲーム内オーバーレイの両方に適用されます。各ルールは「種類 + 一致させる文字列 + メンバー」です：

| 種類 | 一致させる対象 | 例 |
| --- | --- | --- |
| Text starts with | ログ文字列の先頭。リッチテキストタグと実機ログの端末名は除く | `[Net]` |
| `Namespace` | ログを出力したコードの名前空間。子の名前空間を含む | `Vendor.Lib` は `Vendor.Lib` と `Vendor.Lib.Core` に一致し、`Vendor.Library` には一致しない |
| `Assembly` | ログを出力したコードのアセンブリ。`.dll` は付けない | `Vendor.Lib.Runtime` |

- 上から順に見て、**最初に一致したルールが適用されます**。左側のハンドルをドラッグして並べ替えます。大文字と小文字を区別します。
- **Namespace** と **Assembly** はログのスタックトレースで判定するため、スタックのないログには **Text starts with** だけが有効です：スタックトレースを無効にしたビルド、Mono のリリースビルド（Development Build 以外）、ほとんどの実機ログが該当します。例外は、それをスローしたコードで判定します。
- IL2CPP ビルドでは、コルーチン、`async` メソッド、ラムダ式から出力されたログのアセンブリを判別できません。**Namespace** を使ってください。ログ出力で終わるメソッドやインライン化されたメソッドは最適化でスタックトレースから消え、そのログは呼び出し元のコードのものとして扱われます。その場合は **Text starts with** を使ってください。
- 赤く表示されたルールは無効です：メンバーが削除されているか、文字列が空白だけです。文字列が未入力のルールも無効ですが、赤くはなりません。
- ルールの変更は以後のログにだけ適用されます。ログの文字列は変わらず、コンパイルメッセージは対象外です。
- **Debugx Console での表示とフィルターにだけ影響します**：メンバーのスイッチ、最低レベル、ログファイルの設定は、これらのログには適用されません。

#### Switches at Startup 起動時のスイッチ
各種グローバルスイッチの既定値です。メインスイッチはここに表示され、各デバッグメンバーもメンバー情報で個別にスイッチを設定できます。主なオプション：
- **Print logs**（`enableLogDefault`）：ログのメインスイッチの既定値。オフにするとメンバーログを一切出力しません。
- **Print member logs**（`enableLogMemberDefault`）：メンバーログのメインスイッチの既定値。
- **Allow unregistered members**（`allowUnregisteredMember`）：未登録（対応する Key / 署名が見つからない）のメンバーによる出力を許可するか。
- **Print only one member**（`logThisKeyMemberOnlyDefault`）：選んだメンバーだけを出力。`Off` で制限なし（コードには Key が保存され、`0` が制限なし）。選んだメンバーが後で削除されると `deleted (7)` と表示され、制限なしと同じになります。

![](Documents/cfg_toggle_1.png)

#### Log Files ログファイル
ログ出力は、プロジェクトの実行開始時に記録を開始し、実行停止時に記録を終了してローカルファイルへ出力します。主なオプション：
- **Write log files**（`logOutput`）：ログをローカルファイルへ出力するか。
- **Include stack traces for**：Logs、Warnings、Errors（`enableLogStackTrace` / `enableWarningStackTrace` / `enableErrorStackTrace`）：ログファイルに各タイプのスタックトレースを記録するか。
- **Also write non-Debugx logs**（`recordAllNonDebugxLogs`）：Debugx 以外が出力したすべてのログを記録するか。オフ（既定）の場合は、そのうち Error・Exception・Assert だけを記録します。

ログファイルの出力先：
- **エディター**：プロジェクトルートの `Logs` フォルダー。
- **リリースビルド**：
  - Windows：ゲームの exe と同じ場所にある `<ゲーム名>_Data` フォルダー。書き込めない場合（Program Files 以下にインストールした場合など）は `C:\Users\ユーザー名\AppData\LocalLow\会社名\製品名`。
  - Android：永続データディレクトリ（`Application.persistentDataPath`）内の `Log` フォルダー。
  - その他のプラットフォーム（iOS、macOS、Linux など）：永続データディレクトリ。

ログファイルの書き込み中は、ゲーム内 Console の `Settings` ポップアップの下部にこのディレクトリが表示され、ボタンでパスをコピーできます。

各ファイルの先頭には、アプリのバージョン、Unity のバージョン、デバイスのモデル、OS、メモリ、解像度が記録されます。1 ファイルが 20 MB に達するとアーカイブして新しいファイルに切り替えます。アーカイブは 1 ディレクトリにつき最大 20 個、合計で最大約 420 MB です。

![](Documents/cfg_logoutput_1.png)

### Preferences ユーザー設定
`Editor -> Preferences -> Debugx` を開きます。  
ユーザー設定は**自分のローカルプロジェクト環境のみ**に影響し、他の開発者やリリースビルドには影響しません。主に、各開発者がローカルで好みに合わせて設定するためのものです。通常は各自が自分のデバッグメンバーのスイッチだけを有効にするか、他のメンバーの最低レベルを上げて（メンバー表のドロップダウン）、他人の出力に邪魔されないようにします。項目名はプロジェクト設定と同じです。  
![](Documents/cfg_preferences_1.png)

**プロジェクトと異なる項目には印が付きます**：左に青い線、太字の名前、プロジェクトの値、`Revert` ボタンが表示されます。タイトルバーには異なる項目の数が表示され、`Revert All` でまとめて戻せます。戻し方は 2 種類あります：
- **起動時のスイッチとログファイル**：プロジェクトと同じ値にします。その後のプロジェクトの変更には追従しませんが、再び印が付きます。
- **メンバーの Print と Lowest level**：自分の設定を削除し、以後はプロジェクトに従います。

> [!NOTE]
> エディターで実行しているときに有効なのはローカルの `Preferences` 設定です。リリースビルドでは、`ProjectSettings` にコミットされたプロジェクト設定が有効になります。

## ✍️ コードでのログ出力
`DebugxLogger` または `Debugx` クラスの静的メソッドを呼ぶだけでログを出力できます。すべての出力メソッドはマクロ `DEBUG_X` で制御されます。  
![](Documents/code_1.png)

### 出力メソッド
**`DebugxLogger.LogXxx(message[, context], showTime, showNetTag)`**  
対応するデバッグメンバーの専用メソッドを呼び出します。`Xxx` はメンバーの署名（Signature）です。最も推奨される方法で、**Key を覚える必要がありません**。`LogWarningXxx` / `LogErrorXxx` も提供されます。

**`Debugx.Log(key, message[, context], showTime, showNetTag)`**  
最も汎用的なメソッドで、メンバーの `Key` と出力内容を渡します。`Key` はメンバー設定でメンバーに割り当てた識別子です。`Debugx.LogWarning` / `Debugx.LogError` も提供されます。Key の代わりに**署名**を使うこともできます：`Debugx.Log(signature, message, ...)`。

主なパラメーター：
- `context`：省略可。このログに対応するオブジェクトで、使い方は Unity の `Debug.Log(message, context)` と同じです（例：`DebugxLogger.LogBlur("...", this)`、`Debugx.Log(1, "...", gameObject)`）。エディターの Debugx Console または Unity 標準 Console でこのログをクリックすると、Hierarchy / Project ウィンドウでそのオブジェクトがハイライトされます。バックグラウンドスレッドから出力したログをハイライトできるのは Debugx Console だけです（Unity 標準 Console はそのオブジェクトを記録しません）。
- `showTime`：ログにタイムスタンプを表示するか。
- `showNetTag`：ネットワークタグ（Server / Client）を表示するか。既定値は `true` です（`DebugxLogger` と `Debugx` のメソッドで共通）。これはプロジェクト側の実装に依存し、`Debugx.SetServerCheck(Func<bool>)` で「サーバーかどうか」を判定するメソッドを設定して初めて有効になります。この判定メソッドは実行の終了時（`DebugxManager` の破棄時）にクリアされるため、実行のたびに設定し直してください。ドメインリロードを無効にしている場合、静的コンストラクタで一度だけ設定するのでは足りません。

**`Debugx.LogAdm(message)`**  
`LogAdm` シリーズは **Debugx プラグイン開発者専用**で、他の人は使用すべきではありません。これで出力したログは `DebugxManager` のメンバースイッチでは制御されませんが、マクロ `DEBUG_X` の影響は受けます。

**`DebugxBurst.Log(key, message)`**  
Burst でコンパイルされるコード（Job、System の `OnUpdate` など）から呼び出せるメンバーログです。`LogWarning` / `LogError` もあります。呼び出し元が Burst でコンパイルされている場合、これらの呼び出しはスキップされ、何も出力しません。そのコードが通常の C# として実行されるとき（Burst を無効にした場合など）にのみ出力されます。Burst でコンパイルされたコードから出力を確認したい場合は、Burst がサポートする `UnityEngine.Debug.Log` を使ってください。

### プリセットメンバーと Key
Debugx にはいくつかの固定プリセットメンバーが組み込まれており、その Key は予約済みです。カスタムメンバーには使用しないでください：
- `Normal`（Key `-1`）：通常メンバー。
- `Master`（Key `-2`）：上級メンバー。
- `Admin`（Key `0`）：管理者メンバー。`LogAdm` チャンネルに対応。

カスタムメンバーには**正の整数**の Key を使ってください（`Key > 0` のみが有効なカスタム Key として扱われます）。

### 実行時スイッチ
実行時にコードから出力を動的に制御できます：
- `Debugx.SetMemberEnable(int key, bool enable)`：特定メンバーのログを切り替え（`DebugxManager.Instance.SetMemberEnable(...)` でも可）。Key には生成された定数も使えます。例：`Debugx.SetMemberEnable(DebugxLogger.Keys.Blur, false)`。
- `Debugx.SetMemberMinLevel(int key, DebugxLogLevel level)`：特定メンバーの最低ログレベルを設定。例：`Debugx.SetMemberMinLevel(DebugxLogger.Keys.Blur, DebugxLogLevel.Warning)`。現在のレベルは `Debugx.MemberMinLevel(int key)` で取得できます。
- `Debugx.enableLog` / `Debugx.enableLogMember`：ログのメインスイッチ / メンバーログのメインスイッチ。
- `Debugx.logThisKeyMemberOnly`：ある Key に設定すると、その Key のメンバーのログのみ出力（`0` でこのフィルタを無効化）。

これらのスイッチは、実行時に [Debugx Console コンソール](#-debugx-console-コンソール) の歯車メニュー / ゲーム内オーバーレイから視覚的に調整することもできます。

## 🎛️ Debugx Console コンソール
`Debugx Console` は、「デバッグメンバー」を中心にログをキャプチャ・フィルター・折りたたみ・閲覧する**専用ログビューア**で、Unity 標準 Console への依存を置き換えます。キャプチャ / フィルター / 折りたたみモデルを共有する 2 つの形態があります：

- **エディターウィンドウ** —— エディターにドッキングして使い、最も機能が充実。
- **ゲーム内実行時オーバーレイ** —— 実機 / ビルド版の実行時に呼び出せ、タッチ操作にやさしい。

> [!NOTE]
> 旧バージョンでは `DebugxConsole` は実行時スイッチのコントロールパネルにすぎませんでした。現在は完全なログビューアに進化し、従来の実行時スイッチとテストスイッチはウィンドウの[歯車メニュー](#歯車メニュー)に収められ、旧「画面描画ログ」機能は削除され [ゲーム内実行時オーバーレイ](#ゲーム内実行時オーバーレイ) に置き換えられました。

### エディターウィンドウ
`Window -> Debugx -> DebugxConsole` から開きます。便利のため、標準の `Console` / `Game` タブと並べて配置できます。ウィンドウはプロジェクト内のすべての Unity ログをキャプチャします：Debugx メンバーログはメンバー別に分類され、Debugx 以外の通常ログ（`Debug.Log`、エンジン、サードパーティ）は **Uncategorized**（未分類）にまとめられます。[メンバールール](#member-rules-メンバールール)でメンバーに割り当てることもできます。  
![](Documents/console_editor_1.png)
<!-- スクリーンショット占位：エディター Debugx Console ウィンドウ全体（ツールバー + ログリスト + 下部の詳細パネル） -->

### ツールバーとフィルター
1 行のとき、ツールバーは左から Clear、Collapse、Error Pause、検索ボックス、Members、Net、3 つの件数、View、歯車の順に並びます。ウィンドウが狭いと 2 行になります（検索、Members、Net が 2 行目へ）。さらに狭くなると View、Net、次いで Collapse と Error Pause が[歯車メニュー](#歯車メニュー)に移り、移った中のフィルターやスイッチがオンの間は歯車が青くなります。検索、Members、件数はどの幅でもツールバーに残ります。
- **Clear**：ログを即座にクリア。右側のドロップダウンで**自動クリアのタイミング**——Play 開始時 / 再コンパイル時 / ビルド時（すべて既定でオン、標準 Console に準拠）を選択できます。
- **Collapse**：同じメンバーで内容が同一の重複ログを折りたたみ、右側にカウントバッジで件数を表示。
- **Error Pause**：Error / 例外が発生したら再生を一時停止（Play モードのみ有効）。
- **検索ボックス**：テキストでリアルタイムフィルターし、ヒット箇所をハイライトします。既定は部分文字列マッチで、大文字小文字を区別しません。右側の `.*`、`Aa`、`Stack` ボタンで **Regular expression**（正規表現）、**Match case**（大文字小文字を区別）、**Search stack traces too**（スタックトレースも検索）を切り替えます。オプションは次回も保持され、検索テキストは保持されません。正規表現が不正または遅すぎる場合は検索テキストが赤くなり、リストの上に理由が表示され、通常のテキストとして検索します。
- **Members**：メンバーウィンドウを開きます。変わるのは表示だけです。各行はチェックボックス、色、名前、Key、件数、`Only`。上に `All` と `None`、下に `Debugx only (hide uncategorized)`（Debugx が出力したログと、[メンバールール](#member-rules-メンバールール)でメンバーに割り当てたログのみ表示）があります。`Admin` と `Unregistered` はログがあるか隠しているときだけ並びます。隠したメンバーはプロジェクトごとに記憶され、後から追加したメンバーは表示されます。フィルターがオンの間はボタンの文字が青くなります。
- **Net**：ネットワークタグでフィルター。ボタンは `Net: All` → `Server` → `Client` を循環し、ログを隠している間は青くなります。選択は次回も保持されます。ゲームコードが `Debugx.SetServerCheck` を呼んだ後のログにタグが付き、タグ付きのログが届くとボタンが現れます。
- **Log / Warning / Error**：**件数**付きの 3 つのタイプスイッチ。クリックで該当レベルの表示を切り替えます。件数は Members、Debugx only、Net、検索のフィルターを通ったログの数なので、レベルをオフにしても数は変わりません（999 を超えると `999+`）。
- **View**：`Time`（各行の時刻列）、`Frame number`（既定でオフ。時刻の後ろに、ログを出力したフレーム番号を表示。バックグラウンドスレッド、`MonoBehaviour` のコンストラクターやフィールド初期化子、実機のログ、標準 Console から取り込んだログ（コンパイルメッセージなど）は `-`）、`Member tags`（既定でオン。オフにすると各行に `[Debugx][Sig: 署名]` を含むログの原文を表示）、`Internal calls in stack traces`（既定でオフ。オンにすると、ソースファイルのないフレームを折りたたまず常に表示）、`Lines per row`（1 ~ 5、既定は 1）。

ツールバーの下の通知行は、必要なときだけ表示されます：
- 現在のプラットフォームに `DEBUG_X` が定義されていない。
- Play 中に `Print logs` か `Print member logs` がオフ、または 1 人のメンバーだけを出力している：どれかを表示し、`Turn Back On` で元に戻します。
- Members、Debugx only、Net のフィルターがログを隠している：隠した件数とうちエラーの件数、フィルターごとに解除できるタグ、`Clear All`。
- 正規表現が不正か遅すぎる。
- 前回のクリア以降にログが破棄された：バッファが満杯なら `Dropped the oldest N logs (keeps M)`、ログの到着が速すぎる場合は `Dropped N logs`。

![](Documents/console_editor_toolbar_1.png)
<!-- スクリーンショット占位：エディター Console ツールバーのクローズアップ、各ボタンに注釈 -->

### リストと詳細パネル
- 各行に表示：タイプアイコン、タイムスタンプ（任意）、フレーム番号（任意）、メンバータグ、ネットタグ、メッセージ、折りたたみカウント。メンバータグはログ先頭の `[Debugx][Sig: 署名]` の代わりで、色はメンバーの色です。**タグをクリックするとそのメンバーだけを表示**します。`Unregistered` と `Uncategorized` のログにはタグがありません。タグは表示だけを変え、コピー・検索・ログファイルの内容は変わりません。
- 検索がメンバー名に一致した行はタグの枠が明るくなり、スタックだけに一致した行は末尾に `In stack` と表示されます。
- メッセージは既定で 1 行です（改行は空白で表示）。`Lines per row` を 2 ~ 5 にすると、メッセージ内の改行に従って先頭の数行を表示し（自動折り返しなし）、続きがある場合は末尾に `…` が付きます。
- **シングルクリック**で選択し、下部の詳細パネルに完全なメッセージとスタックを表示。**ダブルクリック**（または Enter）でスタック内の最初の業務スクリプトフレームのソース位置へジャンプ。コンパイルメッセージをクリックすると、Project ウィンドウでそのスクリプトがハイライトされます。
- ログに [`context` オブジェクト](#出力メソッド)がある場合、**シングルクリック**すると Hierarchy / Project ウィンドウでもそのオブジェクトがハイライトされ、もう一度クリックすると再度ハイライトされます。折りたたみ行では、最も古いログのオブジェクトがハイライトされます。矢印キーでの移動や、`Ctrl/Cmd`・`Shift` を押しながらの複数選択ではハイライトされません。通常の `Debug.Log(message, context)`、例外、エンジンのメッセージもハイライトされます。オブジェクトはクリック時に Unity 自身のログ記録から検索します。Unity 標準 Console がクリア済みの場合、同じ内容のログと区別できない場合、ログが古すぎる・長すぎる場合はハイライトされません。
- 詳細の上の行には時刻、フレーム番号、タグ、ソース位置（クリックで開く）、`Copy` があります。その下はメッセージと自分のコードの呼び出しです。ソースファイルのないフレーム（エンジンと Debugx の内部）は `N more internal calls` の 1 行にまとめられ、クリックで展開します。どのフレームにもソースファイルがない場合はすべて表示します。
- 詳細パネルでは、ソース情報を持つスタックフレーム末尾の `パス:行番号` が**ハイパーリンク**として表示され、クリックすると外部エディターで対応するファイルと行番号を開けます。
- **複数選択コピー**に対応：`Ctrl/Cmd + C` で選択項目（スタック込み）をコピー、`Ctrl/Cmd + Shift + C` でメッセージのみコピー。
- **右クリックメニュー**：ソースを開く、このメンバーだけを表示、このメンバーを隠す、メッセージ・スタック・両方のコピー。
- **ショートカット**（Console にフォーカスがあるとき）：`Ctrl/Cmd + F` で検索ボックスへ、`Esc` で検索をクリア、`F8` / `Shift + F8` で次 / 前のエラーへ、Enter でソースを開く。
- リストと詳細パネルの間の区切り線はドラッグでき、高さはドメインリロードやウィンドウの開き直し後も保持され、ウィンドウや通知行で一時的に縮んでも、余裕ができれば元に戻ります。
- リストは**最下部に張り付いているとき最新へ自動スクロール**。上へスクロールすると自動スクロールが一時停止し、最下部へ戻ると再開。上へスクロールしている間に届いたログの数は下部の `↓ N new` に表示され、クリックすると最新へ戻ります。
- ログは**再コンパイル / ドメインリロードをまたいで永続保持**されます（エディター再起動後はクリア）。コンパイルエラーは自動的にミラーリングされ、連続してコンパイルに失敗した場合は最新の一群のみ保持（標準 Console に準拠）。

### 実機のログ
エディターに接続した Development Build（実機、エミュレーター、同じ PC 上のビルド）のログも、エディターの Debugx Console に表示されます。メンバーごとに分類され、フィルター・検索・折りたたみはエディター内のログと同じように使えます：
1. `DEBUG_X` マクロを残したまま Development Build でビルドします。
2. 実行後、Profiler ウィンドウまたは標準 Console の上部にあるドロップダウンでそのデバイスを選択します。Autoconnect Profiler を有効にしてビルドした場合は自動で接続されます。
3. Debugx Console ウィンドウを開いておきます。標準 Console を開く必要はありません。

メッセージの先頭には `AndroidPlayer "Pixel"` のようにデバイス名が付きます。注意点：
- メンバーはログ内の `[Sig: 署名]` で識別します。**Write name in logs（`LogSignature`）をオフにしたメンバーは識別できず、`Uncategorized`（未分類）のままです**。Debugx 以外のログも同様ですが、[メンバールール](#member-rules-メンバールール)の **Text starts with** でメンバーに割り当てられます。
- Key・色・Header はエディターの現在のメンバー設定から取得します。設定にもう存在しない署名は `Unregistered`（未登録）に入ります。
- Unity は既定で実機ログのスタックトレースをエディターに送らないため、詳細パネルには通常スタックが表示されません。
- 何も届かない場合は、標準 Console の同じドロップダウンで `Player Logging` がオフになっていないか確認してください。

### 歯車メニュー
ツールバー右端の歯車で開きます：
- **While playing (changes what is printed)**（Play モードのときだけ表示）：`Print logs`、`Print member logs`、`Print only`（メンバーを 1 人選ぶか Off）。これらは `Debugx` の実行時状態をリアルタイムに書き換えます。（各メンバーの個別スイッチと最低レベルは `Preferences -> Debugx` またはゲームコードで設定してください。）
- **Logs to keep**：バッファに残すログの件数。今ある件数より少なくすると、まず失われる件数を表示し、`Shrink` を押すと反映されます。
- **Replace the native Console** と **Enable in-game Console in Play**（次回 Play 開始時に [ゲーム内実行時オーバーレイ](#ゲーム内実行時オーバーレイ) を自動生成。既定でオフ、**エディター Play モードのみ**。実機ではコードで有効化が必要、当該セクション参照）。
- **Language**：Follow system / 中文 / English。設定ページと共通です。
- **Test logs**：`Awake test log` / `Start test log` / `Update test log`。Debugx が正常に動作しているか素早く確認するため。
- **Open Log Folder**（プロジェクトルートの `Logs`）、**Configure Members…**、**My Settings…**。

ウィンドウが狭いときにツールバーから移った `Collapse`、`Error Pause`、ネットワークフィルター、View のオプションもここにあります。

![](Documents/console_editor_2.png)
<!-- スクリーンショット占位：エディター Console で歯車メニューを開いた状態 -->

### ゲーム内実行時オーバーレイ
`DebugxRuntimeConsole` は UI Toolkit ベースのゲーム内ログオーバーレイで、実機 / ビルド版で直接ログを閲覧できます。既定では**オフ**で、以下の条件を満たすと起動時に自動生成されます（[実行中に開く](#実行中に開く場合とゲーム入力の停止)こともできます）：

1. プロジェクトに `DEBUG_X` マクロが追加されている。オーバーレイのアセンブリ `DebugxLog.Console.Runtime.UI` はマクロがある場合のみ、Console の共有層 `DebugxLog.Console` はエディター内かマクロがある場合のみコンパイルされるため、マクロなしのリリースビルドには Console のコードは含まれません。
2. 実行時オーバーレイスイッチ `DebugxStaticData.RuntimeConsoleEnabled` が有効（既定でオフ）：
   - **エディター Play モード**：Debugx Console の歯車メニューで **Enable in-game Console in Play** にチェック（次回 Play 開始時に反映）。
   - **実機 / ビルド版**：エディターのチェックは**ビルドに引き継がれません**。ゲームコードで `DebugxStaticData.RuntimeConsoleEnabled = true` を設定する必要があります（ビルド版の `PlayerPrefs` は初期状態が空で、既定でオフ）。

> [!NOTE]
> オーバーレイには UI Toolkit Panel Settings アセット `Resources/Debugx/Console` が必要です。**プラグインにこのアセットは同梱済み**なので通常は追加操作は不要です。もし欠落している（除去 / 削除された）場合、オーバーレイは有効化されず Console にヒントを出力します。その場合は任意の `Resources` フォルダー内の `Debugx` サブフォルダーに `Console` という名前の Panel Settings を新規作成すれば OK です（旧バージョンのように `Resources` 直下に置いた `Console` も引き続き認識されます）。
>
> Unity はすべての `Resources` フォルダーをビルドに含めるため、`DEBUG_X` なしのリリースビルドにも `Resources/Debugx` 以下のアセット（Panel Settings、テーマ、アイコン）は入ります。Windows 64bit の IL2CPP ビルドで約 630 KB を実測し、その大半はテーマが読み込む UI Toolkit の既定テーマとフォントです。`.unitypackage` で `Assets/` 以下に導入したプロジェクトでこのサイズが気になる場合は、`DEBUG_X` なしのリリース用ブランチで `Resources/Debugx` フォルダーを削除できます。

条件を満たすと、オーバーレイは最初のシーン読み込み後に自動生成され（`DontDestroyOnLoad`）、既定では非表示です。**呼び出し / 収納の方法：**
- デスクトップ：**バッククォートキー**（`` ` `` / `BackQuote`）を押す。
- タッチ：画面を**3 本指で同時にタップ**。
- 共通：画面隅のフローティング **Debugx** ボタン。または、ゲームコードで `DebugxRuntimeConsole.SetVisible(true/false)`（名前空間 `DebugxLog.Console.Runtime`）を呼び、独自のジェスチャー / ホットキーに紐付け。オーバーレイがまだ無い場合、`SetVisible(true)` は先に生成します。このクラスは `DEBUG_X` がある場合にのみ存在するため、呼び出しは `#if DEBUG_X` で囲んでください。囲まないとマクロを外した時点でコンパイルが通らなくなります。

> [!NOTE]
> バッククォートキーと 3 本指ジェスチャーは旧 **Input Manager** と新 **Input System** のどちらでも使えます。新 Input System のみを有効にしている場合は、シーンに `EventSystem`（Input System UI Input Module 付き）が必要です。ないとオーバーレイのボタンがクリックを受け取りません。

オーバーレイの機能と見た目はエディター版とほぼ同じです（表示は英語固定）：

- **ツールバー**：`Clear`、`Collapse`、検索、`Members`、3 つのレベルのアイコンと件数（クリックでそのレベルを表示 / 非表示）、`More`。検索欄の右の `.*`、`Aa`、`Stack` で正規表現、大文字小文字の区別、スタックトレースの検索を切り替えます。件数はフィルターと検索に従います。`Clear` は誤操作防止のため **1 秒長押し**で実行され、短く押すとボタンに `Hold to clear` と表示されます。
- **リスト**：各行はメンバーを色付きタグで表示し（`[Debugx][Sig: 名前]` の代わり）、`S` / `C` はネットワークタグです。収まらない部分は `…` になります。メンバーのタグをマウスでクリックすると、そのメンバーだけを表示します。スタックだけが検索に一致した行は、末尾に `In stack` と表示されます。
- **Members** ポップアップで**表示**するメンバーを選びます：チェックボックス、`All`、`None`、`Only`（そのメンバーだけ）、`Debugx only`（メンバーに属さない通常のログを隠す）。どのメンバーを隠したかは保存されます。
- **More** ポップアップ：`Show time`（時刻列）、`Network`（All / Server / Client）、`Copy latest 200`（最新の 200 行をコピー）、`Settings…`。
- フィルターでログが隠れている間は、ツールバーの下に隠れた件数が表示されます。その中の `Only Blur ×` などをクリックすると、そのフィルターを外せます。対応するボタンも青くなります。
- **Settings** ポップアップのスイッチは**実際の出力挙動を直接書き換えます**：`Print logs`、`Print member logs`、`Print only`（1 人のメンバーだけ出力）、`Print from` 下の各メンバースイッチ、各メンバーの右側の最低レベル（3 つのアイコン。明るいものだけ出力され、押すと次のレベルに切り替わります）。その下にバッファ容量 `Logs to keep` とログファイルのフォルダー `Log files` があります。
- **詳細**：ログを選択すると表示され、時刻、タグ、メッセージ、スタックを確認できます。`Copy` は選択中のログをコピー、`Hide` は閉じる、見出し行のドラッグで高さを変更できます（保存されます）。ソースファイルの無い内部呼び出しは `N more internal calls` にまとめられ、クリックで展開します。ビルド版のスタックには通常ソースファイルが無いため、その場合はすべて表示します。実行時はソースジャンプ非対応です。
- デスクトップでは `Ctrl+クリック` で行の選択を切り替え、`Shift+クリック` で範囲選択、`Ctrl/Cmd+C` で選択項目をスタック込みでコピー（`Shift` を加えるとメッセージのみ）、空白部分のクリックで選択を解除できます。タッチ操作ではタップで 1 行を選択します。
- ポップアップは `Done` または外側を押すと閉じます。外側を押した操作は、ログにもゲームにも届きません。


![](Documents/console_ingame_1.png)

**サイズと位置**


- デスクトップでは、左上の `Debugx` ハンドルのドラッグでパネルを移動し、右下の角のドラッグでサイズを変更できます（最小 320 × 220）。位置とサイズは保存され、解像度が変わっても画面内に収まります。
- 右上の閉じるボタンの左に**最大化 / 元に戻す**ボタンがあります。最大化はセーフエリア全体です。サイズを変更していない場合、元に戻すとセーフエリアの 66%（320 × 220 以上、収まらないときは全体）になります。スマートフォンは既定で最大化、デスクトップは既定で最大化しません。選んだ状態は保存されます。
- フローティングボタンとパネルは**セーフエリア**内に置かれ（ノッチや角丸を避けます）、回転や解像度の変更に合わせて調整されます。
- 幅の狭いパネル（論理幅 640 未満、スマートフォンなど）では、`Collapse` と 3 つの検索オプションは `More` に入り、検索オプションかネットワークフィルターが有効な間は `More` が青くなります。420 未満ではツールバーが 2 行になり、`More` は `•••` と表示されます。400 未満ではリストに時刻を表示しません（詳細にはあります）。
- 高さの低いパネル（320 未満、スマートフォンの横向きなど）では、詳細はリストの右に表示され、リストの高さは変わりません。
- パネルを閉じている間、フローティングボタンは新しく届いたエラー（Error / Exception / Assert、起動時のものを含む）の件数を表示して赤くなります。パネルを開くと 0 に戻ります。
- リストを上にスクロールしているとき、下部の `+N` は最下部を離れた後に届き、現在のフィルターに一致するログの件数です。タップすると最下部に戻ります。

<!-- スクリーンショット占位：実機 / Play モードでのゲーム内実行時オーバーレイ（ツールバー + ログリスト + 詳細） -->

> [!TIP]
> 実行時オーバーレイのリングバッファは既定で 4000 件です。**More > Settings…** の `Logs to keep` で変更できます（Enter で確定）。

#### 実行中に開く場合とゲーム入力の停止
オーバーレイがまだ無い場合、`DebugxRuntimeConsole.SetVisible(true)` は生成してから表示します。再起動は不要で、`RuntimeConsoleEnabled` の値にも左右されません（この設定は変更されず、起動時に自動生成するかどうかだけを決めます）。**生成前のログは収集されていないため、オーバーレイには表示されません**。起動時のログを見たい場合は、`RuntimeConsoleEnabled` で起動時に生成してください。

`DebugxRuntimeConsole.IsVisible` はパネルが開いているかどうかを表し、`VisibilityChanged` イベントは値が変わるたびに新しい値を渡して発生します。どの方法で開閉しても発生し、オーバーレイの無効化や破棄も「閉じた」とみなします。例えば、パネルが開いている間はゲーム入力を止めるには：

```csharp
using UnityEngine;
#if DEBUG_X
using DebugxLog.Console.Runtime;
#endif

public class BlockInputWhileConsoleOpen : MonoBehaviour
{
    public Behaviour gameInput; // ゲーム入力を読むコンポーネント

#if DEBUG_X
    private void OnEnable()
    {
        DebugxRuntimeConsole.VisibilityChanged += OnConsoleVisibility;
        OnConsoleVisibility(DebugxRuntimeConsole.IsVisible); // すでに開いている場合がある
    }

    private void OnDisable() => DebugxRuntimeConsole.VisibilityChanged -= OnConsoleVisibility; // 静的イベントなので必ず解除する

    private void OnConsoleVisibility(bool visible) => gameInput.enabled = !visible;
#endif
}
```

コードが独自の asmdef にある場合は、`DebugxLog.Console.Runtime.UI` を参照に追加してください。

## 🧩 DebugxManager マネージャー
`DebugxManager` はゲーム実行時に**自動生成**され、通常は手動管理は不要です。主な役割は `LogOutput` 関連の処理（記録の開始 / 終了、出力パスの設定など）です。  
`DebugxManager` は、マクロ `DEBUG_X` がプロジェクトに追加されている場合にのみ、`[RuntimeInitializeOnLoadMethod]` によって実行時に自動生成されます。`Create()` メソッドは `virtual` で、プロジェクト側で派生して拡張できます。

## ⚠️ 注意事項
> [!TIP]
> 1. Debugx 機能を有効にするには、プロジェクトにマクロ `DEBUG_X` を追加する必要があります（[DEBUG_X マクロの追加](#2debug_x-マクロの追加) を参照）。
> 2. プラグイン更新後に `DebugxLogger` クラスが生成されない場合は、メニュー `Tools -> Debugx -> Regenerate DebugxLogger Class` で強制的に再生成してください。
> 3. `2.3.0` より前のバージョンは、フォルダー構成と UPM リンクの変更により通常の更新ができません。旧バージョンを削除してから再インストールしてください。
> 4. プロジェクトで `Debug.unityLogger.logHandler` を差し替え、ログ文字列の前後に時刻やフレーム番号などのプレフィックス・サフィックスを付けても問題ありません。Debugx Console は引き続き Debugx ログをメンバーごとに識別します。ただし、ログを別スレッドに渡してから出力する `logHandler` はサポートしていません。そのように出力された Debugx ログは Uncategorized（未分類）に入ることがあります。
