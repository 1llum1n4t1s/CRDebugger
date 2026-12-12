# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/),
and this project adheres to [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.0.40] - 2026-12-12

### 変更
- `CRDebugger.Avalonia` の Avalonia 依存を 12.2.1 以上へ更新。アプリ側で Avalonia 12.1.x を直接参照している場合は、12.2.1 以上への更新が必要
- ログ追加とプロファイリングのメモリ割り当てを削減（動作に変更なし）
- WinForms の Profiler で、ホットスポット一覧の内容が変わらない間は再構築せず、選択状態を保つように変更。Options は初期化時の二重構築をなくした

### 修正
- WinForms でデバッガーを開くと例外（`RowStyle` の多重追加）になる不具合を修正
- WinForms のデバッガー画面で、サイドバーや見出しの下に中身が隠れる、Profiler の並びが上下逆になる、Console の Clear ボタンやフィルターが重なる表示崩れを修正

## [1.0.38] - 2026-11-18

### 変更

- 利用者に見える変更はありません。配信の起動を release ブランチの push から、main のコミットに付けた版タグ（v1.0.38）の push へ変更しました（ライブラリの動作に変更なし）。

## [1.0.36] - 2026-11-18

### 変更
- 対象フレームワークを .NET 11（`net11.0` / `net11.0-windows`）のみに変更。.NET 8 / .NET 10 は対象外になったため、これらで利用する場合は .NET 11 への移行が必要
- プロファイラーの GC ポーズ時間（`GcPauseTimeMs`）が常に `GC.GetTotalPauseDuration()` の差分による実測値になった

## [1.0.34] - 2026-09-19

### Changed
- 公開APIの予期しない失敗を `InternalError` イベントへ変換して握りつぶさず、元の例外を呼び出し元へ伝播するよう変更
- `Shutdown()` で組み込み UI のデバッガーウィンドウも閉じ、再初期化時に旧 ViewModel とネイティブウィンドウを残さないよう変更

### Fixed
- バグレポートのスクリーンショット取得元や送信先がキャンセルトークンを無視しても、設定済みタイムアウトで呼び出し元の待機を打ち切るよう修正
- WPF の OS テーマ変更通知を非同期配送して `SystemEvents` とのデッドロックを防ぎ、WinForms は配送先消失時に呼び出し元スレッドで UI 更新しないよう修正
- Options の保存と Flush が競合すると未保存フラグが失われる問題を修正
- Options の保留中の変更を通常のプロセス終了時にもフラッシュし、`Shutdown()` の呼び忘れで設定が失われる問題を修正
- 例外付きログで例外型・メッセージ・内部例外が欠落し、スタックトレースだけになる問題を修正
- WinForms の初回表示前に Options 登録が失敗する問題と、一時的な UI 配送失敗で表示待ちログが失われる問題を修正
- WPF のタイトルバーから閉じるとウィンドウが破棄され、再表示のたびに ViewModel 購読が累積する問題を修正
- ロジック単位プロファイルへマシン全体のネットワーク量と WorkingSet が I/O として混入する問題を修正し、明示記録した I/O を並行する論理スコープごとに分離

### Removed
- SuperLightLogger 依存と外部ログへの複製を廃止し、`GetLogger`、`FileLogPath`、`AttachToSuperLightLoggerManager`、`InternalError` を削除

## [1.0.32] - 2026-09-12

### Fixed
- `IsEnabled = false` で初期化した場合に、`GetLogger<T>()` / `GetLogger(Type)` がホストのログ出力先へ記録してしまう問題を修正。無効化中はメッセージの書式評価も行わないロガーを返す

## [1.0.30] - 2026-08-30

### Fixed
- Avalonia のデバッガーウィンドウを非表示後に再表示できず、ウィンドウと購読が残り続ける問題を修正
- WinForms の初期化とウィンドウ表示を UI スレッドへ正しく配送し、バックグラウンドスレッドからの操作で例外や更新停止が起きる問題を修正
- コンソールをクリアした直後に処理待ちのログが復活する問題と、レベル別件数が表示上限で不正確になる問題を修正
- 実行中に Options コンテナを追加・削除した際の表示更新を UI スレッドへ配送し、クロススレッド例外を防止
- `BugReportSendTimeout` が送信処理に適用されない問題と、Avalonia でバグレポートのスクリーンショット取得が UI スレッド外から実行される問題を修正
- プロファイラ更新と WinForms のシステムテーマ監視が多重実行され、負荷増加や状態競合を起こしうる問題を修正

## [1.0.28] - 2026-07-27

10 観点コードレビュー (`/rere`) に基づく修正。「ドキュメントに書いてある機能が実際には動かない」型の欠陥を中心に解消。

### Fixed
- `CRDebuggerOptions.IsEnabled = false` で初期化すると、no-op になるはずの公開 API 26 個が `CRDebuggerNotInitializedException` を投げてホストアプリをクラッシュさせていた問題を修正（「未初期化」と「明示的な無効化」を内部で区別するようにした）
- `IOptionsStore` の `Save` / `Load` がどこからも呼ばれず、`OptionsStore` を設定しても値が保存も復元もされなかった問題を修正（`OptionsEngine.ScanAll` で永続化ストアに接続するようにした）
- キーボードショートカット（F1〜F5 / Esc）が WinForms / WPF / Avalonia のいずれからも配線されておらず、まったく発火しなかった問題を修正
- WinForms の Console / Options タブで、フィルタや検索を 1 度操作すると以降まったく更新されなくなる問題を修正（差し替えられる `ObservableCollection` の購読を張り替えるようにした）
- `IBugReportSender.SendAsync` が契約どおり `false`（送信失敗）を返しても無視され、UI が常に「送信しました！」と表示していた問題を修正（`CRDebuggerBugReportSendException` を送出するようにした）
- UI スレッドから `Shutdown()` を呼ぶと WPF / WinForms でアプリ終了時にデッドロックする問題を修正（`ProfilerEngine.Dispose` のコールバック完了待ちにタイムアウトを追加）
- `ConsoleViewModel` / `WinFormsThemeProvider` のタイマーコールバックで例外が発生するとホストプロセスが即死する問題を修正（`ProfilerEngine.OnTick` と同じ規約で握りつぶすようにした）
- `ConsoleViewModel.DisplayEntries` に上限が無く、`MaxLogEntries` の設定が表示側に効かずメモリを消費し続ける問題を修正
- public インデクサを持つオブジェクトを `AddOptionContainer` に渡すと Options タブが恒久的に壊れる問題を修正（インデクサと書き込み専用プロパティをスキャン対象から除外）
- 未処理例外のログが `ex.Message` のみで例外型名と `InnerException` を失っていた問題を修正（`ToString()` を記録し、ファイルログにも出力するようにした）
- `SystemInfoCollectionLevel.Standard` のバグレポートに、実行ファイルのフルパス（ユーザー名を含みうる）が `Command Line (masked)` 経由で混入していた問題を修正
- `JsonFileOptionsStore.Flush` を一時ファイル経由の原子的置換に変更し、書き込み中の異常終了で設定が全損しないようにした。書き込み失敗時は次回 Flush で再試行する
- バグレポート送信ボタンを連打すると、2 回目の実行が進行中の `CancellationTokenSource` を破棄して 1 本目を `ObjectDisposedException` で失敗させる問題を修正（再入ガードを追加し、送信中は `SendCommand.CanExecute` を false にしてボタンを無効化）

### Added
- `OptionKind.Color`（`[CRColor]` 属性）のカラースウォッチ + HEX 入力 UI を WPF / WinForms にも実装（従来は Avalonia のみで、他 2 つは無言で読み取り専用表示になっていた）
- `CRKeyMap`（プラットフォーム固有のキー列挙体から `CRKey` への共通変換ヘルパー）
- `LogStore.MaxEntries`（表示側コレクションを同じ上限でトリムするために公開）
- Options 永続化・無効化時の no-op 契約・表示リスト上限・スキャンキャッシュ・バグレポート送信フローに対するテスト 21 件

### Performance
- `OptionsEngine.ScanAll` にコンテナ単位のスキャン結果キャッシュを追加。`AddOptionContainer` はコンテナ追加のたびに全コンテナを再スキャンしており、コンテナ数 N に対して O(N²) 回の `Expression.Compile()` が走っていた（コンテナ 10 個 × プロパティ 10 個で累計 550 回）。キャッシュにより O(N) に低減。`RemoveContainer` でキャッシュも破棄し、解除済みコンテナがリークしないようにした。実行時に項目が増減する `DynamicOptionContainer` はキャッシュ対象外

### Changed
- CI の `setup-dotnet` に `10.0.x` を追加。`8.0.x` のみの指定で net10.0 をビルドしており、実際に使われる SDK がランナーイメージのプリインストールに暗黙依存していた
- 静的ファサードを操作するテストクラスを xUnit のコレクションで直列化し、並列実行による状態競合を防止
- README / XML doc の実装との齟齬を修正（`SystemInfoCollectionLevel.Detailed` → `Full`、存在しない「アクリル効果対応」の記述を削除、`FileLogPath` は `AttachToSuperLightLoggerManager` との併用が必要である旨を明記、Options 機能と テーマ切替のプラットフォーム差を注記）
- 表示系 API（`Show` / `Hide` / `Toggle` / `SetTheme` / `SetTabEnabled`）が UI スレッド専用である旨と、`Shutdown` が静的イベント購読を解除する副作用を XML doc に明記

## [1.0.26] - 2026-05-17

12 人分隊コードレビュー (`/rere`) に基づく大規模改修。ホスト保護・並行性・パフォーマンス・CI 品質を網羅的に強化。

### Added
- `CRDebuggerOptions.IsEnabled` フラグ（Release ビルドでの無効化セーフティ層）
- `CRDebuggerOptions.RequireOptInAttribute`（Options タブの opt-in モード — `CROption` 属性必須化）
- `CRDebuggerOptions.SystemInfoCollectionLevel` enum（`Minimal` / `Standard` / `Full`、デフォルト `Standard` で PII 除外）
- `CRDebuggerOptions.OptionsStore` + `IOptionsStore` + `JsonFileOptionsStore`（Options 値の永続化基盤）
- `CRDebuggerOptions.BugReportSendTimeout`（デフォルト 60 秒、`BugReporterViewModel` のハング回避）
- `CRDebuggerOptions.AttachToSuperLightLoggerManager`（デフォルト false、ホストの LogManager 設定保護）
- WPF Options タブで `[CRAction]` ボタン表示の実装
- Avalonia の `CaptureScreenshotAsync` を `RenderTargetBitmap` で実装
- WPF / WinForms に `Initialize(Action<CRDebuggerOptions>)` ヘルパー追加（Avalonia と API 対称化）
- `DynamicOptionContainer.AddDouble` / `AddLong` メソッド追加
- Source Link / snupkg / Deterministic Build / `Microsoft.SourceLink.GitHub` 有効化（本番デバッグ可能性確保）
- マルチ TFM テスト実行 (`net8.0;net10.0`)
- CI で偶数パッチバージョン検証 + `permissions: contents: read` + `dotnet test` ステップ
- CHANGELOG.md の新規作成（Keep a Changelog 形式）

### Changed
- `LogManager.Configure` をオプトイン化（ホストの SuperLightLogger 設定を破壊しない設計に変更）
- `OverrideSystemAccentColor` を Window スコープに閉じ込め（ホストアプリのアクセントカラー毀損を防止）
- Avalonia `DebuggerWindow.OnClosing` を条件分岐化（ShutdownMode 等を見てホストアプリ終了を阻害しない）
- `SystemInfoCollector` のデフォルト挙動: BugReport に `UserName` / `Command Line` を含めない（secure-by-default）
- `OperationTracker._metrics` に上限 1024 件 + FIFO eviction を追加（永久メモリリーク防止）
- `KeyboardShortcutManager` を `ConcurrentDictionary` 化
- `CRTraceListener` の `IsThreadSafe = true` + `[ThreadStatic]` + `FormatException` 握りつぶし
- WinForms `ConsolePanel` を差分適用化（コレクション変更 O(N²) → O(1)）
- `ConsoleViewModel` に 16ms バッチング Timer 追加（ログフラッディング対策）
- WPF / WinForms / Avalonia の `CaptureScreenshotAsync` を真の非同期化（UI スレッドフリーズ回避）
- `BugReportEngine.CreateAndSendAsync` を `Task.Run` でオフロード、スクショ失敗 fallback 追加
- Core ViewModel 群 (Debugger/Console/Profiler/Options/BugReporter/SystemInfo) を `IDisposable` 化
- 静的イベント (`PanelVisibilityChanged` / `InternalError`) を `CRDebugger.Shutdown` でクリア
- `ProfilerEngine.OnTick` 全体を try/catch で保護（Linux/macOS の `Process` API 例外で Timer 死を回避）
- `ThemeColors.Border` を半透明 `0x10FFFFFF` から不透明 `0xFF3A3A55` に変更（CLAUDE.md 規約準拠）
- Avalonia の `ItemsControl` に `VirtualizingStackPanel` を明示
- `Microsoft.Extensions.Logging.Abstractions` を `10.0.8` に統一（SuperLightLogger 1.0.7 互換）
- `SuperLightLogger` を `1.0.7` に更新
- `Microsoft.SourceLink.GitHub` を `10.0.300` に更新
- `Avalonia` / `Avalonia.Themes.Fluent` を `12.0.3` に更新
- `publish.ps1` をホワイトリスト方式（`CRDebugger.{WinForms,Wpf,Avalonia}` のみ）
- サンプルプロジェクトに `IsPackable=false` を明示
- `.gitignore` から `tests/` を削除（新規嫌がらせテスト追跡可能化）

### Fixed
- `IThemeProvider.StopMonitoring` が `Dispose` で呼ばれずイベント＆タイマーリーク（3 プラットフォーム共通）
- `SystemInfoCollector._customEntries` の並行アクセスでコレクション破壊する race
- `AvaloniaThemeProvider` のコールバック呼び出しで NRE race（ローカルキャプチャで解決）
- `TraceListener.Dispose` が `Trace.Listeners.Remove` の後で呼ばれていない問題
- WPF `WpfDebuggerWindow.Show` の `_viewModel` 上書き順序でハンドラ解除失敗
- `LogStore.EntryUpdated` イベントが `ConsoleViewModel` に購読されておらず重複折りたたみカウンタが UI 更新されない問題
- `OptionItemViewModel.Value` setter の型変換例外が UI に伝播してクラッシュ
- WPF Options タブの `FilteredActions` バインド欠落（`[CRAction]` ボタン表示不可）
- README の TFM 表記が `.NET 6.0 以上` で実際の `net8.0;net10.0` と乖離

### Removed
- WinForms `DebuggerForm.FindUiThread()` デッドメソッド
- WinForms `WinFormsDebuggerWindow._viewModel` デッドフィールド
- Avalonia `DebuggerWindow.OnCloseClick` デッドメソッド
- WPF `OptionsView.OnOptionItemsLoaded` 空メソッド

### Security
- BugReport の SystemInfo に `UserName` / `MachineName` / `CommandLine` / `CurrentDirectory` が無条件で含まれていた問題を修正（デフォルト `Standard` レベルで除外、`Command Line` は `--key=***` 自動マスキング、`Full` レベルで旧挙動可）
- `CRTraceListener.TraceEvent` の `string.Format` 例外がホストアプリに逆流する問題を修正
- `OperationTracker._metrics` の動的 operation name による永久メモリリーク経路を閉鎖

## [1.0.24] - 2026

### Added
- SuperLightLogger 統合（ファイルログ出力サポート、`CRDebuggerOptions.FileLogPath` で出力先設定）
- 嫌がらせテスト（adversarial test）追加 — 境界値・並行性・リソース枯渇・状態遷移の検証

### Changed
- パフォーマンス最適化（ログストア・コンソール描画パス）

## [1.0.22] - 2026

### Added
- Avalonia 12 対応
- .NET 8 / .NET 10 限定サポート（旧 TFM 削除）

## [1.0.20] - 2026

### Added
- Options タブ大幅改善 — 検索機能・カテゴリ折りたたみ・非同期ボタン・説明属性・カラーピッカー

## [1.0.18] - 2026

### Added
- CPU / メモリホットスポット表示（プロファイラタブ）

### Changed
- コード品質改善（リファクタリング、命名統一）

## [1.0.16] - 2026

### Added
- 全ソースに日本語コメント追加

### Fixed
- Avalonia の意図しない黄色化（FluentTheme `SystemAccentColor` 流入）を修正
- 全 View に `SharedStyles.axaml` の `StyleInclude` を追加し、スタイル重複を解消

## [1.0.14] - 2026

### Fixed
- コンソールの黄色背景を除去
- 閉じる / ピンボタンをコンテンツエリア右上に移動

## [1.0.12] - 2026

### Fixed
- `OptionsView` の Action ボタンスタイル修正
- Items 空時にカードを非表示化

## [1.0.10] - 2026

### Changed
- Core ソースリンク方式に移行 — NuGet パッケージから `CRDebugger.Core` 依存を完全除去
- 各プラットフォーム DLL に Core のソースを `<Compile Include>` で取り込む単一 DLL 構成

## [1.0.9] — Git 記録日: 2026-03-27

- CRDebugger.Core を通常のNuGet依存に復元

出典: [版の記録](https://github.com/1llum1n4t1s/CRDebugger/commit/94739b3dc29626417c51c5192b6ed87dbe7decea) / [変更差分](https://github.com/1llum1n4t1s/CRDebugger/compare/7ab3b4217b27cdebf800e6a10a3822eaea04bd47...94739b3dc29626417c51c5192b6ed87dbe7decea)。

## [1.0.8] - 2026

### Fixed
- NuGet パッケージから `CRDebugger.Core` 依存を一時的に除去（後に 1.0.10 で正式対応）

## [1.0.6] - 2026

### Added
- SRDebugger 風の「常に前面に固定」ピンボタン

### Fixed
- `OptionsView` の Action 表示修正、閉じるボタン復活

## [1.0.4] - 2026

### Added
- CRDebugger 初版機能の大幅追加（コンソール、Options、プロファイラ、システム情報タブ）
- UI モダン化 — アクリル効果・丸角・アニメーション導入
- テスト整備（xUnit + Moq）
- NuGet 公開設定

## [1.0.0] — Git 記録日: 2026-03-26

- CRDebugger v1.0.0 - SRDebuggerライクなデスクトップ向けデバッグパネル

出典: [版の記録](https://github.com/1llum1n4t1s/CRDebugger/commit/d09a43838ebb0ea608822d22f31b28a30f248106)。
