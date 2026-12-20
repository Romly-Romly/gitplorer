// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using Gitplorer.Core.Models;
using Gitplorer.Core.Services;
using Gitplorer.Core.ViewModels;
using Gitplorer_App.Controls;
using Gitplorer_App.Helpers;
using Gitplorer_App.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.DataTransfer.DragDrop;
using Windows.Storage;
using Windows.UI.Text;

namespace Gitplorer_App;

/// <summary>
/// The main content page displayed inside the application window.
/// </summary>
public sealed partial class MainPage : Page
{
	/// <summary>
	/// このページが束ねるルート ViewModel。ウィンドウごとのサービススコープから解決するため、ウィンドウが違えば別の実体になる。
	/// </summary>
	public ShellViewModel ViewModel { get; }

	/// <summary>
	/// ビュー切替タブの選択をコード側から書き換える最中かどうか。ViewModel の状態にタブを追随させる更新が <see cref="ViewSelectorBar_SelectionChanged"/> を呼び戻して二重処理になるのを防ぐために立てる。
	/// </summary>
	private bool suppressSelectorSync;

	/// <summary>
	/// ファイル一覧の表示モードのセグメントボタンの選択をコード側から書き換える最中かどうか。ViewModel の状態に選択を追随させる更新が <see cref="FilesViewSegmented_SelectionChanged"/> を呼び戻して二重処理になるのを防ぐために立てる。
	/// </summary>
	private bool suppressFilesViewSync;

	/// <summary>
	/// ファイル一覧の項目の右クリックメニューを開いた行の項目。メニューを開く直前に控え、単一の項目を対象とする操作の実行時に参照する。
	/// </summary>
	private FileSystemEntry? fileMenuEntry;

	/// <summary>
	/// ファイル一覧の項目の右クリックメニューが対象とする項目の一覧。メニューを開く直前にその時点の選択(選択が無ければ開いた行の項目のみ)を控え、複数の項目へ働きかけられる操作の実行時に参照する。
	/// </summary>
	private List<FileSystemEntry> fileMenuTargets = [];

	/// <summary>
	/// ファイル一覧の項目の右クリックメニューそのもの。メニューを開く直前に控え、自ら畳む必要のある操作の実行時に参照する。
	/// </summary>
	private CommandBarFlyout? fileMenuFlyout;

	/// <summary>
	/// ファイル一覧の空欄用の右クリックメニューそのもの。扱いは <see cref="fileMenuFlyout"/> と同じ。
	/// </summary>
	private CommandBarFlyout? filesEmptyMenuFlyout;

	/// <summary>
	/// ごみ箱の項目の右クリックメニューを開いた行の項目。扱いは <see cref="fileMenuEntry"/> と同じ。
	/// </summary>
	private RecycleBinEntry? recycleBinMenuEntry;

	/// <summary>
	/// ごみ箱の項目の右クリックメニューが対象とする項目の一覧。扱いは <see cref="fileMenuTargets"/> と同じ。
	/// </summary>
	private List<RecycleBinEntry> recycleBinMenuTargets = [];

	/// <summary>
	/// ごみ箱の項目の右クリックメニューそのもの。扱いは <see cref="fileMenuFlyout"/> と同じ。
	/// </summary>
	private CommandBarFlyout? recycleBinMenuFlyout;

	/// <summary>
	/// 現在ファイル一覧へ適用している表示モード。同じモードへの適用し直し(フォルダー移動で記憶が同じモードを引き当てたときなど)でパネルとテンプレートを差し替え直さないための控え。まだ一度も適用していない間は null。
	/// </summary>
	private FileViewMode? appliedFilesViewMode;

	/// <summary>
	/// 現在ファイル一覧へ適用している見た目が、ごみ箱のものかどうか。ごみ箱と通常のフォルダーでは掲げる列も行の中身も異なるため、表示モードと合わせてこの区別でも見た目を差し替える。まだ一度も適用していない間は null。
	/// </summary>
	private bool? appliedRecycleBinLayout;

	/// <summary>
	/// 詳細表示の行テンプレート。XAML 側で ListView に与えた初期値を最初の適用時に控え、サムネイル表示から戻るときに使う。
	/// </summary>
	private DataTemplate? detailsItemTemplate;

	/// <summary>
	/// 詳細表示の行コンテナのスタイル。XAML 側で ListView に与えた初期値を最初の適用時に控え、サムネイル表示から戻るときに使う。
	/// </summary>
	private Style? detailsItemContainerStyle;

	/// <summary>
	/// タグを付けるダイアログが対象とするコミット。ダイアログを開く直前に控え、確定されたときに参照する。
	/// </summary>
	private CommitInfo? tagTarget;

	/// <summary>
	/// タグを付けるダイアログを開いた時点で、リポジトリに既にあったタグ名。同名のタグは作れないため、打ち込んでいる最中に重なりを判じて確定を止めるのに用いる。タグ名は大文字と小文字を区別するため、そのまま照合する。
	/// </summary>
	private readonly HashSet<string> existingTagNames = new(StringComparer.Ordinal);

	/// <summary>
	/// ブランチを作るダイアログが対象とするコミット。ダイアログを開く直前に控え、確定されたときに参照する。
	/// </summary>
	private CommitInfo? branchTarget;

	/// <summary>
	/// ブランチを作るダイアログを開いた時点で、リポジトリに既にあったローカルブランチ名。同名のブランチは作れないため、打ち込んでいる最中に重なりを判じて確定を止めるのに用いる。ブランチ名は大文字と小文字を区別するため、そのまま照合する。
	/// </summary>
	private readonly HashSet<string> existingBranchNames = new(StringComparer.Ordinal);

	/// <summary>
	/// ファイルを開く既定のアプリの解決と貯蔵を担う、アプリ全体で共有するキャッシュ。「開く」メニューに掲げるアイコンとアプリ名を引くために用いる。
	/// </summary>
	private readonly DefaultAppCache defaultApps;

	/// <summary>
	/// フォルダーを外部アプリで開く仕組み。「アプリで開く」に掲げる顔ぶれもここから引く。
	/// </summary>
	private readonly IExternalAppLauncher externalApps;

	/// <summary>
	/// このページを載せているウィンドウ。設定画面の開閉と、新しいウィンドウを開く操作をここへ委ねる。
	/// </summary>
	private readonly MainWindow owner;

	/// <summary>
	/// このウィンドウが最初に表示するフォルダーとビューの指示。ページが Visual Tree に載ってから、この指示に従って最初の移動を行う。
	/// </summary>
	private readonly StartupOptions startupOptions;

	/// <summary>
	/// コミットグラフの桁幅の共有値。リソースに置いた実体を取り出して保持し、ViewModel の最大レーン数の変化に合わせて更新する。各行・見出し・列見出しのグラフ桁はこの値へ束縛して幅を揃える。
	/// </summary>
	private readonly GraphMetrics graphMetrics;

	/// <summary>
	/// ファイル名検索の検索語の共有値。リソースに置いた実体を取り出して保持し、ViewModel の検索語の変化に合わせて更新する。ファイル一覧の各行はこの値へ束縛して、名前のヒット箇所を塗り分ける。
	/// </summary>
	private readonly FileSearchState fileSearchState;

	/// <summary>
	/// 一覧の列の表示・非表示の保存先。列見出しの右クリックメニューでの切り替えを都度保存し、再起動をまたいで保つ。
	/// </summary>
	private readonly ColumnVisibilityStore columnStore;

	/// <summary>
	/// ファイル一覧の更新日時列の表示状態。リソースに置いた実体を取り出して保持し、列見出しの右クリックメニューでの切り替えを書き込む。見出しと各行のセルはこの実体へ束縛して表示を揃える。
	/// </summary>
	private readonly ColumnState filesModifiedColumn;

	/// <summary>
	/// ファイル一覧の作成日時列の表示状態。扱いは <see cref="filesModifiedColumn"/> と同じ。
	/// </summary>
	private readonly ColumnState filesCreatedColumn;

	/// <summary>
	/// ファイル一覧のアクセス日時列の表示状態。扱いは <see cref="filesModifiedColumn"/> と同じ。
	/// </summary>
	private readonly ColumnState filesAccessedColumn;

	/// <summary>
	/// ファイル一覧のサイズ列の表示状態。扱いは <see cref="filesModifiedColumn"/> と同じ。
	/// </summary>
	private readonly ColumnState filesSizeColumn;

	/// <summary>
	/// ファイル一覧の種類列の表示状態。扱いは <see cref="filesModifiedColumn"/> と同じ。
	/// </summary>
	private readonly ColumnState filesTypeColumn;

	/// <summary>
	/// コミットログの SHA 列の表示状態。扱いは <see cref="filesModifiedColumn"/> と同じ。
	/// </summary>
	private readonly ColumnState commitShaColumn;

	/// <summary>
	/// ごみ箱の一覧の元の場所列の表示状態。扱いは <see cref="filesModifiedColumn"/> と同じ。
	/// </summary>
	private readonly ColumnState recycleBinOriginalLocationColumn;

	/// <summary>
	/// ごみ箱の一覧の削除日時列の表示状態。扱いは <see cref="filesModifiedColumn"/> と同じ。
	/// </summary>
	private readonly ColumnState recycleBinDeletedAtColumn;

	/// <summary>
	/// ごみ箱の一覧のサイズ列の表示状態。扱いは <see cref="filesModifiedColumn"/> と同じ。
	/// </summary>
	private readonly ColumnState recycleBinSizeColumn;

	/// <summary>
	/// ファイルを開く相手が決まっていないことを表す Windows のエラーコード(ERROR_NO_ASSOCIATION)。関連付けの無いファイルを開こうとしたときに返る。
	/// </summary>
	private const int ErrorNoAssociation = 1155;

	/// <summary>
	/// メニューの項目に掲げるアイコンの一辺の長さ(DIP)。メニューのアイコン枠に収まる寸法を指定する。
	/// </summary>
	private const double MenuIconSize = 16;

	/// <summary>
	/// 「エクスプローラーで開く」に掲げるアイコンの在り処。エクスプローラー自身の実行ファイルが抱えるアイコンを指す。
	/// </summary>
	private const string ExplorerIconReference = @"%SystemRoot%\explorer.exe";

	/// <summary>
	/// 「ターミナルで開く」に掲げるアイコンの在り処。開く動作と同じ相手を指すよう、Windows Terminal があればそれを、無ければフォールバック先の PowerShell を指す。導入の有無は動作中にも変わりうるが、変わったところで次の起動で拾えばよいため、起動時に一度だけ調べる。
	/// </summary>
	private static readonly string terminalIconReference = ResolveTerminalIconReference();

	/// <summary>
	/// 変更ファイル一覧ペインの既定幅(DIP)。保存済みの幅が無いときに、このペインを開く際の初期幅として用いる。
	/// </summary>
	private const double DefaultChangesPanelWidth = 340;

	/// <summary>
	/// 変更ファイル一覧ペインの縮み下限(DIP)。ドラッグでこれ以上は縮められない。ペインを畳んでいるときは列の下限を 0 に戻すため、この値は表示中にのみ効く。
	/// </summary>
	private const double ChangesPanelMinWidth = 240;

	/// <summary>
	/// サイドバーの既定幅(DIP)。保存済みの幅が無いときに、畳んだサイドバーを開き直す際の幅として用いる。XAML のサイドバー列の初期幅と揃えておく。
	/// </summary>
	private const double DefaultSidebarWidth = 280;

	/// <summary>
	/// サイドバーの縮み下限(DIP)。ドラッグでこれ以上は縮められない。サイドバーを畳んでいるときは列の下限を 0 に戻すため、この値は表示中にのみ効く。XAML のサイドバー列の MinWidth と揃えておく。
	/// </summary>
	private const double SidebarMinWidth = 180;

	/// <summary>
	/// 分割表示で、上下の合計に対してコミットログのペインが占める既定の割合。保存済みの配分が無いときに、分割表示へ切り替える際の初期の配分として用いる。
	/// </summary>
	private const double DefaultSplitLogRatio = 0.5;

	/// <summary>
	/// 分割表示での各ペインの縮み下限(DIP)。ドラッグでこれ以上は縮められない。単独で表示しているビューでは畳むほうの行の下限を 0 に戻すため、この値は分割表示のときにのみ効く。
	/// </summary>
	private const double SplitPaneMinHeight = 120;

	/// <summary>
	/// ペインの寸法(サイドバーと変更ファイル一覧ペインの幅、分割表示の配分)を、ドラッグが落ち着いてから一度だけ保存するためのタイマー。ドラッグ中は寸法が毎フレーム変わるため、都度保存すると保存ファイルへ何度も書き込んでしまう。寸法の変化があるたびに止めて張り直し、一定時間変化が無くなった時点で保存する。
	/// </summary>
	private DispatcherQueueTimer? persistTimer;

	/// <summary>
	/// 直近で保存したサイドバーの幅(DIP)。同じ幅の保存を繰り返さないための控え。まだ保存していないことを表す番兵として負値で始める。
	/// </summary>
	private double lastSavedSidebarWidth = -1;

	/// <summary>
	/// 直近で保存した変更ファイル一覧ペインの幅(DIP)。同じ幅の保存を繰り返さないための控え。まだ保存していないことを表す番兵として負値で始める。
	/// </summary>
	private double lastSavedChangesWidth = -1;

	/// <summary>
	/// 直近で保存した、分割表示でコミットログのペインが占める割合。同じ配分の保存を繰り返さないための控え。まだ保存していないことを表す番兵として負値で始める。
	/// </summary>
	private double lastSavedSplitRatio = -1;

	/// <summary>
	/// ファイル一覧の矩形選択で、空欄を左ボタンで押してからしきい値を超える移動を待っている状態かどうか。しきい値を超えたら矩形選択(<see cref="marqueeActive"/>)へ移り、超えないまま離されたらただのクリックとして選択の解除に充てる。
	/// </summary>
	private bool marqueePending;

	/// <summary>
	/// ファイル一覧の矩形選択のドラッグ中かどうか。矩形の描画・行の選択・端に寄せたときの自動スクロールはこの間だけ働く。
	/// </summary>
	private bool marqueeActive;

	/// <summary>
	/// 矩形選択を追跡しているポインタの識別子。複数のポインタ入力が混ざったとき、追跡中のポインタ以外の移動・解放を無視するために控える。
	/// </summary>
	private uint marqueePointerId;

	/// <summary>
	/// 矩形選択の縦方向の起点。スクロールしても起点が行の並びへ貼り付いたままになるよう、行 0 の上端を 0、行ピッチ(行の高さ+行間の隙間)1 つ分を 1 とする行単位で持つ。サムネイル表示ではタイルの段を行として数える。横方向は一覧が横スクロールを持たないため、押下位置(<see cref="marqueePressViewport"/>)の X をそのまま使う。
	/// </summary>
	private double marqueeAnchorRow;

	/// <summary>
	/// 矩形選択の起点を行単位(<see cref="marqueeAnchorRow"/>)で持てているかどうか。一覧が空で行の物差しを取れないときは false になり、起点は押下位置に固定する。空の一覧はスクロールも起きないため、それで矩形は正しく描ける。
	/// </summary>
	private bool marqueeHasRowAnchor;

	/// <summary>
	/// 矩形選択の押下位置(ファイル一覧基準のビューポート座標)。ただのクリックとドラッグを分けるしきい値の判定に用いる。
	/// </summary>
	private Windows.Foundation.Point marqueePressViewport;

	/// <summary>
	/// 矩形選択中の最新のポインタ位置(ファイル一覧基準のビューポート座標)。ポインタが動かないまま自動スクロールが進んだときも、この位置から矩形を引き直す。
	/// </summary>
	private Windows.Foundation.Point marqueeLastViewport;

	/// <summary>
	/// 矩形選択が追加選択(Ctrl または Shift を押しながらのドラッグ)かどうか。追加選択では開始時点の選択を矩形の外でも保つ。
	/// </summary>
	private bool marqueeAdditive;

	/// <summary>
	/// 追加選択の矩形選択を始めた時点で選択されていた行のインデックス。矩形から出た行を選択から外すとき、ここに含まれる行は外さずに保つ。
	/// </summary>
	private readonly HashSet<int> marqueeBaseSelection = [];

	/// <summary>
	/// 直前の更新で矩形に入れた項目範囲の一覧。昇順で互いに重ならない。範囲の差分だけを選択へ反映するための控え。詳細表示では高々 1 つの連続範囲、サムネイル表示では列の一部だけを掠める矩形のときにタイルの行ごとの範囲が並ぶ。
	/// </summary>
	private List<(int First, int Last)> marqueePrevRanges = [];

	/// <summary>
	/// 矩形選択中に一定間隔で回すタイマー。ポインタを一覧の上下端へ寄せたまま止めても自動スクロールが進み続けるよう、移動イベントに頼らず時間で駆動する。
	/// </summary>
	private DispatcherTimer? marqueeTimer;

	/// <summary>
	/// ファイル一覧の内側のスクロールビューア。矩形選択のスクロール量の読み書きに使うため、初回に探して控える。
	/// </summary>
	private ScrollViewer? filesScrollViewer;

	/// <summary>
	/// 矩形選択や項目ドラッグを始めるのに要するポインタの移動量(DIP)。これ未満の移動はただのクリックとして扱う。
	/// </summary>
	private const double MarqueeDragThreshold = 4;

	/// <summary>
	/// 矩形選択中に自動スクロールが働き始める、一覧の上下端からの距離(DIP)。
	/// </summary>
	private const double MarqueeEdgeZone = 32;

	/// <summary>
	/// 矩形選択の自動スクロールの速さの係数。端への食い込み量にこれを掛けた距離を 1 ティックごとに進める。
	/// </summary>
	private const double MarqueeEdgeScrollFactor = 0.35;

	/// <summary>
	/// 矩形選択の自動スクロールで 1 ティックに進む距離の上限(DIP)。ポインタを一覧から大きく離したときの飛びすぎを抑える。
	/// </summary>
	private const double MarqueeEdgeScrollMax = 64;

	/// <summary>
	/// ファイル一覧の項目ドラッグで、行のラベル(または選択中の行)を左ボタンで押してからしきい値を超える移動を待っている状態かどうか。しきい値を超えたらゴーストの代理要素からドラッグを始め、超えないまま離されたらただのクリックとして項目の既定動作(クリック選択など)に任せる。
	/// </summary>
	private bool itemDragPending;

	/// <summary>
	/// 項目ドラッグの開始待ちで追跡しているポインタの識別子。追跡中のポインタ以外の移動・解放を無視するために控える。
	/// </summary>
	private uint itemDragPointerId;

	/// <summary>
	/// 項目ドラッグの押下位置(ファイル一覧基準のビューポート座標)。ただのクリックとドラッグを分けるしきい値の判定に用いる。
	/// </summary>
	private Windows.Foundation.Point itemDragPressViewport;

	/// <summary>
	/// 項目ドラッグで押下された項目。押下時点の選択に含まれない項目が押されたときは、この単体をドラッグ対象にする。
	/// </summary>
	private FileSystemEntry? itemDragPressedEntry;

	/// <summary>
	/// 項目ドラッグが進行中かどうか。進行中は新たなドラッグの開始待ちを受け付けない。
	/// </summary>
	private bool itemDragInFlight;

	/// <summary>
	/// 進行中の項目ドラッグで持ち出す項目の一覧。ゴーストの代理要素の DragStarting がデータの積み込みに使う。
	/// </summary>
	private List<FileSystemEntry> itemDragEntries = [];

	/// <summary>
	/// 項目ドラッグの識別番号。ドラッグ開始のたびに進め、ゴーストのアイコン解決が遅れて届いたとき、別のドラッグの絵を上書きしないための照合に使う。
	/// </summary>
	private int itemDragGhostToken;

	/// <summary>
	/// アイコンの解決と貯蔵を担う、アプリ全体で共有するキャッシュ。ゴーストの大アイコンを引くのに使う。
	/// </summary>
	private static Services.FileIconCache IconCache => App.Services.GetRequiredService<Services.FileIconCache>();

	/// <summary>
	/// ページを組み立てる。ウィンドウごとに独立する ViewModel を束ねるため、解決の元になるサービスは載せる側のウィンドウから受け取る。
	/// </summary>
	/// <param name="services">このウィンドウのサービススコープ。ウィンドウごとの ViewModel はここから解決し、アプリ全体で共有するものもここを通して引く。</param>
	/// <param name="owner">このページを載せるウィンドウ。</param>
	/// <param name="options">このウィンドウが最初に表示するフォルダーとビューの指示。</param>
	public MainPage(IServiceProvider services, MainWindow owner, StartupOptions options)
	{
		this.owner = owner;
		startupOptions = options;
		ViewModel = services.GetRequiredService<ShellViewModel>();
		defaultApps = services.GetRequiredService<DefaultAppCache>();
		externalApps = services.GetRequiredService<IExternalAppLauncher>();

		// コマンドパレットの ViewModel も、XAML の束縛が初期化される InitializeComponent より前に用意する。束縛はここで解決した実体を捉えるため、後から差し替えても反映されない。
		Palette = services.GetRequiredService<CommandPaletteViewModel>();
		InitializeComponent();

		// 外部アプリのアイコンは実行ファイルから取り出すため、メニューを開いた瞬間には間に合わない。掲げる顔ぶれは起動時に定まっているため、ここで先に引いて貯めておき、メニューを開く時点では貯蔵からすぐに掲げられるようにする。
		foreach (var app in externalApps.Apps)
		{
			if (app.IconSource is not null)
			{
				_ = defaultApps.GetAppIconAsync(app.IconSource);
			}
		}

		// 「エクスプローラーで開く」「ターミナルで開く」に掲げるアイコンも同じ理由で先に引いて貯めておく。ツールバーの 2 つのボタンはメニューと違って開く瞬間が無いため、引けた時点でここから掲げ替える。
		ApplyToolbarAppIcon(ExplorerHereGlyph, ExplorerHereIcon, ExplorerIconReference);
		ApplyToolbarAppIcon(TerminalHereGlyph, TerminalHereIcon, terminalIconReference);

		AddressBarControl.SuggestionsProvider = ViewModel.GetPathCompletions;
		AddressBarControl.ChildFoldersProvider = ViewModel.GetChildFolders;

		// コミットログは期間ごとにグループ化して表示する。CollectionViewSource に ViewModel.CommitGroups を渡してグループ付きのビューへ変換し、その結果を一覧へ流す。CommitGroups は同一インスタンスを保ったまま中身を入れ替えるため、以降の更新はこのビューへ自動で反映される。
		CommitsSource.Source = ViewModel.CommitGroups;
		CommitsView.ItemsSource = CommitsSource.View;

		// コミットグラフの桁幅の共有値をリソースから取り出し、現在の最大レーン数で初期化する。以降は ViewModel の GraphLaneCount の変化に合わせて更新する。
		graphMetrics = (GraphMetrics)Resources["GraphMetrics"];
		graphMetrics.LaneCount = ViewModel.GraphLaneCount;

		// ファイル名検索の検索語の共有値もリソースから取り出す。以降は ViewModel の FileSearchQuery の変化に合わせて更新し、ファイル一覧の各行のハイライトへ配る。
		fileSearchState = (FileSearchState)Resources["FileSearch"];
		fileSearchState.Query = ViewModel.FileSearchQuery;

		// 一覧の列の表示・非表示の共有値もリソースから取り出し、保存済みの値で初期化する。以降は列見出しの右クリックメニューでの切り替えを書き込み、都度保存する。
		columnStore = services.GetRequiredService<ColumnVisibilityStore>();
		var columns = columnStore.Load();
		filesModifiedColumn = (ColumnState)Resources["FilesModifiedColumn"];
		filesCreatedColumn = (ColumnState)Resources["FilesCreatedColumn"];
		filesAccessedColumn = (ColumnState)Resources["FilesAccessedColumn"];
		filesSizeColumn = (ColumnState)Resources["FilesSizeColumn"];
		filesTypeColumn = (ColumnState)Resources["FilesTypeColumn"];
		commitShaColumn = (ColumnState)Resources["CommitShaColumn"];
		recycleBinOriginalLocationColumn = (ColumnState)Resources["RecycleBinOriginalLocationColumn"];
		recycleBinDeletedAtColumn = (ColumnState)Resources["RecycleBinDeletedAtColumn"];
		recycleBinSizeColumn = (ColumnState)Resources["RecycleBinSizeColumn"];
		filesModifiedColumn.IsVisible = columns.FilesModified;
		filesCreatedColumn.IsVisible = columns.FilesCreated;
		filesAccessedColumn.IsVisible = columns.FilesAccessed;
		filesSizeColumn.IsVisible = columns.FilesSize;
		filesTypeColumn.IsVisible = columns.FilesType;
		commitShaColumn.IsVisible = columns.CommitSha;
		recycleBinOriginalLocationColumn.IsVisible = columns.RecycleBinOriginalLocation;
		recycleBinDeletedAtColumn.IsVisible = columns.RecycleBinDeletedAt;
		recycleBinSizeColumn.IsVisible = columns.RecycleBinSize;

		// 右の変更ファイル一覧も同じ要領でグループ付きのビューへ変換して結線する。SelectedChangeGroups は同一インスタンスを保ったまま中身を入れ替えるため、以降の更新はこのビューへ自動で反映される。
		ChangesSource.Source = ViewModel.SelectedChangeGroups;
		ChangesView.ItemsSource = ChangesSource.View;

		// 参照ピッカーの一覧も同じ要領でグループ付きのビューへ変換して結線する。RefGroups は同一インスタンスを保ったまま中身を入れ替えるため、以降の更新はこのビューへ自動で反映される。
		RefsSource.Source = ViewModel.RefGroups;
		RefsView.ItemsSource = RefsSource.View;

		// 関連リポジトリピッカーの一覧も同じ要領でグループ付きのビューへ変換して結線する。RelatedGroups は同一インスタンスを保ったまま中身を入れ替えるため、以降の更新はこのビューへ自動で反映される。
		RelatedSource.Source = ViewModel.RelatedGroups;
		RelatedReposView.ItemsSource = RelatedSource.View;

		// コマンドパレットの一覧も同じ要領でグループ付きのビューへ変換して結線する。Groups は同一インスタンスを保ったまま中身を入れ替えるため、以降の更新はこのビューへ自動で反映される。
		PaletteSource.Source = Palette.Groups;
		CommandPaletteView.ItemsSource = PaletteSource.View;

		// パレットに載せる項目の供給元を登録する。顔ぶれは開くたびに供給元から組み直されるため、ここでは登録だけを行う。
		RegisterPaletteCommands();

		// お気に入りツリーは TreeViewNode の木をコードで組んで RootNodes へ渡す。展開状態をノード自身が持ち、一括展開・折り畳みが行部品の生成タイミングに左右されないようにするため。ViewModel 側の森が組み直されるたびにノード木も組み直すよう購読し、すでに揃っている分はここで一度組んでおく。
		ViewModel.FavoriteTree.CollectionChanged += FavoriteTree_CollectionChanged;
		RebuildFavoritesTreeNodes();

		// 初期表示は ViewModel の既定ビュー(ファイル一覧)に合わせる。表示内容とタブの選択を食い違わせないよう、通常の切替経路と同じ ApplyActiveView で表示とタブを揃える。
		ApplyActiveView(ViewModel.ActiveView);

		// サイドバーの表示ペインも、復元済みの ViewModel の値に合わせる。通常の切替経路と同じ ApplySidebarPane でペインの表示とツールバーのインジケーターを揃える。
		ApplySidebarPane(ViewModel.ActiveSidebarPane);

		// サイドバーと変更ファイル一覧ペインの幅を、保存済みの値(無ければ既定幅)で復元する。レイアウト前のこの時点で列幅を決めておき、初回描画から復元後の幅で開く。
		RestorePaneWidths();

		// サイドバーの表示・非表示も、復元済みの ViewModel の値に合わせる。畳んだまま終了していた場合は、初回描画から畳んだ状態で開く。
		if (!ViewModel.IsSidebarVisible)
		{
			ApplySidebarVisibility();
		}

		// ファイル一覧の列見出しに、現在の並び基準と昇順・降順を表すシェブロンを反映しておく。
		ApplySortIndicators();

		// ファイル一覧の表示モードも、復元済みの ViewModel の値に合わせる。通常の切替経路と同じ ApplyFilesViewMode でパネル・テンプレートとメニューのチェックを揃える。
		ApplyFilesViewMode(ViewModel.FilesViewMode, ViewModel.IsRecycleBin);

		// コミットログとファイル一覧の列見出しは、リストの縦スクロールバーが幅を予約するとリスト側だけが痩せて固定幅の列が左へずれる。見出しの右余白へ予約幅を足して列位置を揃えるよう、両ビューで同じ結線を張る。
		HookHeaderScrollbarGutter(CommitsView, CommitHeaderGrid, new Thickness(12, 6, 12, 6));
		HookHeaderScrollbarGutter(FilesView, FilesHeaderGrid, new Thickness(12, 0, 12, 0));
		HookHeaderScrollbarGutter(FilesView, RecycleBinHeaderGrid, new Thickness(12, 0, 12, 0));

		// Ctrl+Shift+. で隠しファイルの表示を切り替えるショートカット。ピリオドキー(VK_OEM_PERIOD = 190)は Windows.System.VirtualKey に名前付きの値が無く、未定義のキー値を KeyboardAccelerator に渡すと起動時に落ちるため、ページ全体の KeyDown を監視して自前で判定する。子コントロールがキーを処理済みにしても拾えるよう handledEventsToo を有効にして結線する。
		AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnPageKeyDown), true);

		// マウスの第 4・第 5 ボタンを戻る・進むへ割り当てる。一覧などの子コントロールがポインターの押下を処理済みにしてもサイドボタンを拾えるよう、handledEventsToo を有効にしてページ全体へ結線する。
		AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnPagePointerPressed), true);

		// ファイル一覧の項目は押下を自らの操作(クリック選択・ドラッグ)のために処理済みにするため、素の結線では項目上の押下が一覧まで届かない。非選択の行の地(ラベル外)の押下を空欄として引き取る振り分けを働かせるため、処理済みの押下も拾えるよう handledEventsToo を有効にして結線する。
		FilesView.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(FilesView_PointerPressed), true);

		// 検索ボックスに焦点があるとき Esc で検索を消去できるよう、検索ボックスの KeyDown を監視する。編集欄が Esc を処理済みにしても拾えるよう handledEventsToo を有効にして結線する。
		FileSearchBox.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(FileSearchBox_KeyDown), true);

		// 選択パスの変化を購読し、ツリーの展開・選択・スクロール表示を命令的に行う。展開の反映やコンテナの実体化が非同期に進むため、結線ではなくコード側で段階的にタイミングを制御する。
		ViewModel.PropertyChanged += ViewModel_PropertyChanged;

		// 起動時の最初のフォルダーへの移動(コマンドラインの指定、無ければ前回フォルダーへの復帰)は、ツリーが Visual Tree に載って実体化できるようになってから行う。コンストラクターの時点ではツリーのコンテナを実体化できず、現在地までの展開・選択が反映されないため、ページの Loaded を待つ。
		Loaded += MainPage_Loaded;

		// スクロールバーが出しっぱなしになる WinUI 3 の不具合を自己修復する見張りを、スクロールする各一覧へ取り付ける。
		ScrollIndicatorRecovery.Attach(DirectoryTree);
		ScrollIndicatorRecovery.Attach(FavoritesTree);
		ScrollIndicatorRecovery.Attach(FavoritesList);
		ScrollIndicatorRecovery.Attach(HistoryList);
		ScrollIndicatorRecovery.Attach(PlacesList);
		ScrollIndicatorRecovery.Attach(CommitsView);
		ScrollIndicatorRecovery.Attach(ChangesView);
		ScrollIndicatorRecovery.Attach(FilesView);
	}










	/// <summary>
	/// ページが Visual Tree に載ったとき、このウィンドウの起動指示に従って最初に表示するフォルダーとビューを整える。SelectedNodePath の反映によるツリーの展開・選択は実体化済みのツリーを要するため、この時点で初めて呼ぶ。ウィンドウを開くときの一度きりでよいため、以降は購読を解く。
	/// </summary>
	private void MainPage_Loaded(object sender, RoutedEventArgs e)
	{
		Loaded -= MainPage_Loaded;
		_ = ViewModel.StartAsync(startupOptions);
	}










	/// <summary>
	/// ViewModel の状態変化に応じて UI を命令的に更新する。選択パスが変わればツリーを現在地まで展開・選択し、現在地が変わればお気に入りペインの選択も合わせ、表示ビューが変わればコミットログとファイル一覧を切り替え、並び基準が変われば列見出しのシェブロンを合わせる。
	/// </summary>
	private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		switch (e.PropertyName)
		{
			case nameof(ShellViewModel.SelectedNodePath):
				if (ViewModel.SelectedNodePath is { Count: > 0 } path)
				{
					ExpandAndReveal(path);
				}

				break;

			case nameof(ShellViewModel.CurrentPath):
			case nameof(ShellViewModel.ShowFavoritesTree):
				ApplyFavoriteSelection();
				break;

			case nameof(ShellViewModel.ActiveView):
				ApplyActiveView(ViewModel.ActiveView);
				break;

			case nameof(ShellViewModel.ActiveSidebarPane):
				ApplySidebarPane(ViewModel.ActiveSidebarPane);
				break;

			case nameof(ShellViewModel.IsSidebarVisible):
				ApplySidebarVisibility();
				break;

			case nameof(ShellViewModel.HasSelectedChanges):
				ApplyChangesPanelWidth();
				break;

			case nameof(ShellViewModel.SortColumn):
			case nameof(ShellViewModel.SortAscending):
				ApplySortIndicators();
				break;

			case nameof(ShellViewModel.FilesViewMode):
			case nameof(ShellViewModel.IsRecycleBin):
				ApplyFilesViewMode(ViewModel.FilesViewMode, ViewModel.IsRecycleBin);
				ApplySortIndicators();
				break;

			case nameof(ShellViewModel.GraphLaneCount):
				graphMetrics.LaneCount = ViewModel.GraphLaneCount;
				break;

			case nameof(ShellViewModel.FileSearchQuery):
				fileSearchState.Query = ViewModel.FileSearchQuery;
				break;
		}
	}




	/// <summary>
	/// お気に入りの登録状態で Segoe Fluent Icons の星のグリフを出し分ける。アドレスバーの星ボタンのアイコンとして用いる。
	/// </summary>
	/// <param name="isFavorite">お気に入りに登録済みなら true。</param>
	/// <returns>登録済みなら塗りつぶした星、そうでなければ輪郭だけの星のグリフの文字。</returns>
	public static string FavoriteGlyph(bool isFavorite)
	{
		return ((char)(isFavorite ? 0xE735 : 0xE734)).ToString();
	}




	/// <summary>
	/// サイドバーの表示状態で Segoe Fluent Icons のペイン開閉のグリフを出し分ける。ツールバーの折り畳みトグルボタンのアイコンとして用いる。グリフはその名前ではなく矢印の向きで選ぶ。サイドバーは左にあるため、畳むときは左へ引っ込み、開くときは右へ張り出す。押したあとにサイドバーが動く向きへ矢印が向くよう、左向きの矢印を描く OpenPane(U+E8A0) を表示中に、右向きの矢印を描く ClosePane(U+E89F) を非表示中に割り当てる。名前の意味とは食い違うが、矢印の向きが動作と一致する方を優先する。
	/// </summary>
	/// <param name="isVisible">サイドバーを表示中なら true。</param>
	/// <returns>表示中なら左向き矢印のグリフ、非表示なら右向き矢印のグリフの文字。</returns>
	public static string SidebarToggleGlyph(bool isVisible)
	{
		return ((char)(isVisible ? 0xE8A0 : 0xE89F)).ToString();
	}




	/// <summary>
	/// お気に入りの登録状態で、アドレスバーの星ボタンのツールチップを出し分ける。押したときに追加と削除のどちらが起きるかを示す。
	/// </summary>
	/// <param name="isFavorite">お気に入りに登録済みなら true。</param>
	/// <returns>ボタンに表示するツールチップの文言。</returns>
	public static string FavoriteToolTip(bool isFavorite)
	{
		return isFavorite ? Loc.Get("FavoriteRemoveTooltip") : Loc.Get("FavoriteAddTooltip");
	}





	/// <summary>
	/// 隠しファイルの表示状態で Segoe Fluent Icons の目のグリフを出し分ける。ツールバーの隠しファイル表示トグルのアイコンとして用いる。
	/// </summary>
	/// <param name="showHidden">隠しファイルを表示中なら true。</param>
	/// <returns>表示中なら開いた目、そうでなければ斜線付きの目のグリフの文字。</returns>
	public static string HiddenFilesGlyph(bool showHidden)
	{
		return ((char)(showHidden ? 0xE7B3 : 0xED1A)).ToString();
	}




	/// <summary>
	/// 真偽値を表示・非表示へ移す。アドレスバー行のボタンの表示切替に用いる。
	/// </summary>
	/// <param name="visible">表示するなら true。</param>
	/// <returns>表示するなら <see cref="Visibility.Visible"/>、隠すなら <see cref="Visibility.Collapsed"/>。</returns>
	public static Visibility ToVisibility(bool visible)
	{
		return visible ? Visibility.Visible : Visibility.Collapsed;
	}




	/// <summary>
	/// ドロップダウン付きのボタンを表示するかどうかを判ずる。進む・上へのように、ドロップダウンの有無を設定で選べるボタンに用いる。ボタンを出していて、かつドロップダウンを添える設定のときだけ表示する。
	/// </summary>
	/// <param name="showButton">ボタンを表示するかどうか。</param>
	/// <param name="showDropDown">ボタンにドロップダウンを添えるかどうか。</param>
	/// <returns>ドロップダウン付きのボタンの表示状態。</returns>
	public static Visibility SplitButtonVisibility(bool showButton, bool showDropDown)
	{
		return ToVisibility(showButton && showDropDown);
	}




	/// <summary>
	/// ドロップダウンの無いボタンを表示するかどうかを判ずる。進む・上へのように、ドロップダウンの有無を設定で選べるボタンに用いる。ボタンを出していて、かつドロップダウンを添えない設定のときだけ表示する。
	/// </summary>
	/// <param name="showButton">ボタンを表示するかどうか。</param>
	/// <param name="showDropDown">ボタンにドロップダウンを添えるかどうか。</param>
	/// <returns>ドロップダウンの無いボタンの表示状態。</returns>
	public static Visibility PlainButtonVisibility(bool showButton, bool showDropDown)
	{
		return ToVisibility(showButton && !showDropDown);
	}




	/// <summary>
	/// 隠し属性の項目を半透明で表すための不透明度を返す。隠しの項目は薄く霞ませて、隠しファイル・隠しフォルダーであることを一目で分かるようにする。ファイル一覧の行とツリーのノードの不透明度に用いる。
	/// </summary>
	/// <param name="isHidden">隠し属性が付いているなら true。</param>
	/// <returns>隠しなら 0.5、そうでなければ 1.0。</returns>
	public static double HiddenOpacity(bool isHidden)
	{
		return isHidden ? 0.5 : 1.0;
	}




	/// <summary>
	/// 切り取り中の項目のアイコンを半透明で表すための不透明度を返す。エクスプローラーに倣い、クリップボードへ切り取りとして載っている項目はアイコンだけを薄くして、貼り付けで移動される予定であることを示す。ラベルには適用しない。
	/// </summary>
	/// <param name="isCut">クリップボードへ切り取りとして載っているなら true。</param>
	/// <returns>切り取り中なら 0.5、そうでなければ 1.0。</returns>
	public static double CutOpacity(bool isCut)
	{
		return isCut ? 0.5 : 1.0;
	}




	/// <summary>
	/// お気に入りツリーの行の不透明度を、ノードの種類で出し分ける。パスの枝分かれから合成したまとめノードを薄く見せて、登録済みのお気に入りと区別する。
	/// </summary>
	/// <param name="content">行が表す TreeViewNode の Content。お気に入りツリーでは FavoriteNodeViewModel が入る。</param>
	/// <returns>まとめノードなら 0.6、そうでなければ 1.0。</returns>
	public static double FavoriteNodeOpacity(object content)
	{
		return content is FavoriteNodeViewModel { IsGroup: true } ? 0.6 : 1.0;
	}




	/// <summary>
	/// 参照ピッカーの行の不透明度を、参照の種別で出し分ける。リモート追跡枝を薄く見せてローカルと分ける。薄さはコミットログの札のリモート追跡枝と揃える。
	/// </summary>
	/// <param name="kind">行の参照の種別。</param>
	/// <returns>リモート追跡枝なら 0.65、そうでなければ 1.0。</returns>
	public static double RemoteRefOpacity(RepoRefKind kind)
	{
		return kind == RepoRefKind.RemoteBranch ? 0.65 : 1.0;
	}




	/// <summary>
	/// 参照ピッカーの行の名前の太さを、現在の枝(HEAD)かどうかで出し分ける。今いる場所を一覧の中でも見分けられるようにする。
	/// </summary>
	/// <param name="isHead">現在チェックアウト中のブランチ(HEAD)なら true。</param>
	/// <returns>HEAD なら SemiBold、そうでなければ Normal。</returns>
	public static FontWeight HeadRefFontWeight(bool isHead)
	{
		return isHead ? FontWeights.SemiBold : FontWeights.Normal;
	}




	/// <summary>
	/// 関連リポジトリの行に掲げるアイコンのグリフを、項目の種別で出し分ける。サブモジュールは移動先がフォルダーであることをフォルダー形で、リモートは接続先が外の世界であることを地球形で示す。
	/// </summary>
	/// <param name="kind">行の項目の種別。</param>
	/// <returns>Segoe Fluent Icons のグリフの文字。</returns>
	public static string RelatedRepoGlyph(RelatedRepoKind kind)
	{
		return ((char)(kind == RelatedRepoKind.Submodule ? 0xE8B7 : 0xE774)).ToString();
	}




	/// <summary>
	/// 関連リポジトリの行の不透明度を、選んでも中身へ届かない項目かどうかで出し分ける。未取得のサブモジュールと、ブラウザーで開けない接続先のリモートを薄く見せる。
	/// </summary>
	/// <param name="isMuted">薄く見せる項目なら true。</param>
	/// <returns>薄く見せるなら 0.5、そうでなければ 1.0。</returns>
	public static double MutedOpacity(bool isMuted)
	{
		return isMuted ? 0.5 : 1.0;
	}




	/// <summary>
	/// 名前編集中のときに要素を表示するための可視性を返す。インライン編集欄の表示切替に用いる。
	/// </summary>
	/// <param name="isEditing">名前編集中なら true。</param>
	/// <returns>編集中なら <see cref="Visibility.Visible"/>、そうでなければ <see cref="Visibility.Collapsed"/>。</returns>
	public static Visibility VisibleWhenEditing(bool isEditing)
	{
		return isEditing ? Visibility.Visible : Visibility.Collapsed;
	}




	/// <summary>
	/// 名前編集中のときに要素を隠すための可視性を返す。編集欄と入れ替わる通常のラベルの表示切替に用いる。
	/// </summary>
	/// <param name="isEditing">名前編集中なら true。</param>
	/// <returns>編集中なら <see cref="Visibility.Collapsed"/>、そうでなければ <see cref="Visibility.Visible"/>。</returns>
	public static Visibility CollapsedWhenEditing(bool isEditing)
	{
		return isEditing ? Visibility.Collapsed : Visibility.Visible;
	}




	/// <summary>
	/// ファイル一覧の名前ブロック(アイコンと名前)の水平整列を返す。名前ブロックの矩形は右クリックで項目メニューを出す当たり判定を兼ねるため、通常は内容の幅までしか広げず、名前の右の空白を空欄扱いに保つ。名前編集中は入力欄に十分な幅を与えるため列いっぱいに広げる。
	/// </summary>
	/// <param name="isEditing">名前編集中なら true。</param>
	/// <returns>編集中なら <see cref="HorizontalAlignment.Stretch"/>、そうでなければ <see cref="HorizontalAlignment.Left"/>。</returns>
	public static HorizontalAlignment NameBlockAlignment(bool isEditing)
	{
		return isEditing ? HorizontalAlignment.Stretch : HorizontalAlignment.Left;
	}




	/// <summary>
	/// 選択中の行の空欄部分まで右クリックの当たり判定に含めるための、行テンプレートのルート要素の背景ブラシ。透明のブラシは無地の隙間もヒットテストの対象にする。全ての行で 1 つの実体を共有する。
	/// </summary>
	private static readonly Microsoft.UI.Xaml.Media.Brush RowHitTestBrush = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);




	/// <summary>
	/// ファイル一覧の行テンプレートのルート要素に敷く背景ブラシを、選択状態に応じて返す。選択中の行は透明のブラシで全面をヒットテストの対象にし、空欄部分の右クリックでも項目のメニューを出す。非選択の行は背景を持たせず、空欄部分の右クリックを下敷きの一覧へ抜けさせて空欄用メニューに委ねる。
	/// </summary>
	/// <param name="isSelected">この行が選択されているなら true。</param>
	/// <returns>選択中なら透明のブラシ、そうでなければ <see langword="null"/>。</returns>
	public static Microsoft.UI.Xaml.Media.Brush? RowHitTestBackground(bool isSelected)
	{
		return isSelected ? RowHitTestBrush : null;
	}




	/// <summary>
	/// ファイル一覧が見えているときに要素を表示するための可視性を返す。分割表示ではコミットログと並んでファイル一覧も見えているため、これも対象に含める。ステータスバーで、ファイル一覧が見えているときだけ項目数を出す表示切替に用いる。
	/// </summary>
	/// <param name="view">現在表示しているビュー。</param>
	/// <returns>ファイル一覧が見えているなら <see cref="Visibility.Visible"/>、そうでなければ <see cref="Visibility.Collapsed"/>。</returns>
	public static Visibility VisibleWhenFilesShown(ClientView view)
	{
		return view != ClientView.Log ? Visibility.Visible : Visibility.Collapsed;
	}




	/// <summary>
	/// コミットログが見えているときに要素を表示するための可視性を返す。分割表示ではファイル一覧と並んでコミットログも見えているため、これも対象に含める。ステータスバーで、コミットログが見えているときだけリポジトリの状態文を出す表示切替に用いる。
	/// </summary>
	/// <param name="view">現在表示しているビュー。</param>
	/// <returns>コミットログが見えているなら <see cref="Visibility.Visible"/>、そうでなければ <see cref="Visibility.Collapsed"/>。</returns>
	public static Visibility VisibleWhenLogShown(ClientView view)
	{
		return view != ClientView.Files ? Visibility.Visible : Visibility.Collapsed;
	}




	/// <summary>
	/// 真のときに要素を表示するための可視性を返す。右の変更ファイル一覧や左右の区切り線を、選択中の対象があるときだけ出す表示切替に用いる。
	/// </summary>
	/// <param name="visible">表示するなら true。</param>
	/// <returns>true なら <see cref="Visibility.Visible"/>、そうでなければ <see cref="Visibility.Collapsed"/>。</returns>
	public static Visibility VisibleWhen(bool visible)
	{
		return visible ? Visibility.Visible : Visibility.Collapsed;
	}




	/// <summary>
	/// 真のときに要素を畳むための可視性を返す。<see cref="VisibleWhen"/> と対にして、同じ条件で入れ替わる 2 つの要素を出し分けるのに用いる。
	/// </summary>
	/// <param name="hidden">畳むなら true。</param>
	/// <returns>true なら <see cref="Visibility.Collapsed"/>、そうでなければ <see cref="Visibility.Visible"/>。</returns>
	public static Visibility CollapsedWhen(bool hidden)
	{
		return hidden ? Visibility.Collapsed : Visibility.Visible;
	}




	/// <summary>
	/// 文字列が空のときに要素を畳むための可視性を返す。表示する文字列を持たない要素が余白だけを占めないようにするために用いる。
	/// </summary>
	/// <param name="text">判定する文字列。</param>
	/// <returns>null または空文字列なら <see cref="Visibility.Collapsed"/>、そうでなければ <see cref="Visibility.Visible"/>。</returns>
	public static Visibility CollapsedWhenEmpty(string text)
	{
		return string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
	}




	/// <summary>
	/// 文字列が空のときに null を返す。ツールチップは中身が空文字列でも空の枠を表示するため、表示する文字列が無いときにツールチップそのものを無くすために用いる。
	/// </summary>
	/// <param name="text">判定する文字列。</param>
	/// <returns>null または空文字列なら null、そうでなければ渡された文字列。</returns>
	public static object? NullWhenEmpty(string text)
	{
		if (string.IsNullOrEmpty(text))
			return null;
		else
			return text;
	}




	/// <summary>
	/// クライアント領域に表示するビューを、指定のビューへ合わせる。コミットログとファイル一覧の表示を切り替え、分割表示では両方を上下に並べて境界を出す。コミットログ用のツールバーボタンとタブの選択状態も追随させる。
	/// </summary>
	/// <param name="view">表示するビュー。</param>
	private void ApplyActiveView(ClientView view)
	{
		var showLog = view != ClientView.Files;
		var showFiles = view != ClientView.Log;
		var split = view == ClientView.Split;

		CommitLogView.Visibility = ToVisibility(showLog);
		FilesDetailView.Visibility = ToVisibility(showFiles);
		ClientSplitDivider.Visibility = ToVisibility(split);
		ClientSplitter.Visibility = ToVisibility(split);

		// 分割表示ではコミットログの下に境界が来るため、下の余白は境界の行に任せて重ねない。単独で表示しているときは、この余白がステータスバーとの間合いを作る。
		CommitLogView.Margin = new Thickness(8, 0, 8, split ? 0 : 8);

		ApplySplitRows(view);

		// 参照ピッカーと関連リポジトリピッカーは、コミットログが見えているときだけツールバーに出す。
		RefPickerButton.Visibility = ToVisibility(showLog);
		RelatedPickerButton.Visibility = ToVisibility(showLog);

		if (showLog)
		{
			// 畳まれている間に IsEnabled が変わったコントロールは、テンプレート未適用で視覚状態を遷移できず、表示されたときに有効時の見た目のまま現れることがある(非リポジトリのフォルダーで起動して初めてコミットログへ切り替えたときが該当)。表示へ切り替えた直後にレイアウトを確定させてテンプレートを適用し、視覚状態を IsEnabled の現在値に合わせて立て直す。
			RefPickerButton.UpdateLayout();
			SyncEnabledVisualState(RefPickerButton);
			SyncEnabledVisualState(RelatedPickerButton);
		}

		// タブの選択をビューへ合わせる。この書き換えが SelectionChanged を呼び戻して二重処理にならないよう抑止する。
		suppressSelectorSync = true;
		ViewSelectorBar.SelectedItem = view switch
		{
			ClientView.Files => FilesSelectorItem,
			ClientView.Split => SplitSelectorItem,
			_ => LogSelectorItem,
		};
		suppressSelectorSync = false;
	}




	/// <summary>
	/// コミットログとファイル一覧の行の高さを、指定のビューへ合わせる。単独で表示するビューでは、見せるほうの行に全高を与え、畳むほうの行は高さも縮み下限も 0 にして場所を取らせない。分割表示では両方に星の重みを配り、保存済みの配分(無ければ既定の配分)で分け合わせたうえで、それぞれに縮み下限を課す。星の重みで持つため、ウィンドウの高さが変わっても配分は保たれる。
	/// </summary>
	/// <param name="view">表示するビュー。</param>
	private void ApplySplitRows(ClientView view)
	{
		switch (view)
		{
			case ClientView.Log:
				LogRow.MinHeight = 0;
				FilesRow.MinHeight = 0;
				LogRow.Height = new GridLength(1, GridUnitType.Star);
				FilesRow.Height = new GridLength(0, GridUnitType.Pixel);
				break;

			case ClientView.Files:
				LogRow.MinHeight = 0;
				FilesRow.MinHeight = 0;
				LogRow.Height = new GridLength(0, GridUnitType.Pixel);
				FilesRow.Height = new GridLength(1, GridUnitType.Star);
				break;

			default:
				var ratio = ViewModel.SplitLogRatio is double saved && saved > 0 && saved < 1 ? saved : DefaultSplitLogRatio;
				LogRow.MinHeight = SplitPaneMinHeight;
				FilesRow.MinHeight = SplitPaneMinHeight;
				LogRow.Height = new GridLength(ratio, GridUnitType.Star);
				FilesRow.Height = new GridLength(1 - ratio, GridUnitType.Star);
				break;
		}
	}




	/// <summary>
	/// ファイル一覧の見た目を、指定の表示モードと現在地の種類へ合わせる。詳細表示とサムネイル表示ではパネル(縦一列・タイル敷き詰め)と項目テンプレート・コンテナスタイルを差し替え、列見出しはサムネイル表示では意味を持たないため畳む。ごみ箱では掲げる列も行の中身も異なるため、行のテンプレートと列見出しをごみ箱用のものへ入れ替える。ツールバーのセグメントボタンの選択も追随させる。前回と同じ組み合わせへの適用し直しでは何もしない。
	/// </summary>
	/// <param name="mode">適用する表示モード。</param>
	/// <param name="recycleBin">現在地がごみ箱なら true。</param>
	private void ApplyFilesViewMode(FileViewMode mode, bool recycleBin)
	{
		if (appliedFilesViewMode == mode && appliedRecycleBinLayout == recycleBin)
		{
			return;
		}

		appliedFilesViewMode = mode;
		appliedRecycleBinLayout = recycleBin;

		// XAML 側で ListView に与えてある詳細表示のテンプレートとコンテナスタイルを、差し替える前に控えておく。
		detailsItemTemplate ??= FilesView.ItemTemplate;
		detailsItemContainerStyle ??= FilesView.ItemContainerStyle;

		var thumbnails = mode == FileViewMode.Thumbnails;

		// 列見出しは詳細表示のときだけ出し、そのうえで現在地に合う方だけを見せる。
		FilesHeaderGrid.Visibility = !thumbnails && !recycleBin ? Visibility.Visible : Visibility.Collapsed;
		RecycleBinHeaderGrid.Visibility = !thumbnails && recycleBin ? Visibility.Visible : Visibility.Collapsed;

		FilesView.ItemTemplate = (thumbnails, recycleBin) switch
		{
			(true, true) => (DataTemplate)Resources["RecycleBinTileTemplate"],
			(true, false) => (DataTemplate)Resources["FileTileTemplate"],
			(false, true) => (DataTemplate)Resources["RecycleBinRowTemplate"],
			_ => detailsItemTemplate,
		};

		// サムネイル表示の器は GridViewItem で、スタイルは一覧が器を作成する時に付ける。
		// ItemContainerStyle は ListViewItem が対象なので、サムネイル表示では外す。
		// 器は、下のパネルの差し替えで作成し直される
		FilesView.TileContainerStyle = thumbnails ? (Style)Resources["FilesTileContainerStyle"] : null;
		FilesView.ItemContainerStyle = thumbnails ? null : detailsItemContainerStyle;
		FilesView.ItemsPanel = (ItemsPanelTemplate)Resources[thumbnails ? "FilesThumbnailsItemsPanel" : "FilesDetailsItemsPanel"];

		// セグメントボタンの選択を現在のモードへ追随させる。この書き換えが SelectionChanged を経て ViewModel への再通知にならないよう、同期中はフラグで抑止する。
		suppressFilesViewSync = true;
		FilesViewSegmented.SelectedIndex = thumbnails ? 1 : 0;
		suppressFilesViewSync = false;

		ApplyRecycleBinCommands(recycleBin);
	}




	/// <summary>
	/// 現在地に働きかけるツールバーのボタンを、ごみ箱で意味を持つかどうかに合わせて出し分ける。ごみ箱には物を作れず、隠し属性で項目が絞られることもなく、作業ディレクトリとして辿れる実体も無い。
	/// </summary>
	/// <param name="recycleBin">現在地がごみ箱なら true。</param>
	private void ApplyRecycleBinCommands(bool recycleBin)
	{
		NewFolderButton.Visibility = ToVisibility(!recycleBin);
		ShowHiddenButton.Visibility = ToVisibility(!recycleBin);
		TerminalHereButton.IsEnabled = !recycleBin;
	}




	/// <summary>
	/// ツールバーのセグメントボタンで表示モードが選ばれたとき、そのモードへの切り替えを ViewModel に通知する。どのモードかは項目の Tag で判別する。見た目の差し替えは ViewModel のプロパティ変化を受けた <see cref="ApplyFilesViewMode"/> が行う。Ctrl+クリック等で選択が外れたときは、現在のモードの選択へ戻すだけで何もしない。
	/// </summary>
	private void FilesViewSegmented_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (suppressFilesViewSync)
		{
			return;
		}

		if (FilesViewSegmented.SelectedItem is not FrameworkElement item)
		{
			suppressFilesViewSync = true;
			FilesViewSegmented.SelectedIndex = appliedFilesViewMode == FileViewMode.Thumbnails ? 1 : 0;
			suppressFilesViewSync = false;
			return;
		}

		ViewModel.SetFilesViewMode((item.Tag as string) == "thumbnails" ? FileViewMode.Thumbnails : FileViewMode.Details);
	}




	/// <summary>
	/// コントロールの視覚状態を IsEnabled の現在値に合わせて立て直す。視覚状態の記録上は既に目的の状態でも、見た目に反映されていないことがあるため、一度 Normal を経由してから遷移し直して必ず適用させる。
	/// </summary>
	/// <param name="control">視覚状態を立て直すコントロール。</param>
	private static void SyncEnabledVisualState(Control control)
	{
		VisualStateManager.GoToState(control, "Normal", false);

		if (!control.IsEnabled)
		{
			VisualStateManager.GoToState(control, "Disabled", false);
		}
	}




	/// <summary>
	/// ビュー切替タブが操作されたとき、選ばれたタブに対応するビューへ切り替えるよう ViewModel に通知する。
	/// </summary>
	private void ViewSelectorBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
	{
		if (suppressSelectorSync)
		{
			return;
		}

		var view = sender.SelectedItem == FilesSelectorItem ? ClientView.Files : sender.SelectedItem == SplitSelectorItem ? ClientView.Split : ClientView.Log;
		ViewModel.SetActiveView(view);
	}




	/// <summary>
	/// ファイル一覧の列見出しがクリックされたとき、その列でファイル一覧を並べ替えるよう ViewModel に依頼する。並び基準の切り替えと昇順・降順の反転は ViewModel に委ねる。切り替え後の見出しのシェブロンは、ViewModel の SortColumn・SortAscending の変化を ViewModel_PropertyChanged が拾って反映する。どの列かはボタンの Tag で判別する。
	/// </summary>
	private void FilesHeader_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not FrameworkElement element || element.Tag is not string tag)
		{
			return;
		}

		ViewModel.SortEntriesBy(ColumnForTag(tag));
	}




	/// <summary>
	/// ファイル一覧の空欄用の右クリックメニューの並び替えで並びが選ばれたとき、その列と方向でファイル一覧を並べ替えるよう ViewModel に依頼し、空欄メニューを閉じる。項目は列と昇順・降順の組み合わせを平坦に並べたもので、1 回の選択で列と方向の両方が決まる。どの並びかは項目の Tag(「列-方向」)で判別する。並び替えのサブメニューは親の空欄メニュー(CommandBarFlyout)と別のポップアップとして開き、項目の選択では項目の属する MenuFlyout しか閉じないため、親を明示的に閉じる。
	/// </summary>
	private void FilesSortCombo_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not FrameworkElement element || element.Tag is not string tag)
		{
			return;
		}

		var parts = tag.Split('-');
		ViewModel.SetSortState(ColumnForTag(parts[0]), parts[^1] == "asc");
		FilesView.ContextFlyout?.Hide();
	}




	/// <summary>
	/// 列見出しや並び替えメニューの項目に付けた印から、対応する並び基準の列を導く。
	/// </summary>
	/// <param name="tag">項目に付けた列の印。</param>
	/// <returns>対応する列。当てはまるものが無ければ名前。</returns>
	private static FileSortColumn ColumnForTag(string tag)
	{
		return tag switch
		{
			"modified" => FileSortColumn.Modified,
			"created" => FileSortColumn.Created,
			"accessed" => FileSortColumn.Accessed,
			"size" => FileSortColumn.Size,
			"type" => FileSortColumn.Type,
			"originalLocation" => FileSortColumn.OriginalLocation,
			"deletedAt" => FileSortColumn.DeletedAt,
			_ => FileSortColumn.Name,
		};
	}




	/// <summary>
	/// ファイル一覧の空欄用の右クリックメニューの並び替えサブメニューへ、各項目のラベルと現在の並びのチェックを反映する。項目は列と昇順・降順の組み合わせごとにあり、ラベルには列見出しが並び基準になったときと同じ並び順つきの文言を流用して、文言の出所を 1 つに保つ。チェックは現在の並びに一致する 1 項目だけへ付ける。現在地に掲げられない列の項目は畳み、通常のフォルダーとごみ箱で選べる並びを一覧の列に揃える。メニューを開く直前に呼ぶ。
	/// </summary>
	private void SyncSortMenu()
	{
		var items = new (RadioMenuFlyoutItem Item, string ResourceKey, FileSortColumn Column, bool Ascending)[]
		{
			(FilesSortMenuNameAsc, "SortNameAsc", FileSortColumn.Name, true),
			(FilesSortMenuNameDesc, "SortNameDesc", FileSortColumn.Name, false),
			(FilesSortMenuModifiedAsc, "SortModifiedAsc", FileSortColumn.Modified, true),
			(FilesSortMenuModifiedDesc, "SortModifiedDesc", FileSortColumn.Modified, false),
			(FilesSortMenuCreatedAsc, "SortCreatedAsc", FileSortColumn.Created, true),
			(FilesSortMenuCreatedDesc, "SortCreatedDesc", FileSortColumn.Created, false),
			(FilesSortMenuAccessedAsc, "SortAccessedAsc", FileSortColumn.Accessed, true),
			(FilesSortMenuAccessedDesc, "SortAccessedDesc", FileSortColumn.Accessed, false),
			(FilesSortMenuSizeAsc, "SortSizeAsc", FileSortColumn.Size, true),
			(FilesSortMenuSizeDesc, "SortSizeDesc", FileSortColumn.Size, false),
			(FilesSortMenuTypeAsc, "SortTypeAsc", FileSortColumn.Type, true),
			(FilesSortMenuTypeDesc, "SortTypeDesc", FileSortColumn.Type, false),
			(FilesSortMenuOriginalLocationAsc, "SortOriginalLocationAsc", FileSortColumn.OriginalLocation, true),
			(FilesSortMenuOriginalLocationDesc, "SortOriginalLocationDesc", FileSortColumn.OriginalLocation, false),
			(FilesSortMenuDeletedAtAsc, "SortDeletedAtAsc", FileSortColumn.DeletedAt, true),
			(FilesSortMenuDeletedAtDesc, "SortDeletedAtDesc", FileSortColumn.DeletedAt, false),
		};

		foreach (var (item, resourceKey, column, ascending) in items)
		{
			item.Text = Loc.Get(resourceKey);
			item.IsChecked = ViewModel.SortColumn == column && ViewModel.SortAscending == ascending;
			item.Visibility = ToVisibility(IsColumnAvailable(column));
		}
	}




	/// <summary>
	/// 指定の列が、現在地の一覧に掲げられているかどうかを返す。更新日時・作成日時・アクセス日時・種類は通常のフォルダーにしかなく、元の場所・削除日時はごみ箱にしかない。
	/// </summary>
	/// <param name="column">判定する列。</param>
	/// <returns>掲げられているなら true。</returns>
	private bool IsColumnAvailable(FileSortColumn column)
	{
		return column switch
		{
			FileSortColumn.Modified or FileSortColumn.Created or FileSortColumn.Accessed or FileSortColumn.Type => !ViewModel.IsRecycleBin,
			FileSortColumn.OriginalLocation or FileSortColumn.DeletedAt => ViewModel.IsRecycleBin,
			_ => true,
		};
	}




	/// <summary>
	/// ファイル一覧の列見出しに、現在の並び基準と昇順・降順を表すシェブロンを反映する。並び基準の列にだけシェブロンを表示し、昇順なら上向き、降順なら下向きにする。あわせて、並び基準になっている列の見出し文言に、その列の値での並び方向(名前は A→Z / Z→A、日時の各列は古い順 / 新しい順、サイズは小さい順 / 大きい順)を添える。基準でない列は方向を示さず素の見出しに戻す。
	/// </summary>
	private void ApplySortIndicators()
	{
		// 昇順は上向き(ChevronUp)、降順は下向き(ChevronDown)のシェブロン。
		var glyph = ((char)(ViewModel.SortAscending ? 0xE70E : 0xE70D)).ToString();
		NameSortGlyph.Glyph = glyph;
		ModifiedSortGlyph.Glyph = glyph;
		CreatedSortGlyph.Glyph = glyph;
		AccessedSortGlyph.Glyph = glyph;
		SizeSortGlyph.Glyph = glyph;
		TypeSortGlyph.Glyph = glyph;

		RecycleBinNameSortGlyph.Glyph = glyph;
		OriginalLocationSortGlyph.Glyph = glyph;
		DeletedAtSortGlyph.Glyph = glyph;
		RecycleBinSizeSortGlyph.Glyph = glyph;

		NameSortGlyph.Visibility = ViewModel.SortColumn == FileSortColumn.Name ? Visibility.Visible : Visibility.Collapsed;
		ModifiedSortGlyph.Visibility = ViewModel.SortColumn == FileSortColumn.Modified ? Visibility.Visible : Visibility.Collapsed;
		CreatedSortGlyph.Visibility = ViewModel.SortColumn == FileSortColumn.Created ? Visibility.Visible : Visibility.Collapsed;
		AccessedSortGlyph.Visibility = ViewModel.SortColumn == FileSortColumn.Accessed ? Visibility.Visible : Visibility.Collapsed;
		SizeSortGlyph.Visibility = ViewModel.SortColumn == FileSortColumn.Size ? Visibility.Visible : Visibility.Collapsed;
		TypeSortGlyph.Visibility = ViewModel.SortColumn == FileSortColumn.Type ? Visibility.Visible : Visibility.Collapsed;

		RecycleBinNameSortGlyph.Visibility = NameSortGlyph.Visibility;
		OriginalLocationSortGlyph.Visibility = ViewModel.SortColumn == FileSortColumn.OriginalLocation ? Visibility.Visible : Visibility.Collapsed;
		DeletedAtSortGlyph.Visibility = ViewModel.SortColumn == FileSortColumn.DeletedAt ? Visibility.Visible : Visibility.Collapsed;
		RecycleBinSizeSortGlyph.Visibility = SizeSortGlyph.Visibility;

		// 並び基準の列にだけ、その列の値での並び方向を見出しへ添える。名前は文字コードの昇順で A→Z・降順で Z→A、日時の各列は昇順で古い日付が先に来るため古い順・降順で新しい順、サイズは昇順で小さいものが先に来るため小さい順・降順で大きい順。基準でない列は素の見出しへ戻す。
		NameHeaderText.Text = ViewModel.SortColumn == FileSortColumn.Name
			? (ViewModel.SortAscending ? Loc.Get("SortNameAsc") : Loc.Get("SortNameDesc"))
			: Loc.Get("FilesHeaderName/Text");
		ModifiedHeaderText.Text = ViewModel.SortColumn == FileSortColumn.Modified
			? (ViewModel.SortAscending ? Loc.Get("SortModifiedAsc") : Loc.Get("SortModifiedDesc"))
			: Loc.Get("FilesHeaderModified/Text");
		CreatedHeaderText.Text = ViewModel.SortColumn == FileSortColumn.Created
			? (ViewModel.SortAscending ? Loc.Get("SortCreatedAsc") : Loc.Get("SortCreatedDesc"))
			: Loc.Get("FilesHeaderCreated/Text");
		AccessedHeaderText.Text = ViewModel.SortColumn == FileSortColumn.Accessed
			? (ViewModel.SortAscending ? Loc.Get("SortAccessedAsc") : Loc.Get("SortAccessedDesc"))
			: Loc.Get("FilesHeaderAccessed/Text");
		SizeHeaderText.Text = ViewModel.SortColumn == FileSortColumn.Size
			? (ViewModel.SortAscending ? Loc.Get("SortSizeAsc") : Loc.Get("SortSizeDesc"))
			: Loc.Get("FilesHeaderSize/Text");
		TypeHeaderText.Text = ViewModel.SortColumn == FileSortColumn.Type
			? (ViewModel.SortAscending ? Loc.Get("SortTypeAsc") : Loc.Get("SortTypeDesc"))
			: Loc.Get("FilesHeaderType/Text");

		// ごみ箱の見出しにも同じ扱いを施す。名前とサイズは通常のフォルダーと同じ文言を使う。
		RecycleBinNameHeaderText.Text = NameHeaderText.Text;
		RecycleBinSizeHeaderText.Text = SizeHeaderText.Text;
		OriginalLocationHeaderText.Text = ViewModel.SortColumn == FileSortColumn.OriginalLocation
			? (ViewModel.SortAscending ? Loc.Get("SortOriginalLocationAsc") : Loc.Get("SortOriginalLocationDesc"))
			: Loc.Get("FilesHeaderOriginalLocation/Text");
		DeletedAtHeaderText.Text = ViewModel.SortColumn == FileSortColumn.DeletedAt
			? (ViewModel.SortAscending ? Loc.Get("SortDeletedAtAsc") : Loc.Get("SortDeletedAtDesc"))
			: Loc.Get("FilesHeaderDeletedAt/Text");
	}




	/// <summary>
	/// ファイル一覧の列見出しの右クリックメニューを開くとき、各項目のチェックを現在の列の表示状態に合わせる。
	/// </summary>
	private void FilesColumnMenu_Opening(object sender, object e)
	{
		FilesColumnMenuModified.IsChecked = filesModifiedColumn.IsVisible;
		FilesColumnMenuCreated.IsChecked = filesCreatedColumn.IsVisible;
		FilesColumnMenuAccessed.IsChecked = filesAccessedColumn.IsVisible;
		FilesColumnMenuSize.IsChecked = filesSizeColumn.IsVisible;
		FilesColumnMenuType.IsChecked = filesTypeColumn.IsVisible;
	}




	/// <summary>
	/// ファイル一覧の列見出しの右クリックメニューで列の表示・非表示が切り替えられたとき、切り替え後のチェックを対応する列の表示状態へ写して保存する。どの列かは項目の Tag で判別する。
	/// </summary>
	private void FilesColumnMenu_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not ToggleMenuFlyoutItem item || item.Tag is not string tag)
		{
			return;
		}

		var state = tag switch
		{
			"modified" => filesModifiedColumn,
			"created" => filesCreatedColumn,
			"accessed" => filesAccessedColumn,
			"type" => filesTypeColumn,
			_ => filesSizeColumn,
		};

		state.IsVisible = item.IsChecked;
		SaveColumnVisibility();
	}




	/// <summary>
	/// ごみ箱の列見出しの右クリックメニューを開くとき、各項目のチェックを現在の列の表示状態に合わせる。
	/// </summary>
	private void RecycleBinColumnMenu_Opening(object sender, object e)
	{
		RecycleBinColumnMenuOriginalLocation.IsChecked = recycleBinOriginalLocationColumn.IsVisible;
		RecycleBinColumnMenuDeletedAt.IsChecked = recycleBinDeletedAtColumn.IsVisible;
		RecycleBinColumnMenuSize.IsChecked = recycleBinSizeColumn.IsVisible;
	}




	/// <summary>
	/// ごみ箱の列見出しの右クリックメニューで列の表示・非表示が切り替えられたとき、切り替え後のチェックを対応する列の表示状態へ写して保存する。どの列かは項目の Tag で判別する。
	/// </summary>
	private void RecycleBinColumnMenu_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not ToggleMenuFlyoutItem item || item.Tag is not string tag)
		{
			return;
		}

		var state = tag switch
		{
			"originalLocation" => recycleBinOriginalLocationColumn,
			"deletedAt" => recycleBinDeletedAtColumn,
			_ => recycleBinSizeColumn,
		};

		state.IsVisible = item.IsChecked;
		SaveColumnVisibility();
	}




	/// <summary>
	/// コミットログの列見出しの右クリックメニューを開くとき、SHA 列の項目のチェックを現在の表示状態に合わせる。
	/// </summary>
	private void CommitColumnMenu_Opening(object sender, object e)
	{
		CommitColumnMenuSha.IsChecked = commitShaColumn.IsVisible;
	}




	/// <summary>
	/// コミットログの列見出しの右クリックメニューで SHA 列の表示・非表示が切り替えられたとき、切り替え後のチェックを表示状態へ写して保存する。
	/// </summary>
	private void CommitColumnMenu_Click(object sender, RoutedEventArgs e)
	{
		commitShaColumn.IsVisible = CommitColumnMenuSha.IsChecked;
		SaveColumnVisibility();
	}




	/// <summary>
	/// 一覧の列の表示・非表示の現在値をまとめて保存する。列見出しの右クリックメニューでの切り替えのたびに呼び、再起動をまたいで保つ。
	/// </summary>
	private void SaveColumnVisibility()
	{
		columnStore.Save(new ColumnVisibility
		{
			FilesModified = filesModifiedColumn.IsVisible,
			FilesCreated = filesCreatedColumn.IsVisible,
			FilesAccessed = filesAccessedColumn.IsVisible,
			FilesSize = filesSizeColumn.IsVisible,
			FilesType = filesTypeColumn.IsVisible,
			CommitSha = commitShaColumn.IsVisible,
			RecycleBinOriginalLocation = recycleBinOriginalLocationColumn.IsVisible,
			RecycleBinDeletedAt = recycleBinDeletedAtColumn.IsVisible,
			RecycleBinSize = recycleBinSizeColumn.IsVisible,
		});
	}




	/// <summary>
	/// ファイル一覧の項目がダブルクリックされたとき、その項目を開く。シングルクリックは選択に充て、標準的なファイルマネージャに倣ってダブルクリックを開く操作に割り当てる。非選択の行のラベル外(行の地)は空欄扱いのため、押下の振り分けと同じ境界(<see cref="IsRowChrome"/>)でダブルクリックでも開かない。
	/// </summary>
	private async void FilesView_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
	{
		var node = e.OriginalSource as DependencyObject;
		while (node is not null and not SelectorItem)
		{
			node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node);
		}

		if (node is SelectorItem item && !item.IsSelected && IsRowChrome(e.OriginalSource as DependencyObject, item))
		{
			return;
		}

		// ごみ箱の項目は捨てられた控えであって、そこから開く相手にはならない。エクスプローラーと同じくダブルクリックでは何も起こさない。
		if ((e.OriginalSource as FrameworkElement)?.DataContext is FileSystemEntry entry)
		{
			await OpenEntryAsync(entry);
		}
	}




	/// <summary>
	/// 項目上のポインタイベントの発生源が、行の地(ラベル外)かどうかを判定する。ラベル(アイコン・名前・日時・サイズや、選択中の行の全面を覆う透明背景)への入力はデータテンプレート内の要素が受けるため、発生源からテンプレートのルート(<see cref="ContentControl.ContentTemplateRoot"/>)を経て項目へ至る。テンプレートのルートを経ずに項目へ到達した入力を、項目の地(コンテナの背景)への入力とみなす。
	/// </summary>
	/// <param name="source">ポインタイベントの発生源。</param>
	/// <param name="item">発生源を含む項目。</param>
	/// <returns>行の地への入力なら true。ラベルに触れていれば false。</returns>
	private static bool IsRowChrome(DependencyObject? source, SelectorItem item)
	{
		var contentRoot = item.ContentTemplateRoot;
		for (var node = source; node is not null; node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node))
		{
			if (ReferenceEquals(node, contentRoot))
			{
				return false;
			}

			if (ReferenceEquals(node, item))
			{
				return true;
			}
		}

		return true;
	}




	/// <summary>
	/// ファイル一覧の項目を開く。フォルダーはこのアプリの現在地として開き、ファイルは OS の関連付けに従って既定のアプリへ委ねる。移動時のコミットログ読み込みは ViewModel 側でバックグラウンドへ逃がされるため、ここでは待機するだけで UI スレッドを塞がない。
	/// </summary>
	/// <param name="entry">開く項目。</param>
	private async Task OpenEntryAsync(FileSystemEntry entry)
	{
		if (entry.IsDirectory)
		{
			await NavigateWithFeedbackAsync(entry.FullPath);
		}
		else
		{
			OpenWithDefaultApp(entry.FullPath);
		}
	}




	/// <summary>
	/// ファイルを OS の関連付けに従って既定のアプリで開く。関連付けが無いファイルでは、エクスプローラーと同じくシェルの「どのように開きますか?」へ導く。関連付けの解決はシェル依存の操作のためガワ側に閉じ込める。
	/// </summary>
	/// <param name="path">開くファイルのフルパス。</param>
	private void OpenWithDefaultApp(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return;
		}

		// UseShellExecute により、パスの拡張子から起動するアプリの解決をシェルへ委ねる。
		var startInfo = new ProcessStartInfo(path) { UseShellExecute = true };

		try
		{
			Process.Start(startInfo);
		}
		catch (Win32Exception exception) when (exception.NativeErrorCode == ErrorNoAssociation)
		{
			ShowOpenWithDialog(path);
		}
		catch (Win32Exception)
		{
			ViewModel.StatusText = string.Format(Loc.Get("StatusOpenFailed"), path);
		}
	}




	/// <summary>
	/// 開く相手の決まっていないファイルに対し、シェルの「どのように開きますか?」を出してアプリを選ばせる。ダイアログはシェルが自前のプロセスで出すため、このアプリの UI は塞がらない。
	/// </summary>
	/// <param name="path">開くアプリを選ぶ対象のフルパス。</param>
	private static void ShowOpenWithDialog(string path)
	{
		// OpenAs_RunDLL は続く文字列の全体を対象のパスとして受け取る。空白を含むパスを引用符で囲むとその引用符ごとパスとして扱われるため、引数は組み立てたまま渡す。
		var startInfo = new ProcessStartInfo("rundll32.exe")
		{
			Arguments = $"shell32.dll,OpenAs_RunDLL {path}"
		};
		Process.Start(startInfo);
	}




	/// <summary>
	/// ファイル一覧の選択が変わったとき、選択中の項目数を ViewModel へ伝え、各項目の選択状態を行に反映する。選択件数の把握はビュー側の責務のため、ここで数えて <see cref="ShellViewModel.SelectedEntryCount"/> へ渡す。行の <see cref="FileSystemEntry.IsSelected"/> は、選択中の行の空欄部分まで右クリックの当たり判定に含めるための背景の切り替えに用いる。
	/// </summary>
	private void FilesView_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		ViewModel.SelectedEntryCount = FilesView.SelectedItems.Count;

		foreach (var item in e.RemovedItems.OfType<FileSystemEntryBase>())
		{
			item.IsSelected = false;
		}

		foreach (var item in e.AddedItems.OfType<FileSystemEntryBase>())
		{
			item.IsSelected = true;
		}
	}




	/// <summary>
	/// ファイル一覧で選択中の項目を、一覧の表示順に並べて返す。<see cref="ListViewBase.SelectedItems"/> は選んだ順で並ぶため、複数の項目へ働きかける操作やパスの列挙が一覧の見た目と食い違わないよう、ここで表示順へ揃える。
	/// </summary>
	/// <returns>選択中の項目の一覧。選択が無ければ空。</returns>
	private List<FileSystemEntryBase> GetSelectedEntries()
	{
		var selected = FilesView.SelectedItems.OfType<FileSystemEntryBase>().ToList();
		if (selected.Count <= 1)
		{
			return selected;
		}

		var set = new HashSet<FileSystemEntryBase>(selected);
		return FilesView.Items.OfType<FileSystemEntryBase>().Where(set.Contains).ToList();
	}




	/// <summary>
	/// ごみ箱の一覧で選択中の項目を、一覧の表示順に並べて返す。ごみ箱を表示していないときは常に空になる。
	/// </summary>
	/// <returns>選択中の項目の一覧。選択が無ければ空。</returns>
	private List<RecycleBinEntry> GetSelectedRecycleBinEntries()
	{
		return GetSelectedEntries().OfType<RecycleBinEntry>().ToList();
	}




	/// <summary>
	/// ファイル一覧で選択中の、実体のあるファイル・フォルダーを一覧の表示順に並べて返す。コピーや複製のように働きかける先がディスク上の実体でなければ成り立たない操作に用いる。ごみ箱を表示しているときは常に空になり、それらの操作はそのまま何も起こさない。
	/// </summary>
	/// <returns>選択中の項目の一覧。選択が無ければ空。</returns>
	private List<FileSystemEntry> GetSelectedFileEntries()
	{
		return GetSelectedEntries().OfType<FileSystemEntry>().ToList();
	}




	/// <summary>
	/// 項目ドラッグの開始待ちの追跡状態を片付ける。
	/// </summary>
	private void ResetItemDragTracking()
	{
		itemDragPending = false;
		itemDragPressedEntry = null;
	}




	/// <summary>
	/// 項目上のポインタイベントの発生源が、テキスト入力欄(名前編集欄など)の中かどうかを判定する。
	/// </summary>
	/// <param name="source">ポインタイベントの発生源。</param>
	/// <param name="item">発生源を含む項目。</param>
	/// <returns>テキスト入力欄の中なら true。</returns>
	private static bool IsWithinTextBox(DependencyObject? source, SelectorItem item)
	{
		for (var node = source; node is not null; node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node))
		{
			if (node is TextBox)
			{
				return true;
			}

			if (ReferenceEquals(node, item))
			{
				return false;
			}
		}

		return false;
	}




	/// <summary>
	/// ファイル一覧の項目ドラッグを、ゴーストの代理要素から始める。ドラッグの見た目は開始要素のスナップショットになるため、押された項目のアイコンと件数バッジをゴーストへ整え、カーソル直下(アイコン中心がカーソルに重なる位置)へ出してから開始する。カーソル位置から始まるため、行の位置からゴーストが滑ってくる動きは起きない。持ち出す対象は選択中の項目一式とし、押された項目が選択に含まれないときはその単体にする。
	/// </summary>
	/// <param name="e">しきい値を超えた移動のポインタイベント。</param>
	/// <param name="pressedEntry">押下された項目。</param>
	private void BeginItemDrag(PointerRoutedEventArgs e, FileSystemEntry pressedEntry)
	{
		// 持ち出せるのは実体のあるファイル・フォルダーだけ。ごみ箱の項目は捨てられた控えで持ち出す先を持たないため、選択に混じっていても外す。
		var entries = GetSelectedEntries().OfType<FileSystemEntry>().ToList();
		if (!entries.Contains(pressedEntry))
		{
			entries = [pressedEntry];
		}

		itemDragEntries = entries;

		// ゴーストのアイコンをまず置き石のグリフにし、実物のアイコンが引けたら差し替える。押下時に温めてあるため、通常は開始時点で貯まっている。
		var token = ++itemDragGhostToken;
		DragGhostFallbackIcon.Glyph = pressedEntry.IsDirectory ? "" : "";
		DragGhostImage.Source = null;
		DragGhostImage.Visibility = Visibility.Collapsed;
		DragGhostFallbackIcon.Visibility = Visibility.Visible;
		SetGhostIcon(pressedEntry, token);

		DragGhostBadge.Visibility = entries.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
		DragGhostBadgeText.Text = entries.Count.ToString();

		var overlayPos = e.GetCurrentPoint(FilesOverlay).Position;
		Canvas.SetLeft(DragGhost, overlayPos.X - (DragGhost.Width / 2));
		Canvas.SetTop(DragGhost, overlayPos.Y - (DragGhost.Height / 2));
		DragGhost.Visibility = Visibility.Visible;
		DragGhost.UpdateLayout();

		StartGhostDrag(e.GetCurrentPoint(DragGhost));
	}




	/// <summary>
	/// ゴーストのアイコンへ、項目のシェルアイコンを表示寸法に合う画素で引いて差し込む。解決を待つ間に別のドラッグが始まっていたら、遅れて届いたアイコンは捨てる。
	/// </summary>
	/// <param name="entry">アイコンを引く項目。</param>
	/// <param name="token">呼び出し時点のドラッグの識別番号。</param>
	private async void SetGhostIcon(FileSystemEntry entry, int token)
	{
		var source = await IconCache.GetAsync(entry, GhostIconPixelSize());
		if (source is null || token != itemDragGhostToken)
		{
			return;
		}

		DragGhostImage.Source = source;
		DragGhostImage.Visibility = Visibility.Visible;
		DragGhostFallbackIcon.Visibility = Visibility.Collapsed;
	}





	/// <summary>
	/// ゴーストのアイコンに要求する画素寸法を決める。表示寸法に画面の拡大率を掛けた物理画素で引き、表示時の拡大によるぼやけを避ける。
	/// </summary>
	/// <returns>一辺の画素寸法。</returns>
	private int GhostIconPixelSize()
	{
		var scale = XamlRoot?.RasterizationScale ?? 1.0;
		return (int)Math.Round(DragGhostImage.Width * scale);
	}




	/// <summary>
	/// ゴーストの代理要素からドラッグを始め、完了後に片付ける。ドラッグビジュアルのスナップショットは開始処理の同期区間ではなく後続の描画パスで非同期に取られるため、取り損ねないよう描画完了通知を 2 回見送ってから代理要素を畳む。早く畳みすぎると寸法 0 の扱いで黙ってビジュアル無しになる。
	/// </summary>
	/// <param name="pointerPoint">ドラッグを始めるポインタの位置(代理要素基準)。</param>
	private async void StartGhostDrag(Microsoft.UI.Input.PointerPoint pointerPoint)
	{
		itemDragInFlight = true;

		int frames = 0;
		EventHandler<Microsoft.UI.Xaml.Media.RenderedEventArgs>? hideHandler = null;

		try
		{
			var operation = DragGhost.StartDragAsync(pointerPoint);

			hideHandler = (_, _) =>
			{
				frames++;
				if (frames >= 2)
				{
					Microsoft.UI.Xaml.Media.CompositionTarget.Rendered -= hideHandler;
					DragGhost.Visibility = Visibility.Collapsed;
				}
			};
			Microsoft.UI.Xaml.Media.CompositionTarget.Rendered += hideHandler;

			await operation;
		}
		catch (Exception)
		{
			// ドラッグが始められなかった(昇格実行等)場合も、選択やクリックの通常動作は損なわれないため黙って諦める。
		}
		finally
		{
			// 描画が 2 回来る前にドラッグが終わった場合に購読が残らないよう、ここで必ず外す。残すと次のドラッグの描画パスで発火し、スナップショット取得前にゴーストを畳んでしまうことがある。二重の解除は害にならない。
			if (hideHandler is not null)
			{
				Microsoft.UI.Xaml.Media.CompositionTarget.Rendered -= hideHandler;
			}

			itemDragInFlight = false;
			DragGhost.Visibility = Visibility.Collapsed;
		}
	}




	/// <summary>
	/// ゴーストの代理要素のドラッグが始まったとき、持ち出す対象を DataPackage へ載せる。ドラッグ対象のパスと種別はこの時点でローカルへ写し取り、遅延プロバイダの実行までに ViewModel 側の一覧が変わっても影響を受けないようにする。
	/// </summary>
	private void DragGhost_DragStarting(UIElement sender, DragStartingEventArgs args)
	{
		var entries = itemDragEntries
			.Select(entry => (entry.FullPath, entry.IsDirectory))
			.ToList();

		if (entries.Count == 0)
		{
			args.Cancel = true;
			return;
		}

		// 宛先が移動・複製から選べるよう、許可の集合を AllowedOperations と RequestedOperation の両方へ掲げる。この環境では宛先の DragOver へ伝わる許可集合が Data.RequestedOperation の値を映すため、AllowedOperations だけでは宛先が移動を選べない。種別を一つに絞らず集合で掲げることで、種別の決定は宛先に委ねる。エクスプローラーへ落とせば、同じドライブは移動・別ドライブは複製というエクスプローラー自身の流儀で扱われる。
		args.AllowedOperations = DataPackageOperation.Copy | DataPackageOperation.Move;
		args.Data.RequestedOperation = DataPackageOperation.Copy | DataPackageOperation.Move;

		// DragStarting は同期イベントで await できないため、実際の IStorageItem への解決は遅延プロバイダへ委ねる。
		args.Data.SetDataProvider(StandardDataFormats.StorageItems, async request =>
		{
			var deferral = request.GetDeferral();

			try
			{
				var items = new List<IStorageItem>();

				foreach (var (fullPath, isDirectory) in entries)
				{
					try
					{
						if (isDirectory)
						{
							items.Add(await StorageFolder.GetFolderFromPathAsync(fullPath));
						}
						else
						{
							items.Add(await StorageFile.GetFileFromPathAsync(fullPath));
						}
					}
					catch (Exception)
					{
						// ドラッグ開始後に削除されたなど、取得できなくなった項目は読み飛ばして残りの項目で続行する。
					}
				}

				// 形式を広告した以上、空でも必ずデータを供給する。供給しないままだとドロップ先が要求時に待ちぼうけになる。
				request.SetData(items);
			}
			finally
			{
				deferral.Complete();
			}
		});
	}




	/// <summary>
	/// ファイル一覧の上をドラッグが通るときの受け入れ判定。受け入れられるのはフォルダー項目の真上だけで、そのときはドロップの種別(移動・複製)と宛先フォルダー名の説明をドラッグの見た目へ示す。ファイル項目・行間・空欄の上と、物を置けないごみ箱の表示中は受け入れない。
	/// </summary>
	private void FilesView_DragOver(object sender, Microsoft.UI.Xaml.DragEventArgs e)
	{
		e.AcceptedOperation = DataPackageOperation.None;
		e.Handled = true;

		if (ViewModel.IsRecycleBin || !e.DataView.Contains(StandardDataFormats.StorageItems))
		{
			return;
		}

		if (FindDropTargetFolder(e.GetPosition(FilesView)) is not FileSystemEntry target)
		{
			return;
		}

		// このウィンドウ発のドラッグでは持ち出し中の項目が判っているため、自分自身や持ち出し中のフォルダーの中への成り立たないドロップをこの時点で弾き、禁止のカーソルで示す。他所発のドラッグは中身を同期的には読めないため、ドロップ時に改めて確かめる。
		if (itemDragInFlight && IsInvalidDropDestination(GetItemDragPaths(), target.FullPath))
		{
			return;
		}

		// 望みの種別が送り出し側の許可に無ければもう一方へ倒し、どちらも許されていなければ受け入れない。許可の外の種別を受け入れると None 扱いになり、見た目の説明と実動作が食い違うため、必ず許可の中から選ぶ。
		var move = ShouldMoveOnDrop(e.Modifiers);
		var operation = PickAllowedOperation(move, e.AllowedOperations);
		if (operation == DataPackageOperation.None)
		{
			return;
		}

		e.AcceptedOperation = operation;
		e.DragUIOverride.Caption = string.Format(Loc.Get(operation == DataPackageOperation.Move ? "DragDropMoveToFolder" : "DragDropCopyToFolder"), target.Name);
	}




	/// <summary>
	/// フォルダー項目へのドロップを受けて、持ち込まれた項目をそのフォルダーへ移動または複製する。実体の操作はシェルに委ねられ、進捗の表示と衝突時の確認もシェルが受け持つ。操作のあとは現在地が読み直され、移動で現在地から出た項目は一覧から外れる。
	/// </summary>
	private async void FilesView_Drop(object sender, Microsoft.UI.Xaml.DragEventArgs e)
	{
		if (ViewModel.IsRecycleBin || FindDropTargetFolder(e.GetPosition(FilesView)) is not FileSystemEntry target)
		{
			return;
		}

		e.Handled = true;
		var move = e.AcceptedOperation.HasFlag(DataPackageOperation.Move);

		// このウィンドウ発のドラッグは、持ち出し中の項目のパスをそのまま使う。他所(エクスプローラーや別ウィンドウ)発のドラッグは StorageItems から取り出すが、その解決は非同期のため、済むまでドロップの完了を遅らせる。
		List<string> paths;
		if (itemDragInFlight)
		{
			paths = GetItemDragPaths();
		}
		else
		{
			var deferral = e.GetDeferral();
			try
			{
				paths = await GetDroppedPathsAsync(e.DataView);
			}
			finally
			{
				deferral.Complete();
			}
		}

		// 既に宛先フォルダーの直下にある項目は、移動しても居場所が変わらないため外す。
		if (move)
		{
			paths = paths.Where(path => !IsAlreadyInFolder(path, target.FullPath)).ToList();
		}

		if (paths.Count == 0 || IsInvalidDropDestination(paths, target.FullPath))
		{
			return;
		}

		// 実体の操作はモーダルな進捗表示を伴い、ドロップイベントの中で回すとドラッグ元がドロップの完了を待ったまま塞がるため、イベントを抜けてから行う。
		DispatcherQueue.TryEnqueue(async () => await ViewModel.DropIntoFolderAsync(paths, target.FullPath, move));
	}




	/// <summary>
	/// 指定の位置にあるドロップ先になれるフォルダー項目を探す。ドラッグイベントの発生源は AllowDrop を持つファイル一覧そのものになり、ポインタ直下の項目を指さないため、実体化済みの項目コンテナを位置で当たり判定する。画面に見えているドロップ先は必ず実体化されている。
	/// </summary>
	/// <param name="position">ファイル一覧基準のポインタ位置。</param>
	/// <returns>ドロップ先のフォルダー項目。ファイル項目・行間・空欄の上ならば null。</returns>
	private FileSystemEntry? FindDropTargetFolder(Windows.Foundation.Point position)
	{
		if (FilesView.ItemsPanelRoot is not Panel panel)
		{
			return null;
		}

		foreach (var child in panel.Children)
		{
			if (child is SelectorItem { Content: FileSystemEntry entry } item)
			{
				var bounds = item.TransformToVisual(FilesView).TransformBounds(new Windows.Foundation.Rect(0, 0, item.ActualWidth, item.ActualHeight));
				if (bounds.Contains(position))
				{
					return entry.IsDirectory ? entry : null;
				}
			}
		}

		return null;
	}




	/// <summary>
	/// 望みの種別を、送り出し側が許した種別の集合の中から選ぶ。望みが許されていなければもう一方へ倒し、移動も複製も許されていなければ <see cref="DataPackageOperation.None"/> を返す。許可の情報を持たない(集合が空の)ドラッグは絞り込みようが無いため、望みの種別をそのまま返す。
	/// </summary>
	/// <param name="preferMove">移動を望むなら true、複製を望むなら false。</param>
	/// <param name="allowed">送り出し側が許した種別の集合。</param>
	/// <returns>受け入れる種別。</returns>
	private static DataPackageOperation PickAllowedOperation(bool preferMove, DataPackageOperation allowed)
	{
		if (allowed == DataPackageOperation.None)
		{
			return preferMove ? DataPackageOperation.Move : DataPackageOperation.Copy;
		}

		var canMove = allowed.HasFlag(DataPackageOperation.Move);
		var canCopy = allowed.HasFlag(DataPackageOperation.Copy);

		if (preferMove ? canMove : canCopy)
		{
			return preferMove ? DataPackageOperation.Move : DataPackageOperation.Copy;
		}

		if (canMove)
		{
			return DataPackageOperation.Move;
		}

		if (canCopy)
		{
			return DataPackageOperation.Copy;
		}

		return DataPackageOperation.None;
	}




	/// <summary>
	/// ドロップを移動として受けるか複製として受けるかを決める。Ctrl は複製、Shift は移動を強いる。修飾キーが無いときは、同じフォルダー内での整理が主となるこのウィンドウ発のドラッグは移動、持ち込み元の判らない他所発のドラッグは元を失わない安全側の複製とする。
	/// </summary>
	/// <param name="modifiers">ドラッグ中の修飾キーの状態。</param>
	/// <returns>移動として受けるなら true。</returns>
	private bool ShouldMoveOnDrop(DragDropModifiers modifiers)
	{
		if (modifiers.HasFlag(DragDropModifiers.Control))
		{
			return false;
		}

		if (modifiers.HasFlag(DragDropModifiers.Shift))
		{
			return true;
		}

		return itemDragInFlight;
	}




	/// <summary>
	/// ドロップ先のフォルダーが、ドラッグ中の項目そのもの、またはドラッグ中のフォルダーの中かどうかを返す。そうした宛先への移動・複製は自分自身を自分の中へ入れることになり成り立たないため、受け入れの判定に用いる。パスの比較は末尾の区切り記号の有無と大文字小文字の違いを無視する。
	/// </summary>
	/// <param name="sourcePaths">ドラッグ中の項目のフルパスの一覧。</param>
	/// <param name="destinationFolder">ドロップ先フォルダーのフルパス。</param>
	/// <returns>成り立たない宛先なら true。</returns>
	private static bool IsInvalidDropDestination(IReadOnlyList<string> sourcePaths, string destinationFolder)
	{
		var destination = TrimPathSeparators(destinationFolder);
		foreach (var source in sourcePaths)
		{
			var trimmed = TrimPathSeparators(source);
			if (destination.Equals(trimmed, StringComparison.OrdinalIgnoreCase)
				|| destination.StartsWith(trimmed + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}

		return false;
	}




	/// <summary>
	/// 項目が指定のフォルダーの直下に既にあるかどうかを返す。パスの比較は末尾の区切り記号の有無と大文字小文字の違いを無視する。
	/// </summary>
	/// <param name="path">項目のフルパス。</param>
	/// <param name="folder">フォルダーのフルパス。</param>
	/// <returns>直下にあれば true。</returns>
	private static bool IsAlreadyInFolder(string path, string folder)
	{
		var parent = Path.GetDirectoryName(TrimPathSeparators(path));
		return parent is not null && string.Equals(TrimPathSeparators(parent), TrimPathSeparators(folder), StringComparison.OrdinalIgnoreCase);
	}




	/// <summary>
	/// パスの末尾のディレクトリ区切り記号を取り除く。区切り記号の有無だけが違うパスどうしを同じものとして比べるために用いる。
	/// </summary>
	/// <param name="path">対象のパス。</param>
	/// <returns>末尾の区切り記号を取り除いたパス。</returns>
	private static string TrimPathSeparators(string path)
	{
		return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
	}




	/// <summary>
	/// 進行中の項目ドラッグで持ち出している項目のフルパスの一覧を返す。
	/// </summary>
	/// <returns>持ち出している項目のフルパスの一覧。</returns>
	private List<string> GetItemDragPaths()
	{
		return itemDragEntries.Select(entry => entry.FullPath).ToList();
	}




	/// <summary>
	/// ドロップで持ち込まれた StorageItems から、実体のパスを取り出す。パスを持たない仮想項目(圧縮フォルダーの中身など)はファイルシステム上の操作の対象にできないため読み飛ばす。
	/// </summary>
	/// <param name="view">ドロップの内容。</param>
	/// <returns>取り出したフルパスの一覧。取り出せなければ空。</returns>
	private static async Task<List<string>> GetDroppedPathsAsync(DataPackageView view)
	{
		var paths = new List<string>();

		try
		{
			foreach (var item in await view.GetStorageItemsAsync())
			{
				if (!string.IsNullOrEmpty(item.Path))
				{
					paths.Add(item.Path);
				}
			}
		}
		catch (Exception)
		{
			// 供給側の都合で中身を取り出せなかったドロップは、受け取れる物が無かったものとして扱う。
		}

		return paths;
	}




	/// <summary>
	/// ファイル名検索ボックスへの入力を受けて、検索語を ViewModel へ渡してファイル一覧を絞り込む。プログラムからの検索語の書き換え(フォルダー移動時の消去など)は Text の一方向束縛が反映するため、ここでは利用者の入力(<see cref="AutoSuggestionBoxTextChangeReason.UserInput"/>)だけを拾い、束縛からの反映との二重処理を避ける。
	/// </summary>
	private void FileSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
	{
		if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
		{
			ViewModel.FileSearchQuery = sender.Text;
		}
	}




	/// <summary>
	/// ファイル名検索ボックスで Enter または検索アイコンが押されたとき、現在の検索語での検索を現在地のサブフォルダーへ広げる。
	/// </summary>
	private async void FileSearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
	{
		await ViewModel.SearchSubfoldersAsync();
	}




	/// <summary>
	/// ファイル一覧の末尾の案内が押されたとき、現在の検索語での検索を現在地のサブフォルダーへ広げる。
	/// </summary>
	private async void SubfolderSearch_Click(object sender, RoutedEventArgs e)
	{
		await ViewModel.SearchSubfoldersAsync();
	}




	/// <summary>
	/// 検索ボックスに焦点があるとき Esc が押されたら、検索語を消去して絞り込みを解く。AutoSuggestBox は Esc の処理中に、消したはずの直前の入力を内部の編集欄へ復元してしまい、これは Handled を立てても止まらない。そこで、その復元が済んだ後に確実に空へ戻すため、消去を次のフレームへ送る。編集欄はテンプレート内の TextBox のため直に取り出して空にし、あわせて検索ボックスの文字と検索語も空へ戻す。
	/// </summary>
	private void FileSearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
	{
		if (e.Key != Windows.System.VirtualKey.Escape)
		{
			return;
		}

		e.Handled = true;

		DispatcherQueue.TryEnqueue(() =>
		{
			if (FindDescendant<TextBox>(FileSearchBox) is TextBox box)
			{
				box.Text = string.Empty;
			}

			FileSearchBox.Text = string.Empty;
			ViewModel.FileSearchQuery = string.Empty;
		});
	}




	/// <summary>
	/// Ctrl+F が押されたとき、ファイル名検索ボックスへフォーカスを移す。ファイル一覧が見えているときにだけ働く。コミットログだけを見ているときは検索ボックスが畳まれてフォーカスを受けられないため、何もせずキー入力もそのまま通す。フォーカスのあとは既存の検索語を全選択し、続けて打ち直せるようにする。
	/// </summary>
	private void FileSearchAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
	{
		if (ViewModel.ActiveView == ClientView.Log)
		{
			return;
		}

		args.Handled = true;
		FileSearchBox.Focus(FocusState.Programmatic);

		// 編集欄は AutoSuggestBox のテンプレート内の TextBox のため、フォーカス後に取り出して既存の検索語を全選択する。
		if (FindDescendant<TextBox>(FileSearchBox) is TextBox box)
		{
			box.SelectAll();
		}
	}




	/// <summary>
	/// Ctrl+B が押されたとき、サイドバーの表示・非表示を切り替えるよう ViewModel に通知する。実際の列の出し入れは、ViewModel の IsSidebarVisible の変化を ViewModel_PropertyChanged が拾って ApplySidebarVisibility で行う。
	/// </summary>
	private void ToggleSidebarAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
	{
		args.Handled = true;
		ViewModel.ToggleSidebar();
	}




	/// <summary>
	/// コミットログの選択が変わったとき、選んだ項目(コミットまたは WIP 行)の変更ファイルを右の一覧へ表示するよう ViewModel に依頼する。差分の読み込みは ViewModel 側でバックグラウンドへ逃がされるため、ここでは待機するだけで UI スレッドを塞がない。末尾の行は示す差分を持たないため選択させず、直前の選択へ戻して右の一覧を保つ。
	/// </summary>
	private async void CommitsView_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		// 末尾の行の余白を押すなどして選ばれてしまったときは、選択を直前の項目へ差し戻す。この差し戻しがこのハンドラーを呼び戻し、戻した項目の差分をあらためて表示する。
		if (CommitsView.SelectedItem is CommitLogFooter)
		{
			CommitsView.SelectedItem = e.RemovedItems.Count > 0 ? e.RemovedItems[0] : null;
			return;
		}

		await ViewModel.ShowChangesForAsync(CommitsView.SelectedItem as ICommitLogItem);
	}




	/// <summary>
	/// コミットログ末尾の行の追加読み込みのボタンが押されたとき、さらに古いコミットの読み足しを ViewModel に依頼する。読み込みは ViewModel 側でバックグラウンドへ逃がされるため、ここでは待機するだけで UI スレッドを塞がない。
	/// </summary>
	private async void LoadMoreCommits_Click(object sender, RoutedEventArgs e)
	{
		await ViewModel.LoadMoreCommitsAsync();
	}




	/// <summary>
	/// 変更ファイルの行が右クリック(またはメニューキー・長押し)されたとき、コンテキストメニューを出す。作業ツリーを表示中で選択に該当する操作があるときはステージ・ステージ解除を並べ、その下に右クリックした行の差分を外部の比較アプリで開く項目を常に並べ、さらにその下へファイルそのものへの操作(開く・エクスプローラーで開く・パスとファイル名のコピー)を並べる。右クリックした行が選択に含まれていなければ、その行だけの選択に切り替えてから対象を決める。ステージ系のコマンドは選択のうち該当する側の項目にだけ働くため、文言にはその側の選択件数を示す。
	/// </summary>
	private void DiffFileRow_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
	{
		if (sender is not FrameworkElement element || element.DataContext is not DiffFileEntry target)
		{
			return;
		}

		// 右クリックした行が今の選択に無ければ、その行だけを選び直す。既に選択中の行を右クリックしたときは複数選択を保つ。
		if (!ChangesView.SelectedItems.Contains(target))
		{
			ChangesView.SelectedItem = target;
		}

		var entries = ChangesView.SelectedItems.OfType<DiffFileEntry>().ToList();

		var flyout = new MenuFlyout();
		if (ViewModel.CanStage(entries))
		{
			int count = entries.Count(entry => entry.Side == WorkingTreeSide.Unstaged);
			var stage = new MenuFlyoutItem { Text = string.Format(Loc.Get("MenuStageCount"), count), Icon = new FontIcon { Glyph = ((char)0xE710).ToString() } };
			stage.Click += async (_, _) => await ViewModel.StageAsync(entries);
			flyout.Items.Add(stage);
		}

		if (ViewModel.CanUnstage(entries))
		{
			int count = entries.Count(entry => entry.Side == WorkingTreeSide.Staged);
			var unstage = new MenuFlyoutItem { Text = string.Format(Loc.Get("MenuUnstageCount"), count), Icon = new FontIcon { Glyph = ((char)0xE738).ToString() } };
			unstage.Click += async (_, _) => await ViewModel.UnstageAsync(entries);
			flyout.Items.Add(unstage);
		}

		// 差分の表示は右クリックした行 1 件が対象。ステージ系の項目と混ざらないよう区切りを挟む。
		if (flyout.Items.Count > 0)
		{
			flyout.Items.Add(new MenuFlyoutSeparator());
		}

		var diffMenu = new MenuFlyoutSubItem { Text = Loc.Get("MenuShowDiff"), Icon = new FontIcon { Glyph = ((char)0xE8A7).ToString() } };
		foreach (var tool in externalApps.DiffTools)
		{
			var item = new MenuFlyoutItem
			{
				Text = tool.IsInstalled ? tool.DisplayName : string.Format(Loc.Get("AppNotInstalled"), tool.DisplayName),
				IsEnabled = tool.IsInstalled,
			};

			item.Click += async (_, _) => await ShowDiffInExternalAppAsync(tool, target);
			ApplyExternalAppIcon(item, tool);
			diffMenu.Items.Add(item);
		}

		flyout.Items.Add(diffMenu);

		// ファイルそのものへの操作。文言はファイル一覧の右クリックメニューと同じリソースを引いて揃える。「開く」「エクスプローラーで開く」は右クリックした行 1 件が対象で、削除済みなどでディスクに実体が無い行では押せなくする。パスとファイル名のコピーは実体が無くても意味を持つため常に押せ、選択中の全項目を改行区切りでコピーする。
		flyout.Items.Add(new MenuFlyoutSeparator());

		var fullPath = ViewModel.GetWorkingTreeFullPath(target);
		bool fileExists = fullPath is not null && File.Exists(fullPath);

		var open = new MenuFlyoutItem { Text = Loc.Get("MenuOpenBar/Label"), Icon = new FontIcon { Glyph = ((char)0xE8E5).ToString() }, IsEnabled = fileExists };
		open.Click += (_, _) => OpenWithDefaultApp(fullPath!);
		if (fileExists)
		{
			// ファイル一覧の「開く」と同じく、開く相手の既定のアプリのアイコンとアプリ名のツールチップを掲げる。
			ApplyDefaultApp(open, fullPath!);
		}

		flyout.Items.Add(open);

		var reveal = new MenuFlyoutItem { Text = Loc.Get("MenuOpenInExplorerBar/Label"), Icon = new FontIcon { Glyph = ((char)0xE838).ToString() }, IsEnabled = fileExists };
		reveal.Click += (_, _) => RevealInExplorer(fullPath!);
		ApplyAppIcon(reveal, ExplorerIconReference);
		flyout.Items.Add(reveal);

		var copyPath = new MenuFlyoutItem { Text = Loc.Get("MenuCopyPathBar/Label"), Icon = new FontIcon { Glyph = ((char)0xE8C8).ToString() } };
		copyPath.Click += (_, _) => CopyPath(string.Join(Environment.NewLine, entries.Select(entry => ViewModel.GetWorkingTreeFullPath(entry)).OfType<string>()));
		flyout.Items.Add(copyPath);

		var copyName = new MenuFlyoutItem { Text = Loc.Get("MenuCopyFileNameBar/Label"), Icon = new FontIcon { Glyph = ((char)0xE8C8).ToString() } };
		copyName.Click += (_, _) => CopyPath(string.Join(Environment.NewLine, entries.Select(entry => Path.GetFileName(entry.Path))));
		flyout.Items.Add(copyName);

		args.Handled = true;
		var options = new FlyoutShowOptions();
		if (args.TryGetPosition(element, out var position))
		{
			options.Position = position;
		}

		flyout.ShowAt(element, options);
	}




	/// <summary>
	/// 変更ファイル一覧のグループ見出しの一括ボタンで、そのグループのファイルをまとめてステージ・ステージ解除する。操作はグループがどちらの側かに応じて選ぶ。対象は選択の有無で決まり、このグループ側の項目が選択されていればその選択分だけ、選択が無ければグループ内の全ファイルを操作する。ボタンの文言もこの規則に合わせて変わる。
	/// </summary>
	private async void BulkStage_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is not DiffFileGroup group)
		{
			return;
		}

		var selected = ChangesView.SelectedItems.OfType<DiffFileEntry>().Where(entry => entry.Side == group.Side).ToList();
		IEnumerable<DiffFileEntry> targets = selected.Count > 0 ? selected : group;

		if (group.Side == WorkingTreeSide.Staged)
		{
			await ViewModel.UnstageAsync(targets);
		}
		else
		{
			await ViewModel.StageAsync(targets);
		}
	}




	/// <summary>
	/// 変更ファイル一覧の選択が変わったとき、選択中の項目を ViewModel へ伝える。グループ見出しの一括ボタンは、これを受けて対象と文言をグループ全体から選択分へ切り替える。
	/// </summary>
	private void ChangesView_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		ViewModel.UpdateChangeSelection(ChangesView.SelectedItems.OfType<DiffFileEntry>());
	}










	/// <summary>
	/// 上流の取り込みボタンが押されたとき、現在のブランチへ上流を取り込むよう ViewModel に依頼する。取り込めるかどうかの判断は ViewModel の MergeUpstreamAsync 側に委ねる。git の書き込みは ViewModel 側でバックグラウンドへ逃がされるため、ここでは待機するだけで UI スレッドを塞がない。
	/// </summary>
	private async void MergeUpstream_Click(object sender, RoutedEventArgs e)
	{
		await ViewModel.MergeUpstreamAsync();
	}




	/// <summary>
	/// コミットボタンが押されたとき、コミット欄のメッセージで索引に載せた変更をコミットするよう ViewModel に依頼する。コミットの書き込みは ViewModel 側でバックグラウンドへ逃がされるため、ここでは待機するだけで UI スレッドを塞がない。
	/// </summary>
	private async void Commit_Click(object sender, RoutedEventArgs e)
	{
		await ViewModel.CommitAsync();
	}










	/// <summary>
	/// コミット欄で Ctrl+Enter が押されたとき、コミットを実行する。コミットできる状態かどうかの判断は ViewModel の CommitAsync 側に委ねるため、ここでは無条件に依頼する。
	/// </summary>
	private async void CommitAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
	{
		args.Handled = true;
		await ViewModel.CommitAsync();
	}










	/// <summary>
	/// 指定パス(ルートから現在地までのノード列)に沿って 1 階層ずつツリーを展開しながら下り、末端を選択してビューへスクロール表示する。各階層はコンテナの実体化を待って処理し、仮想化で画面外にある階層は内部 ScrollViewer を下へ送って手繰り寄せる。展開・実体化が複数フレームにまたがるため、1 階層ずつ次フレームへ送りながら進める。
	/// </summary>
	/// <param name="path">ルートから現在地までのノード列。</param>
	/// <param name="index">今処理している階層の位置。</param>
	/// <param name="retriesLeft">現在の階層で実体化を待てる残り回数。</param>
	private void ExpandAndReveal(IReadOnlyList<DirectoryNodeViewModel> path, int index = 0, int retriesLeft = 40)
	{
		if (index >= path.Count)
		{
			return;
		}

		var item = path[index];

		// この階層のコンテナが未実体化なら、仮想化で画面外にある。内部 ScrollViewer を下へ 1 画面ぶん送って実体化を促し、次フレームで再確認する。目的項目は直前に展開した親の下にあるため探索方向は下で一定。進行度は index で持つので、上位の祖先が画面外へスクロールして未実体化に戻っても支障しない。
		if (DirectoryTree.ContainerFromItem(item) is not FrameworkElement container)
		{
			if (retriesLeft <= 0)
			{
				return;
			}

			var scrollViewer = FindDescendant<ScrollViewer>(DirectoryTree);
			if (scrollViewer is not null && scrollViewer.VerticalOffset < scrollViewer.ScrollableHeight - 0.5)
			{
				double next = Math.Min(scrollViewer.VerticalOffset + scrollViewer.ViewportHeight, scrollViewer.ScrollableHeight);
				scrollViewer.ChangeView(null, next, null, true);
				DirectoryTree.UpdateLayout();
			}

			DirectoryTree.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => ExpandAndReveal(path, index, retriesLeft - 1));
			return;
		}

		if (index < path.Count - 1)
		{
			// 末端より上の階層: 先頭へ引き寄せて実体化を確実にしてから展開する。仮想化で画面外のままだと VM の IsExpanded が実際の展開へ伝わらないため、この可視化が要。子(次の階層)を実体化域へ入れるため先頭寄せにする。
			container.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.0 });
			DirectoryTree.UpdateLayout();
			item.IsExpanded = true;
			DirectoryTree.UpdateLayout();

			// 展開と実体化が落ち着くよう、次の階層は次フレームへ送る。
			DirectoryTree.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => ExpandAndReveal(path, index + 1, 40));
		}
		else
		{
			// 末端の階層: 選択してスクロール表示する。同値の再設定は選択変更のガードで無視されるため、null を挟んで確実に選択し直す。
			DirectoryTree.SelectedItem = null;
			DirectoryTree.SelectedItem = item;
			container.StartBringIntoView();
		}
	}










	/// <summary>
	/// ビジュアルツリーを辿り、指定した型の最初の子孫要素を返す。テンプレート内部の TreeViewList や ScrollViewer を取得するために用いる。見つからなければ null。
	/// </summary>
	/// <typeparam name="T">探す子孫の型。</typeparam>
	/// <param name="root">探索の起点となる要素。</param>
	/// <returns>最初に見つかった子孫。存在しなければ null。</returns>
	private static T? FindDescendant<T>(DependencyObject root) where T : class
	{
		int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root);
		for (int i = 0; i < count; i++)
		{
			var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
			if (child is T typed)
			{
				return typed;
			}

			if (FindDescendant<T>(child) is { } found)
			{
				return found;
			}
		}

		return null;
	}




	/// <summary>
	/// ビジュアルツリーを親へ辿り、指定した型のデータコンテキストを持つ最初の要素のそれを返す。行のテンプレートに埋め込んだ小片から、それを載せている行の項目を引くために用いる。起点自身のデータコンテキストも対象に含む。見つからなければ null。
	/// </summary>
	/// <typeparam name="T">探すデータコンテキストの型。</typeparam>
	/// <param name="start">探索の起点となる要素。</param>
	/// <returns>最初に見つかったデータコンテキスト。存在しなければ null。</returns>
	private static T? FindAncestorDataContext<T>(DependencyObject start) where T : class
	{
		for (var node = start; node is not null; node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node))
		{
			if (node is FrameworkElement { DataContext: T context })
			{
				return context;
			}
		}

		return null;
	}




	/// <summary>
	/// 指定した要素の子孫から、指定した名前の要素を深さ優先で探す。コントロールのテンプレート内部の部品を名前で取り出すために用いる。
	/// </summary>
	/// <param name="root">探索の起点となる要素。</param>
	/// <param name="name">探す要素の名前。</param>
	/// <returns>最初に見つかった要素。存在しなければ null。</returns>
	private static FrameworkElement? FindDescendantByName(DependencyObject root, string name)
	{
		int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root);
		for (int i = 0; i < count; i++)
		{
			var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
			if (child is FrameworkElement element && element.Name == name)
			{
				return element;
			}

			if (FindDescendantByName(child, name) is { } found)
			{
				return found;
			}
		}

		return null;
	}




	/// <summary>
	/// リストの縦スクロールバーが予約する幅ぶんだけ、列見出しの右余白を広げてリストと列位置を揃える。見出しはリストのスクロール領域の外にあるため、スクロールバーが幅を予約するとリスト側だけが痩せ、固定幅の列が見出しに対して左へずれる。これを打ち消すため、リスト内部の <see cref="ScrollViewer"/> の外幅と表示域幅の差(=予約幅)を見出しの右余白へ加える。スクロールバーがオーバーレイ表示で幅を予約しないときは差が 0 となり、余白は元のままになる。
	/// </summary>
	/// <param name="list">見出しに列位置を合わせるリスト。</param>
	/// <param name="header">右余白を調整する列見出しの入れ物。</param>
	/// <param name="basePadding">スクロールバーの予約が無いときの見出しの余白。右余白はこれを基点に予約幅を足す。</param>
	private void HookHeaderScrollbarGutter(ListView list, Grid header, Thickness basePadding)
	{
		void OnLoaded(object sender, RoutedEventArgs e)
		{
			// スクロール領域は一度掴めれば足りるため、実体化後は購読を解く。
			list.Loaded -= OnLoaded;

			if (FindDescendant<ScrollViewer>(list) is not ScrollViewer scrollViewer)
			{
				return;
			}

			void SyncGutter()
			{
				// 外幅と表示域幅の差が、縦スクロールバーが予約している幅。オーバーレイ表示では 0 になる。
				var gutter = Math.Max(0.0, scrollViewer.ActualWidth - scrollViewer.ViewportWidth);
				var right = basePadding.Right + gutter;

				// 余白の設定が新たなレイアウトを呼び、それがこの同期を再び呼ぶ。値が実質同じときは書き換えず、再帰的なレイアウトの往復を止める。
				if (Math.Abs(header.Padding.Right - right) > 0.5)
				{
					header.Padding = new Thickness(basePadding.Left, basePadding.Top, right, basePadding.Bottom);
				}
			}

			// 項目数の増減でスクロールバーの有無が変わると表示域幅だけが変わり、外幅は変わらない。レイアウト更新を契機に同期して、そうした表示域幅だけの変化にも追随する。
			scrollViewer.LayoutUpdated += (_, _) => SyncGutter();
			SyncGutter();
		}

		list.Loaded += OnLoaded;
	}










	/// <summary>
	/// アドレスバーからパスへの移動が要求されたとき、その移動を ViewModel に委ねる。コミットログの読み込みは ViewModel 側でバックグラウンドへ逃がされるため、ここでは待機するだけで UI スレッドを塞がない。
	/// </summary>
	private async void AddressBar_NavigationRequested(object sender, string path)
	{
		await NavigateWithFeedbackAsync(path);
	}




	/// <summary>
	/// アドレスバーから現在地を新しいウィンドウで開くことが要求されたとき、その要求を受けて新しいウィンドウを開く。
	/// </summary>
	private void AddressBar_NewWindowRequested(object sender, string path)
	{
		OpenInNewWindow(path);
	}










	/// <summary>
	/// アドレスバー左の戻るボタンの本体が押されたとき、直前にいたフォルダーへ戻る移動を ViewModel に委ねる。
	/// </summary>
	private async void NavigateBack_Click(SplitButton sender, SplitButtonClickEventArgs args)
	{
		await GoBackWithFeedbackAsync();
	}










	/// <summary>
	/// 戻るボタンのドロップダウンが開かれるとき、今戻れる足取りを項目として並べ直す。足取りは移動のたびに変わるため、開くたびに組み立て直す。
	/// </summary>
	private void BackHistoryFlyout_Opening(object sender, object e)
	{
		PopulateHistoryFlyout(BackHistoryFlyout, ViewModel.GetBackEntries(), steps => GoBackWithFeedbackAsync(steps));
	}










	/// <summary>
	/// 進むボタンのドロップダウンが開かれるとき、今進める足取りを項目として並べ直す。
	/// </summary>
	private void ForwardHistoryFlyout_Opening(object sender, object e)
	{
		PopulateHistoryFlyout(ForwardHistoryFlyout, ViewModel.GetForwardEntries(), steps => GoForwardWithFeedbackAsync(steps));
	}










	/// <summary>
	/// アドレスバー左の上へボタンの本体が押されたとき、親フォルダーへの移動を ViewModel に委ねる。
	/// </summary>
	private async void NavigateUp_Click(SplitButton sender, SplitButtonClickEventArgs args)
	{
		await GoUpWithFeedbackAsync();
	}










	/// <summary>
	/// ドロップダウンの無い上へボタンが押されたとき、親フォルダーへの移動を ViewModel に委ねる。
	/// </summary>
	private async void NavigateUpPlain_Click(object sender, RoutedEventArgs e)
	{
		await GoUpWithFeedbackAsync();
	}










	/// <summary>
	/// 上へボタンのドロップダウンが開かれるとき、現在地からルートまでの上位フォルダーを項目として並べ直す。並びは現在地の移動で変わるため、開くたびに組み立て直す。
	/// </summary>
	private void UpAncestorsFlyout_Opening(object sender, object e)
	{
		PopulateHistoryFlyout(UpAncestorsFlyout, ViewModel.GetAncestorEntries(), steps => GoUpWithFeedbackAsync(steps));
	}










	/// <summary>
	/// 戻る・進むの足取りや上位フォルダーの一覧をドロップダウンの項目として並べる。項目は現在地に近い順に並び、選ぶとその位置まで一気に辿る。一覧の添字に 1 を足した値が辿る段数になるため、それを移動処理へ渡す。git リポジトリの根である項目には、一覧のどこがリポジトリかを見て取れるよう印のアイコンを添える。
	/// </summary>
	/// <param name="flyout">項目を並べる先のドロップダウン。</param>
	/// <param name="entries">並べるフォルダーの一覧。現在地に近い順。</param>
	/// <param name="navigate">選ばれた項目まで辿る移動処理。段数を受け取る。</param>
	private void PopulateHistoryFlyout(MenuFlyout flyout, IReadOnlyList<HistoryItem> entries, Func<int, Task> navigate)
	{
		flyout.Items.Clear();

		for (int i = 0; i < entries.Count; i++)
		{
			int steps = i + 1;
			var entry = entries[i];
			var item = new MenuFlyoutItem { Text = entry.Name };

			// リポジトリの根の印には、パンくずと同じ枝形を PathIcon で添える。サブモジュールの根は、パンくずの枠付きの印が Border と Path の合成で単一の PathIcon では描けず意匠が未定のため、仮と一目でわかる顔のグリフ(Emoji2)を置いている。
			var rootKind = ViewModel.GetRepositoryRootKind(entry.FullPath);
			if (rootKind == RepositoryRootKind.Submodule)
			{
				item.Icon = new FontIcon { Glyph = ((char)0xE76E).ToString() };
			}
			else if (rootKind != RepositoryRootKind.None)
			{
				item.Icon = (IconElement)((DataTemplate)Resources["NavMenuRepositoryMarkTemplate"]).LoadContent();
			}

			// 同名のフォルダーが並んだときに見分けられるよう、フルパスをツールチップで補う。
			ToolTipService.SetToolTip(item, entry.FullPath);
			item.Click += async (_, _) => await navigate(steps);
			flyout.Items.Add(item);
		}
	}










	/// <summary>
	/// Alt+← が押されたとき、直前にいたフォルダーへ戻る。辿れる先が無ければ ViewModel 側で何も起きない。
	/// </summary>
	private async void NavigateBackAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
	{
		args.Handled = true;
		await GoBackWithFeedbackAsync();
	}










	/// <summary>
	/// Alt+→ が押されたとき、戻る操作で離れたフォルダーへ進み直す。辿れる先が無ければ ViewModel 側で何も起きない。
	/// </summary>
	private async void NavigateForwardAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
	{
		args.Handled = true;
		await GoForwardWithFeedbackAsync();
	}










	/// <summary>
	/// Alt+↑ が押されたとき、親フォルダーへ移る。ドライブのルートなど親が無ければ ViewModel 側で何も起きない。
	/// </summary>
	private async void NavigateUpAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
	{
		args.Handled = true;
		await GoUpWithFeedbackAsync();
	}










	/// <summary>
	/// マウスの第 4・第 5 ボタン(サイドボタン)が押されたとき、戻る・進むの移動を行う。ブラウザーやエクスプローラーと同じ割り当てとする。ページ全体で handledEventsToo を有効にして結線するため、一覧などの子コントロールが押下を処理済みにしていても拾える。
	/// </summary>
	private async void OnPagePointerPressed(object sender, PointerRoutedEventArgs e)
	{
		if (e.Pointer.PointerDeviceType != Microsoft.UI.Input.PointerDeviceType.Mouse)
		{
			return;
		}

		var properties = e.GetCurrentPoint(this).Properties;
		if (properties.IsXButton1Pressed)
		{
			e.Handled = true;
			await GoBackWithFeedbackAsync();
		}
		else if (properties.IsXButton2Pressed)
		{
			e.Handled = true;
			await GoForwardWithFeedbackAsync();
		}
	}










	/// <summary>
	/// アドレスバー左の進むボタンの本体が押されたとき、戻る操作で離れたフォルダーへ進み直す移動を ViewModel に委ねる。
	/// </summary>
	private async void NavigateForward_Click(SplitButton sender, SplitButtonClickEventArgs args)
	{
		await GoForwardWithFeedbackAsync();
	}




	/// <summary>
	/// ドロップダウンを添えない設定のときに出る進むボタンが押されたとき、戻る操作で離れたフォルダーへ進み直す移動を ViewModel に委ねる。ドロップダウン付きのボタンとは型が違うため、押下の受け口を別に持つ。
	/// </summary>
	private async void NavigateForwardPlain_Click(object sender, RoutedEventArgs e)
	{
		await GoForwardWithFeedbackAsync();
	}




	/// <summary>
	/// ツールバーのフォルダーツリーボタンが押されたとき、サイドバーをフォルダーツリーのペインへ切り替えるよう ViewModel に通知する。実際のペインの表示切替は、ViewModel の ActiveSidebarPane の変化を ViewModel_PropertyChanged が拾って ApplySidebarPane で行う。
	/// </summary>
	private void ToolBarTree_Click(object sender, RoutedEventArgs e)
	{
		ViewModel.SetActiveSidebarPane(SidebarPane.Tree);
	}




	/// <summary>
	/// ツールバーのお気に入りボタンが押されたとき、サイドバーをお気に入り一覧のペインへ切り替えるよう ViewModel に通知する。
	/// </summary>
	private void ToolBarFavorites_Click(object sender, RoutedEventArgs e)
	{
		ViewModel.SetActiveSidebarPane(SidebarPane.Favorites);
	}




	/// <summary>
	/// ツールバーの履歴ボタンが押されたとき、サイドバーを履歴一覧のペインへ切り替えるよう ViewModel に通知する。
	/// </summary>
	private void ToolBarHistory_Click(object sender, RoutedEventArgs e)
	{
		ViewModel.SetActiveSidebarPane(SidebarPane.History);
	}




	/// <summary>
	/// ツールバーの場所ボタンが押されたとき、サイドバーを場所一覧のペインへ切り替えるよう ViewModel に通知する。
	/// </summary>
	private void ToolBarPlaces_Click(object sender, RoutedEventArgs e)
	{
		ViewModel.SetActiveSidebarPane(SidebarPane.Places);
	}




	/// <summary>
	/// ツールバーの折り畳みトグルボタンが押されたとき、サイドバーの表示・非表示を切り替えるよう ViewModel に通知する。実際の列の出し入れは、ViewModel の IsSidebarVisible の変化を ViewModel_PropertyChanged が拾って ApplySidebarVisibility で行う。
	/// </summary>
	private void ToolBarSidebar_Click(object sender, RoutedEventArgs e)
	{
		ViewModel.ToggleSidebar();
	}




	/// <summary>
	/// ツールバーの設定ボタンが押されたとき、本体の上へ設定画面を重ねて表示する。出し入れはウィンドウが持つ Frame の遷移で行うため、ウィンドウへ委ねる。
	/// </summary>
	private void ToolBarSettings_Click(object sender, RoutedEventArgs e)
	{
		owner.OpenSettings();
	}




	/// <summary>
	/// サイドバーの表示を、指定したペインへ合わせる。フォルダーツリー・お気に入り・履歴・場所の各ペインの表示を切り替え、ツールバーの選択中インジケーターも追随させる。フォルダーツリーやお気に入りへ切り替えるときは、ペインが非表示のあいだに変わっていた現在地の項目を表示域まで手繰り寄せる。
	/// </summary>
	/// <param name="pane">表示するペイン。</param>
	private void ApplySidebarPane(SidebarPane pane)
	{
		TreePane.Visibility = pane == SidebarPane.Tree ? Visibility.Visible : Visibility.Collapsed;
		FavoritesPane.Visibility = pane == SidebarPane.Favorites ? Visibility.Visible : Visibility.Collapsed;
		HistoryPane.Visibility = pane == SidebarPane.History ? Visibility.Visible : Visibility.Collapsed;
		PlacesPane.Visibility = pane == SidebarPane.Places ? Visibility.Visible : Visibility.Collapsed;

		var indicator = pane switch
		{
			SidebarPane.Favorites => FavoritesIndicator,
			SidebarPane.History => HistoryIndicator,
			SidebarPane.Places => PlacesIndicator,
			_ => TreeIndicator,
		};
		ShowToolBarIndicator(indicator);

		// お気に入りや履歴からの移動など、ツリーが非表示のあいだに現在地が変わっていた場合、非表示のツリーはコンテナを実体化できず選択を追随できていない。表示へ戻したこの機会に現在地まで展開・選択し直す。レイアウトの反映を待つため次フレームへ送る。
		if (pane == SidebarPane.Tree && ViewModel.SelectedNodePath is { Count: > 0 } path)
		{
			DirectoryTree.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => ExpandAndReveal(path));
		}

		// お気に入りペインも同様に、隠れているあいだはスクロール表示を見送っている。表示へ戻したこの機会に現在地の項目を表示域まで手繰り寄せる。
		if (pane == SidebarPane.Favorites)
		{
			DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, RevealFavoriteSelection);
		}
	}




	/// <summary>
	/// サイドバー列の表示を、サイドバーの表示状態に合わせて出し入れする。表示するときは保存済みの幅(無ければ既定幅)を絶対幅として与えて縮み下限も戻し、区切りのつまみを出したうえで、ペインの表示とインジケーターを <see cref="ApplySidebarPane"/> で揃え直す。畳むときは幅も下限も 0 にして客領域に全幅を譲り、0 幅の列の縁を掴めないようつまみを隠し、開いているペインが無いことを示すためインジケーターも消す。
	/// </summary>
	private void ApplySidebarVisibility()
	{
		if (ViewModel.IsSidebarVisible)
		{
			var width = ViewModel.SidebarWidth is double saved && saved > 0 ? saved : DefaultSidebarWidth;
			SidebarColumn.MinWidth = SidebarMinWidth;
			SidebarColumn.Width = new GridLength(width, GridUnitType.Pixel);
			SidebarSplitter.Visibility = Visibility.Visible;

			// 畳んでいるあいだに現在地が変わっていてもツリーの選択を追随させられるよう、ペインの表示とインジケーターの揃え直しは通常の切替経路と同じ ApplySidebarPane に委ねる。
			ApplySidebarPane(ViewModel.ActiveSidebarPane);
		}
		else
		{
			SidebarColumn.MinWidth = 0;
			SidebarColumn.Width = new GridLength(0, GridUnitType.Pixel);
			SidebarSplitter.Visibility = Visibility.Collapsed;
			ShowToolBarIndicator(null);
		}
	}




	/// <summary>
	/// サイドバーと変更ファイル一覧ペインの幅を、保存済みの値で復元する。サイドバー列は保存幅があれば絶対幅で開き、無ければ XAML 既定の幅のままにする。変更ファイル一覧の列は表示状態に応じて幅を出し入れするため、その適用は <see cref="ApplyChangesPanelWidth"/> に委ねる。分割表示の配分は、そのビューへ切り替える <see cref="ApplySplitRows"/> が保存済みの値で復元する。あわせて、起動直後のレイアウトで走る寸法変化が復元値をそのまま保存し直すのを避けるため、直近保存値の控えを復元値で初期化しておく。
	/// </summary>
	private void RestorePaneWidths()
	{
		if (ViewModel.SidebarWidth is double sidebarWidth && sidebarWidth > 0)
		{
			SidebarColumn.Width = new GridLength(sidebarWidth, GridUnitType.Pixel);
		}

		ApplyChangesPanelWidth();

		lastSavedSidebarWidth = ViewModel.SidebarWidth ?? -1;
		lastSavedChangesWidth = ViewModel.ChangesPanelWidth ?? -1;
		lastSavedSplitRatio = ViewModel.SplitLogRatio ?? -1;
	}




	/// <summary>
	/// 変更ファイル一覧ペインの列の幅を、その表示状態に合わせて出し入れする。一覧を出しているときは保存済みの幅(無ければ既定幅)を絶対幅として与え、縮み下限も課す。一覧を畳んでいるときは幅も下限も 0 にして、コミット一覧が全幅を使えるようにする。
	/// </summary>
	private void ApplyChangesPanelWidth()
	{
		if (ViewModel.HasSelectedChanges)
		{
			var width = ViewModel.ChangesPanelWidth is double saved && saved > 0 ? saved : DefaultChangesPanelWidth;
			ChangesColumn.MinWidth = ChangesPanelMinWidth;
			ChangesColumn.Width = new GridLength(width, GridUnitType.Pixel);
		}
		else
		{
			ChangesColumn.MinWidth = 0;
			ChangesColumn.Width = new GridLength(0, GridUnitType.Pixel);
		}
	}




	/// <summary>
	/// サイドバーの幅が変わったときに、保存を予約する。幅を持つのはサイドバー列で、ウィンドウ幅の変化は残りを占める客領域が吸収するため、この幅の変化はつまみのドラッグ(とレイアウトの確定)でのみ起こる。
	/// </summary>
	private void SidebarPanel_SizeChanged(object sender, SizeChangedEventArgs e)
	{
		SchedulePersistWidths();
	}




	/// <summary>
	/// 変更ファイル一覧ペインの幅が変わったときに、保存を予約する。幅を持つのはこのペインの列で、ウィンドウ幅の変化はコミット一覧が吸収するため、この幅の変化はつまみのドラッグ(と表示・非表示の切替、レイアウトの確定)でのみ起こる。
	/// </summary>
	private void ChangesPanel_SizeChanged(object sender, SizeChangedEventArgs e)
	{
		SchedulePersistWidths();
	}




	/// <summary>
	/// コミットログのペインの高さが変わったときに、分割表示の配分の保存を予約する。ウィンドウの高さの変化でも高さは変わるが、そのときは上下が同じ割合で伸び縮みして配分は変わらないため、保存側が同値と見て書き出さない。
	/// </summary>
	private void CommitLogView_SizeChanged(object sender, SizeChangedEventArgs e)
	{
		SchedulePersistWidths();
	}




	/// <summary>
	/// ペインの寸法の保存を予約する。ドラッグ中の連続した寸法の変化を 1 回の保存にまとめるため、寸法が変わるたびにタイマーを止めて張り直し、一定時間変化が無くなった時点で <see cref="PersistPaneWidths"/> を呼ぶ。
	/// </summary>
	private void SchedulePersistWidths()
	{
		if (persistTimer is null)
		{
			persistTimer = DispatcherQueue.CreateTimer();
			persistTimer.Interval = TimeSpan.FromMilliseconds(400);
			persistTimer.IsRepeating = false;
			persistTimer.Tick += (_, _) => PersistPaneWidths();
		}

		persistTimer.Stop();
		persistTimer.Start();
	}




	/// <summary>
	/// サイドバーと変更ファイル一覧ペインの現在の幅、および分割表示の現在の配分を保存する。前回保存した値から実質的に変わっているときだけ書き出し、同じ値の保存を繰り返さない。変更ファイル一覧ペインは畳んでいるとき、分割表示の配分は分割表示以外のときは値が定まらないため、それぞれ表示中のときだけ保存する。
	/// </summary>
	private void PersistPaneWidths()
	{
		var sidebar = SidebarColumn.ActualWidth;
		if (sidebar > 0 && Math.Abs(sidebar - lastSavedSidebarWidth) > 0.5)
		{
			lastSavedSidebarWidth = sidebar;
			ViewModel.SaveSidebarWidth(sidebar);
		}

		if (ViewModel.HasSelectedChanges)
		{
			var changes = ChangesColumn.ActualWidth;
			if (changes > 0 && Math.Abs(changes - lastSavedChangesWidth) > 0.5)
			{
				lastSavedChangesWidth = changes;
				ViewModel.SaveChangesPanelWidth(changes);
			}
		}

		if (ViewModel.ActiveView == ClientView.Split)
		{
			// 配分は上下の実寸から割り出す。行の星の重みはつまみのドラッグで書き換わるため、重みそのものではなく描かれた高さを出所にする。
			var total = LogRow.ActualHeight + FilesRow.ActualHeight;
			if (total > 0)
			{
				var ratio = LogRow.ActualHeight / total;
				if (Math.Abs(ratio - lastSavedSplitRatio) > 0.002)
				{
					lastSavedSplitRatio = ratio;
					ViewModel.SaveSplitLogRatio(ratio);
				}
			}
		}
	}




	/// <summary>
	/// ツールバーの選択中インジケーター(縦アクセント帯)を、指定したボタンのものだけ表示し、他は隠す。開いているペインを示すため、ペイン切替と同じ契機で呼ぶ。サイドバーを畳んでいて開いているペインが無いときは null を渡し、すべて隠す。
	/// </summary>
	/// <param name="indicator">表示するインジケーター。すべて隠すなら null。</param>
	private void ShowToolBarIndicator(Border? indicator)
	{
		TreeIndicator.Visibility = ReferenceEquals(indicator, TreeIndicator) ? Visibility.Visible : Visibility.Collapsed;
		FavoritesIndicator.Visibility = ReferenceEquals(indicator, FavoritesIndicator) ? Visibility.Visible : Visibility.Collapsed;
		HistoryIndicator.Visibility = ReferenceEquals(indicator, HistoryIndicator) ? Visibility.Visible : Visibility.Collapsed;
		PlacesIndicator.Visibility = ReferenceEquals(indicator, PlacesIndicator) ? Visibility.Visible : Visibility.Collapsed;
	}




	/// <summary>
	/// アドレスバーの星ボタンが押されたとき、現在地フォルダーのお気に入り登録を切り替える。未登録なら追加し、登録済みなら確認ダイアログを出して、承諾されたときだけ取り除く。削除は取り消しの利かない操作のため、押し間違いで消えないよう確認を挟む。
	/// </summary>
	private async void ToggleFavorite_Click(object sender, RoutedEventArgs e)
	{
		if (!ViewModel.IsCurrentPathFavorite)
		{
			ViewModel.AddCurrentPathToFavorites();
			return;
		}

		// 確認ダイアログを閉じるまでのあいだに現在地が変わっても、確認したフォルダーが消えるように、対象のパスを控えてから問う。
		var path = ViewModel.CurrentPath;
		if (await ConfirmRemoveFavoriteAsync(path))
		{
			ViewModel.RemovePathFromFavorites(path);
		}
	}




	/// <summary>
	/// お気に入りからの削除を確認するダイアログを出し、承諾されたかどうかを返す。
	/// </summary>
	/// <param name="path">お気に入りから取り除くフォルダーのフルパス。</param>
	/// <returns>削除してよければ true。</returns>
	private async Task<bool> ConfirmRemoveFavoriteAsync(string path)
	{
		var dialog = new ContentDialog
		{
			XamlRoot = XamlRoot,

			// ダイアログはページの外(ポップアップ)へ載るため、ページのテーマを引き継がない。明示的に合わせないと、アプリの見た目と異なるテーマで出る。
			RequestedTheme = ActualTheme,
			Title = Loc.Get("RemoveFavoriteDialogTitle"),
			Content = string.Format(Loc.Get("RemoveFavoriteDialogBody"), path),
			PrimaryButtonText = Loc.Get("DialogDelete"),
			CloseButtonText = Loc.Get("DialogCancel"),

			// 誤って Enter で消してしまわないよう、既定のボタンはキャンセル側に置く。
			DefaultButton = ContentDialogButton.Close,
		};

		return await dialog.ShowAsync() == ContentDialogResult.Primary;
	}




	/// <summary>
	/// お気に入り一覧の項目がクリックされたとき、そのフォルダーへ移動する。移動先が見つからないときはその旨をダイアログで報せ、行き先を失ったお気に入りを取り除くかどうかを尋ねる。コミットログの読み込みは ViewModel 側でバックグラウンドへ逃がされるため、ここでは待機するだけで UI スレッドを塞がない。
	/// </summary>
	private async void FavoritesList_ItemClick(object sender, ItemClickEventArgs e)
	{
		if (e.ClickedItem is not FavoriteItem favorite)
		{
			return;
		}

		if (await ViewModel.NavigateToPathAsync(favorite.FullPath))
		{
			return;
		}

		if (await ConfirmRemoveMissingPathAsync(favorite.FullPath, Loc.Get("PathNotFoundRemoveFavorite")))
		{
			ViewModel.RemoveFavorite(favorite);
		}
	}




	/// <summary>
	/// お気に入りペインの見出しのトグルが押されたとき、一覧とツリーの表示を切り替えるよう ViewModel に通知する。
	/// </summary>
	private void FavoritesTreeToggle_Click(object sender, RoutedEventArgs e)
	{
		if (sender is ToggleButton toggle)
		{
			ViewModel.SetShowFavoritesTree(toggle.IsChecked == true);
		}
	}




	/// <summary>
	/// お気に入りツリーのノードがクリックされたとき、そのノードが指すフォルダーへ移動する。まとめノードも実在する共通の親フォルダーを指すため、同じく移動先として扱う。移動先が見つからないときはその旨をダイアログで報せ、登録済みのお気に入りのノードでは行き先を失った登録を取り除くかどうかも尋ねる。コミットログの読み込みは ViewModel 側でバックグラウンドへ逃がされるため、ここでは待機するだけで UI スレッドを塞がない。
	/// </summary>
	private async void FavoritesTree_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
	{
		if (args.InvokedItem is not TreeViewNode treeNode || treeNode.Content is not FavoriteNodeViewModel node)
		{
			return;
		}

		if (await ViewModel.NavigateToPathAsync(node.FullPath))
		{
			return;
		}

		// まとめノードはお気に入りの登録そのものではないため、取り除く対象を持たず報せるだけにする。
		if (node.Favorite is not FavoriteItem favorite)
		{
			await ShowPathNotFoundAsync(node.FullPath);
			return;
		}

		if (await ConfirmRemoveMissingPathAsync(favorite.FullPath, Loc.Get("PathNotFoundRemoveFavorite")))
		{
			ViewModel.RemoveFavorite(favorite);
		}
	}




	/// <summary>
	/// お気に入りツリーのノードが畳まれたとき、直ちに開き直す。ツリーは常に全展開で固定し、うっかり畳んでお気に入りを見失う事故を防ぐ。TreeView には畳む操作を事前に取り消すイベントが無いため、畳まれた事後に開き直す形で禁じる。シェブロンは行の実体化時に隠しているが、キーボードの左キーやダブルクリックなど畳む経路は残るため、この開き直しが要る。
	/// </summary>
	private void FavoritesTree_Collapsed(TreeView sender, TreeViewCollapsedEventArgs args)
	{
		args.Node.IsExpanded = true;
	}




	/// <summary>
	/// お気に入りツリーの行が実体化したとき、その行のシェブロンを非表示にする。ツリーは畳む操作を受け付けないため、シェブロンは押せない飾りになるうえ行頭の場所も取る。TreeViewItem にシェブロンを消す公開プロパティは無いため、テンプレート内部の部品名 ExpandCollapseChevron を頼りに畳む。行部品は使い回されるが、全ての行で同じく隠すため差し支えない。
	/// </summary>
	private void FavoriteRow_Loaded(object sender, RoutedEventArgs e)
	{
		var element = sender as DependencyObject;
		while (element is not null && element is not TreeViewItem)
		{
			element = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(element);
		}

		if (element is TreeViewItem item && FindDescendantByName(item, "ExpandCollapseChevron") is FrameworkElement chevron)
		{
			chevron.Visibility = Visibility.Collapsed;
		}
	}




	/// <summary>
	/// ViewModel のお気に入りツリーの森が変わったとき、TreeView のノード木を組み直す。森の組み直しは Clear と個々の Add の連続で届くが、規模が小さいため変更のたびに全体を組み直して差し支えない。
	/// </summary>
	private void FavoriteTree_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		RebuildFavoritesTreeNodes();
	}




	/// <summary>
	/// TreeView のノード木を、ViewModel のお気に入りツリーの森から組み直す。各ノードの展開状態は ViewModel 側のノードの値で初期化する。
	/// </summary>
	private void RebuildFavoritesTreeNodes()
	{
		FavoritesTree.RootNodes.Clear();
		foreach (var root in ViewModel.FavoriteTree)
		{
			FavoritesTree.RootNodes.Add(BuildFavoriteTreeNode(root));
		}

		// 組み直しでノードが総入れ替えになり選択も外れるため、現在地の選択を付け直す。
		ApplyFavoriteSelection();
	}




	/// <summary>
	/// お気に入りツリーのノード 1 つ分の TreeViewNode を、子孫まで含めて組み立てる。ツリーは常に全展開で表示するため、どのノードも展開した状態で組む。
	/// </summary>
	/// <param name="node">組み立てる元になる ViewModel 側のノード。</param>
	/// <returns>組み立てた TreeViewNode。</returns>
	private static TreeViewNode BuildFavoriteTreeNode(FavoriteNodeViewModel node)
	{
		var treeNode = new TreeViewNode { Content = node, IsExpanded = true };
		foreach (var child in node.Children)
		{
			treeNode.Children.Add(BuildFavoriteTreeNode(child));
		}

		return treeNode;
	}




	/// <summary>
	/// お気に入りペインの選択を現在地へ合わせる。一覧表示では現在地を指すお気に入りの項目を、ツリー表示では現在地と同じパスのノードを選択する。現在地がお気に入りペインに現れないときは選択を外す。スクロール表示だけは、表示の切り替えとレイアウトが落ち着いてから行うため次フレームへ送る。
	/// </summary>
	private void ApplyFavoriteSelection()
	{
		FavoritesList.SelectedItem = ViewModel.CurrentFavorite;
		FavoritesTree.SelectedNode = FindFavoriteTreeNode(FavoritesTree.RootNodes, ViewModel.CurrentPath);

		DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, RevealFavoriteSelection);
	}




	/// <summary>
	/// お気に入りペインで選択中の項目を表示域までスクロールする。ツリー表示では仮想化で未実体化のノードも手繰り寄せられるよう、TreeView 内部の一覧へ直接スクロールを頼む。お気に入りペインを開いていないときは、開いた機会に <see cref="ApplySidebarPane"/> から改めて行うためここでは何もしない。
	/// </summary>
	private void RevealFavoriteSelection()
	{
		if (FavoritesPane.Visibility != Visibility.Visible)
		{
			return;
		}

		if (ViewModel.ShowFavoritesTree)
		{
			// 木の組み直し直後は内部の一覧がまだ新しい行を並べていないため、レイアウトを確定させてからスクロールを頼む。
			if (FavoritesTree.SelectedNode is TreeViewNode node && FindDescendant<TreeViewList>(FavoritesTree) is TreeViewList list)
			{
				list.UpdateLayout();
				list.ScrollIntoView(node);
			}
		}
		else if (FavoritesList.SelectedItem is FavoriteItem favorite)
		{
			FavoritesList.ScrollIntoView(favorite);
		}
	}




	/// <summary>
	/// お気に入りツリーのノード木から、指定パスと同じ場所を指すノードを探す。まとめノードも実在するフォルダーを指すため探索の対象に含める。
	/// </summary>
	/// <param name="nodes">探索するノードの並び。</param>
	/// <param name="path">探すフォルダーのフルパス。</param>
	/// <returns>見つかったノード。無ければ null。</returns>
	private static TreeViewNode? FindFavoriteTreeNode(IEnumerable<TreeViewNode> nodes, string path)
	{
		foreach (var node in nodes)
		{
			if (node.Content is FavoriteNodeViewModel favoriteNode && favoriteNode.Matches(path))
			{
				return node;
			}

			if (FindFavoriteTreeNode(node.Children, path) is TreeViewNode found)
			{
				return found;
			}
		}

		return null;
	}




	/// <summary>
	/// 履歴一覧の項目がクリックされたとき、そのフォルダーへ移動する。移動先が見つからないときはその旨をダイアログで報せ、行き先を失った履歴を取り除くかどうかを尋ねる。コミットログの読み込みは ViewModel 側でバックグラウンドへ逃がされるため、ここでは待機するだけで UI スレッドを塞がない。
	/// </summary>
	private async void HistoryList_ItemClick(object sender, ItemClickEventArgs e)
	{
		if (e.ClickedItem is not HistoryItem history)
		{
			return;
		}

		if (await ViewModel.NavigateToPathAsync(history.FullPath))
		{
			return;
		}

		if (await ConfirmRemoveMissingPathAsync(history.FullPath, Loc.Get("PathNotFoundRemoveHistory")))
		{
			ViewModel.RemoveHistory(history);
		}
	}




	/// <summary>
	/// 場所一覧の項目がクリックされたとき、そのフォルダーへ移動する。コミットログの読み込みは ViewModel 側でバックグラウンドへ逃がされるため、ここでは待機するだけで UI スレッドを塞がない。
	/// </summary>
	private async void PlacesList_ItemClick(object sender, ItemClickEventArgs e)
	{
		if (e.ClickedItem is PlaceItem place)
		{
			await NavigateWithFeedbackAsync(place.FullPath);
		}
	}










	/// <summary>
	/// ツリー項目の展開直前に、そのノードの子フォルダーを実体として読み込む。
	/// </summary>
	private void DirectoryTree_Expanding(TreeView sender, TreeViewExpandingEventArgs args)
	{
		if (args.Item is DirectoryNodeViewModel node)
		{
			node.LoadChildren();
		}
	}










	/// <summary>
	/// ツリー項目がクリックされたとき、そのフォルダーを現在地として ViewModel に通知する。コミットログの読み込みは ViewModel 側でバックグラウンドへ逃がされるため、ここでは待機するだけで UI スレッドを塞がない。
	/// </summary>
	private async void DirectoryTree_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
	{
		if (args.InvokedItem is DirectoryNodeViewModel node && !node.IsPlaceholder)
		{
			await ViewModel.SelectDirectoryAsync(node);
		}
	}




	/// <summary>
	/// 指定フォルダーを新しいウィンドウで開く。開き先として渡せないパス(実在しないフォルダーなど)のときは、行き先の定まらないウィンドウが増えるのを避けて何もしない。
	/// </summary>
	/// <param name="path">新しいウィンドウが表示するフォルダーのフルパス。</param>
	private void OpenInNewWindow(string path)
	{
		if (string.IsNullOrEmpty(path) || !ViewModel.CanNavigateTo(path))
		{
			return;
		}

		owner.OpenNewWindow(path);
	}




	/// <summary>
	/// 指定フォルダーを OS のファイルマネージャー(エクスプローラー)で開く。フォルダーアイコン等のシェル依存の操作はガワ側に閉じ込める。
	/// </summary>
	/// <param name="path">開くフォルダーのフルパス。</param>
	private static void OpenInExplorer(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return;
		}

		// ArgumentList を使い、空白を含むパスの引用符付けをランタイムに任せる。
		var startInfo = new ProcessStartInfo("explorer.exe");
		startInfo.ArgumentList.Add(path);
		Process.Start(startInfo);
	}




	/// <summary>
	/// 指定フォルダーをターミナルで開く。Windows 11 の既定に沿って Windows Terminal (wt.exe) を優先し、それが存在しない環境では PowerShell へフォールバックする。どちらも起動できなければ状態文に理由を示す。ターミナルの起動はシェル依存の操作のためガワ側に閉じ込める。
	/// </summary>
	/// <param name="path">ターミナルの作業ディレクトリとするフォルダーのフルパス。</param>
	private void OpenInTerminal(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return;
		}

		// wt.exe は -d で作業ディレクトリを受け取る。ArgumentList を使い、空白を含むパスの引用符付けをランタイムに任せる。
		var terminal = new ProcessStartInfo("wt.exe");
		terminal.ArgumentList.Add("-d");
		terminal.ArgumentList.Add(path);

		try
		{
			Process.Start(terminal);
		}
		catch (Win32Exception)
		{
			// wt.exe が見つからない環境では PowerShell を作業ディレクトリ付きで起動する。
			try
			{
				Process.Start(new ProcessStartInfo("powershell.exe") { WorkingDirectory = path });
			}
			catch (Win32Exception)
			{
				ViewModel.StatusText = string.Format(Loc.Get("StatusOpenTerminalFailed"), path);
			}
		}
	}




	/// <summary>
	/// 「ターミナルで開く」に掲げるアイコンの在り処を決める。<see cref="OpenInTerminal"/> が起動する相手と揃うよう、Windows Terminal のアプリ実行エイリアス(wt.exe)があればそれを、無ければフォールバック先の PowerShell の実行ファイルを指す。
	/// </summary>
	/// <returns>アイコンの在り処となる実行ファイルのフルパス。</returns>
	private static string ResolveTerminalIconReference()
	{
		// wt.exe は MSIX アプリのアプリ実行エイリアスで、ユーザーの WindowsApps フォルダーに置かれる。起動時の探索もこのエイリアスを通して見つかるため、導入の有無の判定もここを見る。
		var alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\wt.exe");
		if (File.Exists(alias))
		{
			return alias;
		}

		return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
	}




	/// <summary>
	/// エクスプローラーを開き、指定したファイル(またはフォルダー)を選択状態で表示する。所在をたどれるよう /select オプションを用いる。/select ではオプションとパスを 1 つの引数としてまとめる必要があるため、ArgumentList ではなく引用符付きの引数文字列を組み立てる。
	/// </summary>
	/// <param name="path">エクスプローラー上で選択して示す項目のフルパス。</param>
	private static void RevealInExplorer(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return;
		}

		var startInfo = new ProcessStartInfo("explorer.exe")
		{
			Arguments = $"/select,\"{path}\""
		};
		Process.Start(startInfo);
	}




	/// <summary>
	/// 「アプリで開く」のメニューへ、外部アプリの項目を並べ直す。掲げる顔ぶれと並びは環境によらず一定に保ち、この環境に見つからないアプリも押せない項目として同じ位置に並べる。項目の位置が環境で動かないため、操作する側は並びを覚えたまま使える。開く対象はメニューごとに違い、開くたびに変わるため、項目は開く直前に組み直す。
	/// </summary>
	/// <param name="items">項目を並べる先。</param>
	/// <param name="path">アプリで開くフォルダーのフルパス。</param>
	/// <param name="enabled">対象がアプリで開けるフォルダーを指しているかどうか。</param>
	/// <param name="hostFlyout">項目を選んだとき併せて閉じる親のフライアウト。CommandBarFlyout 配下の「アプリで開く」はサブメニューが親と別のポップアップとして開き、項目の選択では項目の属する MenuFlyout しか閉じないため、ここへ親を渡して明示的に閉じる。単一の MenuFlyout 内のサブメニュー(MenuFlyoutSubItem)は選択でメニュー全体が閉じるため渡さなくてよい。</param>
	private void PopulateOpenWithItems(IList<MenuFlyoutItemBase> items, string path, bool enabled, FlyoutBase? hostFlyout = null)
	{
		items.Clear();

		foreach (var app in externalApps.Apps)
		{
			var item = new MenuFlyoutItem
			{
				Text = app.IsInstalled ? app.DisplayName : string.Format(Loc.Get("AppNotInstalled"), app.DisplayName),
				IsEnabled = enabled && app.IsInstalled,
			};

			item.Click += (_, _) =>
			{
				hostFlyout?.Hide();
				OpenInExternalApp(app, path);
			};
			ApplyExternalAppIcon(item, app);
			items.Add(item);
		}
	}




	/// <summary>
	/// 外部アプリの項目に、そのアプリのアイコンを掲げる。アイコンは実行ファイルから取り出すため、貯蔵に無ければ解決が届いてから掲げる。見つからないアプリはアイコンの在り処を持たないため、何も掲げない。
	/// </summary>
	/// <param name="item">アイコンを掲げる項目。</param>
	/// <param name="app">項目が指す外部アプリ。</param>
	private async void ApplyExternalAppIcon(MenuFlyoutItem item, ExternalApp app)
	{
		if (app.IconSource is null)
		{
			return;
		}

		var icon = await defaultApps.GetAppIconAsync(app.IconSource);
		if (icon is not null)
		{
			item.Icon = new ImageIcon { Source = icon, Width = MenuIconSize, Height = MenuIconSize };
		}
	}




	/// <summary>
	/// メニューの項目に、その開き先アプリ自身のアイコンを掲げる。アイコンは実行ファイル等から取り出すため、貯蔵に無ければ解決が届いてから掲げ替え、引けなければ XAML に置いた既定のグリフのままにする。項目はメニューと共に生き続けるため、一度掲げたらそのままにする。
	/// </summary>
	/// <param name="item">アイコンを掲げる項目。</param>
	/// <param name="iconReference">アイコンの在り処。</param>
	private async void ApplyAppIcon(MenuFlyoutItem item, string iconReference)
	{
		if (item.Icon is ImageIcon)
		{
			return;
		}

		var icon = await defaultApps.GetAppIconAsync(iconReference);
		if (icon is not null)
		{
			item.Icon = new ImageIcon { Source = icon, Width = MenuIconSize, Height = MenuIconSize };
		}
	}




	/// <summary>
	/// メニューのボタン項目に、その開き先アプリ自身のアイコンを掲げる。振る舞いは <see cref="ApplyAppIcon(MenuFlyoutItem, string)"/> と同じ。
	/// </summary>
	/// <param name="button">アイコンを掲げる項目。</param>
	/// <param name="iconReference">アイコンの在り処。</param>
	private async void ApplyAppIcon(AppBarButton button, string iconReference)
	{
		if (button.Icon is ImageIcon)
		{
			return;
		}

		var icon = await defaultApps.GetAppIconAsync(iconReference);
		if (icon is not null)
		{
			button.Icon = new ImageIcon { Source = icon, Width = MenuIconSize, Height = MenuIconSize };
		}
	}




	/// <summary>
	/// 「開く」のメニュー項目に、その対象を開く既定のアプリのアイコンとアプリ名のツールチップを与える。アプリの解決はシェルへの問い合わせを伴うため、メニューを開く手を止めずに済むよう、掲げるのは解決が届いてからにし、届くまでは置き石のグリフのままにする。項目はメニューを開くたびに作り直されるため、解決を待つ間にメニューが開き直されても掲げ先を取り違えることはない。
	/// </summary>
	/// <param name="item">「開く」の項目。</param>
	/// <param name="fullPath">開く対象のファイルのフルパス。</param>
	private async void ApplyDefaultApp(MenuFlyoutItem item, string fullPath)
	{
		var app = await defaultApps.GetAsync(fullPath);
		if (app is null)
		{
			return;
		}

		if (app.Icon is not null)
		{
			item.Icon = new ImageIcon { Source = app.Icon, Width = MenuIconSize, Height = MenuIconSize };
		}

		if (app.DisplayName is not null)
		{
			ToolTipService.SetToolTip(item, string.Format(Loc.Get("OpenWithAppTooltip"), app.DisplayName));
		}
	}




	/// <summary>
	/// ツールバーのボタンに、その開き先アプリ自身のアイコンを掲げる。アイコンは実行ファイル等から取り出すため、引けてから置き石のグリフと入れ替え、引けなければグリフのままにする。
	/// </summary>
	/// <param name="glyph">置き石として掲げているグリフ。</param>
	/// <param name="image">アイコンを掲げる先。</param>
	/// <param name="iconReference">アイコンの在り処。</param>
	private async void ApplyToolbarAppIcon(FontIcon glyph, ImageIcon image, string iconReference)
	{
		var icon = await defaultApps.GetAppIconAsync(iconReference);
		if (icon is not null)
		{
			image.Source = icon;
			image.Visibility = Visibility.Visible;
			glyph.Visibility = Visibility.Collapsed;
		}
	}




	/// <summary>
	/// 指定フォルダーを外部アプリで開く。開けなければ状態文に理由を示す。外部アプリの探索と起動はシェル依存の操作のため、ガワ側の <see cref="IExternalAppLauncher"/> の実装に委ねる。
	/// </summary>
	/// <param name="app">開く相手のアプリ。</param>
	/// <param name="path">開くフォルダーのフルパス。</param>
	private void OpenInExternalApp(ExternalApp app, string path)
	{
		if (externalApps.Open(app, path) is string error)
		{
			ViewModel.StatusText = error;
		}
	}




	/// <summary>
	/// 変更ファイル 1 件の差分を外部の比較アプリで開く。比べる両側の用意(コミットや索引の blob の一時ファイルへの書き出し)は ViewModel に頼み、用意できなければ ViewModel が状態文に理由を示すため、ここでは開くのをやめるだけでよい。開けなかったときは状態文に理由を示す。
	/// </summary>
	/// <param name="tool">開く相手の比較アプリ。</param>
	/// <param name="entry">差分を見る変更ファイル。</param>
	private async Task ShowDiffInExternalAppAsync(ExternalApp tool, DiffFileEntry entry)
	{
		var request = await ViewModel.PrepareDiffAsync(entry);
		if (request is null)
		{
			return;
		}

		if (externalApps.OpenDiff(tool, request) is string error)
		{
			ViewModel.StatusText = error;
		}
	}




	/// <summary>
	/// 指定の文字列をクリップボードへコピーする。
	/// </summary>
	/// <param name="text">コピーする文字列。</param>
	private static void CopyText(string text)
	{
		var package = new DataPackage();
		package.SetText(text);
		Clipboard.SetContent(package);
	}




	/// <summary>
	/// 指定フォルダーのフルパスをクリップボードへコピーする。
	/// </summary>
	/// <param name="path">コピーするフルパス。</param>
	private static void CopyPath(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return;
		}

		CopyText(path);
	}




	/// <summary>
	/// 指定パスの末尾のフォルダー名・ファイル名をクリップボードへコピーする。
	/// </summary>
	/// <param name="path">名前を取り出すフルパス。</param>
	private static void CopyName(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return;
		}

		// ルート(ドライブ)では末尾の区切り記号を落とすと "C:" が残り、GetFileName はそれに対して空を返すため、残った文字列自体を名前として扱う。
		var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		var name = Path.GetFileName(trimmed);
		CopyPath(name.Length > 0 ? name : trimmed.Length > 0 ? trimmed : path);
	}




	/// <summary>
	/// コミット詳細の親コミットのリンクが押されたとき、その親をコミットログで選び直し、行が見えるところまでスクロールする。選択が変われば右のペインもその親の内容へ差し替わる。コミットログに読み込んでいない親のリンクは押せないため、ここへは来ない。
	/// </summary>
	private void ParentLink_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not HyperlinkButton button || button.DataContext is not CommitParentLink link)
		{
			return;
		}

		if (ViewModel.FindCommit(link.Sha) is not CommitInfo parent)
		{
			return;
		}

		CommitsView.SelectedItem = parent;
		CommitsView.ScrollIntoView(parent);
	}




	/// <summary>
	/// 参照ピッカーが開こうとするとき、検索語を消してから現在地リポジトリの参照を読み直す。前回の絞り込みを持ち越さず、開くたびに最新の全参照から始める。
	/// </summary>
	private void RefPickerFlyout_Opening(object sender, object e)
	{
		RefSearchBox.Text = string.Empty;
		ViewModel.FilterRefs(string.Empty);
		_ = ViewModel.LoadRefsAsync();
	}




	/// <summary>
	/// 参照ピッカーが開き終えたとき、検索ボックスへフォーカスを移す。開いてすぐ打ち始めて絞り込めるようにする。
	/// </summary>
	private void RefPickerFlyout_Opened(object sender, object e)
	{
		RefSearchBox.Focus(FocusState.Programmatic);
	}




	/// <summary>
	/// 参照ピッカーの検索ボックスの入力に応じて一覧を絞り込む。プログラムからの書き換え(開く際の消去)では動かさず、利用者の入力のときだけ絞り込む。
	/// </summary>
	private void RefSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
	{
		if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
		{
			ViewModel.FilterRefs(sender.Text);
		}
	}




	/// <summary>
	/// 参照ピッカーの検索ボックスで Enter が押されたとき、絞り込みの先頭の参照へ跳ぶ。名前を打って Enter だけで選べるようにする。1 件も該当が無ければ何もしない。
	/// </summary>
	private void RefSearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
	{
		foreach (var group in ViewModel.RefGroups)
		{
			if (group.Count > 0)
			{
				_ = JumpToRefAsync(group[0]);
				return;
			}
		}
	}




	/// <summary>
	/// 参照ピッカーの参照がクリックされたとき、その参照の指すコミットへ跳ぶ。
	/// </summary>
	private void RefsView_ItemClick(object sender, ItemClickEventArgs e)
	{
		if (e.ClickedItem is RepoRefItem item)
		{
			_ = JumpToRefAsync(item);
		}
	}




	/// <summary>
	/// 参照の指すコミットをコミットログで選び直し、行が見えるところまでスクロールする。ピッカーを畳み、ファイル一覧だけを見ていたときはコミットログへ切り替える。分割表示ではコミットログが既に見えているため、そのまま分割表示を保つ。指すコミットが読み込み済みの範囲より古いときは、ViewModel がそこまで読み足してから引き当てる。見つけられないときは理由が状態文に示されるため、ここでは何もしない。
	/// </summary>
	/// <param name="item">跳ぶ先の参照。</param>
	private async Task JumpToRefAsync(RepoRefItem item)
	{
		RefPickerFlyout.Hide();

		if (ViewModel.ActiveView == ClientView.Files)
		{
			ViewModel.SetActiveView(ClientView.Log);
		}

		if (await ViewModel.JumpToCommitAsync(item.TargetSha) is not CommitInfo commit)
		{
			return;
		}

		CommitsView.SelectedItem = commit;
		CommitsView.ScrollIntoView(commit);
	}




	/// <summary>
	/// 参照ピッカーのブランチ行が右クリック(またはメニューキー・長押し)されたとき、そのブランチへの切り替えメニューを出す。切り替え先として認めるのはローカルブランチだけで、リモート追跡枝は切り替えると detached HEAD になってしまうため出さない。現在チェックアウト中のブランチにも、切り替える意味が無いため出さない。
	/// </summary>
	private void RefRow_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
	{
		if (sender is not FrameworkElement element || element.DataContext is not RepoRefItem item || item.Kind != RepoRefKind.LocalBranch || item.IsHead)
		{
			return;
		}

		var flyout = new MenuFlyout();

		var switchItem = new MenuFlyoutItem { Text = string.Format(Loc.Get("MenuSwitchBranchNamed"), item.Name), Icon = new FontIcon { Glyph = ((char)0xE8AB).ToString() } };
		switchItem.Click += async (_, _) => await SwitchBranchAsync(item);
		flyout.Items.Add(switchItem);

		ShowContextMenu(flyout, element, args);
	}




	/// <summary>
	/// 参照ピッカーを畳んでから、指定のブランチへ切り替える。切り替えの成否と退いた理由は状態文が示すため、ピッカーを開いたままにして待たせない。
	/// </summary>
	/// <param name="item">切り替え先のブランチの参照。</param>
	private async Task SwitchBranchAsync(RepoRefItem item)
	{
		RefPickerFlyout.Hide();
		await ViewModel.SwitchBranchAsync(item.Name);
	}




	/// <summary>
	/// 関連リポジトリピッカーが開こうとするとき、現在地リポジトリのサブモジュールとリモートを読み直す。開くたびに最新の一覧から始める。
	/// </summary>
	private void RelatedPickerFlyout_Opening(object sender, object e)
	{
		_ = ViewModel.LoadRelatedReposAsync();
	}




	/// <summary>
	/// 関連リポジトリの項目がクリックされたとき、その項目の指す先へ移る。サブモジュールはそのフォルダーへ移動し、移動先でリポジトリの自動検出が働いてそのサブモジュールのログが出る。リモートは接続先のホスティングページをブラウザーで開く。ブラウザーで開けない形式のリモートは、その旨をツールチップが示しているためここでは何もしない。
	/// </summary>
	private async void RelatedReposView_ItemClick(object sender, ItemClickEventArgs e)
	{
		if (e.ClickedItem is not RelatedRepoItem item)
		{
			return;
		}

		RelatedPickerFlyout.Hide();

		if (item.NavigateTarget is string folder)
		{
			await NavigateWithFeedbackAsync(folder);
			return;
		}

		if (item.BrowseUrl is string url)
		{
			await Windows.System.Launcher.LaunchUriAsync(new Uri(url));
		}
	}




	/// <summary>
	/// コミット詳細のコピーボタンが押されたとき、選択中のコミットの完全なハッシュをクリップボードへコピーする。
	/// </summary>
	private void CopySha_Click(object sender, RoutedEventArgs e)
	{
		if (ViewModel.SelectedCommitDetail is not CommitDetail detail)
		{
			return;
		}

		CopyText(detail.Sha);
	}




	/// <summary>
	/// コミット詳細の「このコミットを修正」が押されたとき、メッセージを編集するダイアログを開き、確定したら HEAD を差し替える(amend する)。編集の元になるメッセージは、詳細の件名と本文を継ぎ合わせるのではなく HEAD から原文のまま読み直す。amend が索引の内容を巻き込むため、ステージ済みがあればその件数も併せて読み、注意書きとして添える。
	/// </summary>
	private async void AmendHead_Click(object sender, RoutedEventArgs e)
	{
		var (message, stagedCount) = await ViewModel.LoadAmendSourceAsync();

		AmendMessageBox.Text = message;
		AmendStagedNotice.Text = string.Format(Loc.Get("AmendStagedNotice"), stagedCount);
		AmendStagedNotice.Visibility = stagedCount > 0 ? Visibility.Visible : Visibility.Collapsed;

		// ダイアログはページの外(ポップアップ)へ載るため、ページのテーマを引き継がない。明示的に合わせないと、アプリの見た目と異なるテーマで出る。
		AmendDialog.XamlRoot = XamlRoot;
		AmendDialog.RequestedTheme = ActualTheme;

		if (await AmendDialog.ShowAsync() == ContentDialogResult.Primary)
		{
			await ViewModel.AmendHeadCommitAsync(AmendMessageBox.Text);
		}
	}




	/// <summary>
	/// コミットログの右クリックメニューの項目を、操作の性質ごとに分けて持つ入れ物。区切り線はこのまとまりの境目にだけ入れ、まとまりの中には入れない。項目の数ではなく性質で切ることで、タグの有無のような項目数の増減で区切りの意味が変わらないようにする。
	/// </summary>
	private sealed class CommitMenuGroups
	{
		/// <summary>
		/// 今いる場所を移す操作。ブランチの切り替え。
		/// </summary>
		public List<MenuFlyoutItemBase> Switch { get; } = [];

		/// <summary>
		/// クリップボードへ写すだけで、リポジトリを変えない操作。
		/// </summary>
		public List<MenuFlyoutItemBase> Copy { get; } = [];

		/// <summary>
		/// 参照を増やす操作。ブランチを作る・タグを付ける。
		/// </summary>
		public List<MenuFlyoutItemBase> Create { get; } = [];

		/// <summary>
		/// 参照を消す操作。誤って押すと取り返しがつかないため、他の操作から離して最後に置く。
		/// </summary>
		public List<MenuFlyoutItemBase> Delete { get; } = [];
	}




	/// <summary>
	/// コミット行が右クリック(またはメニューキー・長押し)されたとき、コミット ID のコピーと、そのコミットへの参照操作(ブランチ・タグ)のメニューを出す。参照を付けられない行(スタッシュ等)では参照操作の項目を省き、どのコミットでも成り立つコミット ID のコピーだけを出す。右クリックした行は選び直し、メニューが働きかける先と右のペインが示す詳細を揃える。既にタグが付いているコミットでは、タグ名のコピーと削除の入口も併せて並べる。
	/// </summary>
	private void CommitRow_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
	{
		if (sender is not FrameworkElement element || element.DataContext is not CommitInfo commit)
		{
			return;
		}

		CommitsView.SelectedItem = commit;

		var groups = new CommitMenuGroups();

		if (ViewModel.CanAddRef(commit))
		{
			AddCommitRefMenuItems(groups, commit, true);
		}
		else
		{
			groups.Copy.Add(CreateCopyCommitIdMenuItem(commit));
		}

		ShowGroupedContextMenu(groups, element, args);
	}




	/// <summary>
	/// コミットログのブランチの札が右クリック(またはメニューキー・長押し)されたとき、その枝への切り替えとブランチ名のコピーを先頭に据えたメニューを出す。切り替え先として認めるのはローカルブランチだけで、リモート追跡枝は切り替えると detached HEAD になり、今いる枝(HEAD)は切り替える先が無いため、いずれも切り替えの項目を出さずコピーから始める。札は行の一部でもあるため、続けて行と同じ項目も並べ、札を狙って押した人がコミットへの操作を取り逃がさないようにする。
	/// </summary>
	private void BranchPill_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
	{
		if (sender is not FrameworkElement element || element.DataContext is not BranchRef branch)
		{
			return;
		}

		var groups = new CommitMenuGroups();

		if (!branch.IsRemote && !branch.IsHead)
		{
			var switchItem = new MenuFlyoutItem { Text = string.Format(Loc.Get("MenuSwitchBranchNamed"), branch.Name), Icon = new FontIcon { Glyph = ((char)0xE8AB).ToString() } };
			switchItem.Click += async (_, _) => await ViewModel.SwitchBranchAsync(branch.Name);
			groups.Switch.Add(switchItem);
		}

		var copyItem = new MenuFlyoutItem { Text = string.Format(Loc.Get("MenuCopyBranchNameNamed"), branch.Name), Icon = new FontIcon { Glyph = ((char)0xE8C8).ToString() } };
		copyItem.Click += (_, _) => CopyText(branch.Name);
		groups.Copy.Add(copyItem);

		// 札は枝の情報しか持たないため、載っているコミットは行から辿る。参照を付けられないコミットでは、行と同じ項目を並べずブランチ名のコピーまでのメニューに留める。
		if (FindAncestorDataContext<CommitInfo>(element) is CommitInfo commit && ViewModel.CanAddRef(commit))
		{
			CommitsView.SelectedItem = commit;
			AddCommitRefMenuItems(groups, commit, true);
		}

		ShowGroupedContextMenu(groups, element, args);
	}




	/// <summary>
	/// コミットログのタグの札が右クリック(またはメニューキー・長押し)されたとき、そのタグ名のコピーを先頭に据えたメニューを出す。札は行の一部でもあるため、続けて行と同じ項目も並べるが、押した札のコピーと重ねて出さないよう、行の側のタグ名のコピーの項目は省く。
	/// </summary>
	private void TagPill_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
	{
		if (sender is not FrameworkElement element || element.DataContext is not TagRef tag)
		{
			return;
		}

		var groups = new CommitMenuGroups();

		var copyItem = new MenuFlyoutItem { Text = string.Format(Loc.Get("MenuCopyTagNameNamed"), tag.Name), Icon = new FontIcon { Glyph = ((char)0xE8C8).ToString() } };
		copyItem.Click += (_, _) => CopyText(tag.Name);
		groups.Copy.Add(copyItem);

		// 札はタグの情報しか持たないため、載っているコミットは行から辿る。参照を付けられないコミットでは、行と同じ項目を並べずタグ名のコピーまでのメニューに留める。
		if (FindAncestorDataContext<CommitInfo>(element) is CommitInfo commit && ViewModel.CanAddRef(commit))
		{
			CommitsView.SelectedItem = commit;
			AddCommitRefMenuItems(groups, commit, false);
		}

		ShowGroupedContextMenu(groups, element, args);
	}




	/// <summary>
	/// コミット ID(完全なハッシュ)をクリップボードへコピーする項目を作る。コミット行と、その行に載るブランチやタグの札が同じ入口を持てるよう、組み立てを一箇所に集める。
	/// </summary>
	/// <param name="commit">コピーするコミット ID を持つコミット。</param>
	/// <returns>組み立てた項目。</returns>
	private static MenuFlyoutItem CreateCopyCommitIdMenuItem(CommitInfo commit)
	{
		var copyId = new MenuFlyoutItem { Text = Loc.Get("MenuCopyCommitId"), Icon = new FontIcon { Glyph = ((char)0xE8C8).ToString() } };
		copyId.Click += (_, _) => CopyText(commit.Sha);
		return copyId;
	}




	/// <summary>
	/// コミット ID のコピーと、コミットへの参照操作(ブランチを作る・タグを付ける・タグ名をコピー・タグを消す)の項目を、性質ごとのまとまりへ振り分ける。コミット行と、その行に載るブランチやタグの札が同じ顔ぶれを出せるよう、組み立てを一箇所に集める。既にタグが付いているコミットでは、タグ名のコピーと削除の入口も併せて並べる。
	/// </summary>
	/// <param name="groups">項目を振り分ける先のまとまり。</param>
	/// <param name="commit">操作の対象となるコミット。</param>
	/// <param name="includeTagNameCopy">タグ名のコピーの項目を並べるかどうか。呼び出し元が自前でタグ名のコピーの入口を持つ(タグの札のメニュー)ときは偽にして重複を避ける。</param>
	private void AddCommitRefMenuItems(CommitMenuGroups groups, CommitInfo commit, bool includeTagNameCopy)
	{
		groups.Copy.Add(CreateCopyCommitIdMenuItem(commit));

		if (includeTagNameCopy)
		{
			if (commit.Tags.Count == 1)
			{
				// タグが 1 件だけなら、その名前を項目に掲げて一手でコピーできるようにする。
				var only = commit.Tags[0];
				var copy = new MenuFlyoutItem { Text = string.Format(Loc.Get("MenuCopyTagNameNamed"), only.Name), Icon = new FontIcon { Glyph = ((char)0xE8C8).ToString() } };
				copy.Click += (_, _) => CopyText(only.Name);
				groups.Copy.Add(copy);
			}
			else if (commit.Tags.Count > 1)
			{
				// 複数のタグが同じコミットを指しているときは、どれをコピーするかを選ばせる。
				var copy = new MenuFlyoutSubItem { Text = Loc.Get("MenuCopyTagName"), Icon = new FontIcon { Glyph = ((char)0xE8C8).ToString() } };
				foreach (var tag in commit.Tags)
				{
					var item = new MenuFlyoutItem { Text = tag.Name };
					item.Click += (_, _) => CopyText(tag.Name);
					copy.Items.Add(item);
				}

				groups.Copy.Add(copy);
			}
		}

		var createBranch = new MenuFlyoutItem { Text = Loc.Get("MenuCreateBranch"), Icon = (IconElement)((DataTemplate)Resources["MenuBranchIconTemplate"]).LoadContent() };
		createBranch.Click += async (_, _) => await ShowBranchDialogAsync(commit);
		groups.Create.Add(createBranch);

		var create = new MenuFlyoutItem { Text = Loc.Get("MenuCreateTag"), Icon = new FontIcon { Glyph = ((char)0xE8EC).ToString() } };
		create.Click += async (_, _) => await ShowTagDialogAsync(commit);
		groups.Create.Add(create);

		if (commit.Tags.Count == 1)
		{
			// タグが 1 件だけなら、その名前を項目に掲げて一手で消せるようにする。
			var only = commit.Tags[0];
			var remove = new MenuFlyoutItem { Text = string.Format(Loc.Get("MenuDeleteTagNamed"), only.Name), Icon = new FontIcon { Glyph = ((char)0xE74D).ToString() } };
			remove.Click += async (_, _) => await ConfirmDeleteTagAsync(only.Name);
			groups.Delete.Add(remove);
		}
		else if (commit.Tags.Count > 1)
		{
			// 複数のタグが同じコミットを指しているときは、どれを消すかを選ばせる。
			var remove = new MenuFlyoutSubItem { Text = Loc.Get("MenuDeleteTag"), Icon = new FontIcon { Glyph = ((char)0xE74D).ToString() } };
			foreach (var tag in commit.Tags)
			{
				var item = new MenuFlyoutItem { Text = tag.Name };
				item.Click += async (_, _) => await ConfirmDeleteTagAsync(tag.Name);
				remove.Items.Add(item);
			}

			groups.Delete.Add(remove);
		}
	}




	/// <summary>
	/// 性質ごとに分けた項目を区切り線で継いでメニューを組み立て、押された位置に出す。中身の無いまとまりは飛ばすため、区切り線が先頭や末尾へ出たり続けて並んだりしない。
	/// </summary>
	/// <param name="groups">並べる項目のまとまり。</param>
	/// <param name="element">メニューを載せる要素。</param>
	/// <param name="args">右クリックの通知。</param>
	private static void ShowGroupedContextMenu(CommitMenuGroups groups, FrameworkElement element, ContextRequestedEventArgs args)
	{
		var flyout = new MenuFlyout();

		foreach (var group in new[] { groups.Switch, groups.Copy, groups.Create, groups.Delete })
		{
			if (group.Count == 0)
			{
				continue;
			}

			if (flyout.Items.Count > 0)
			{
				flyout.Items.Add(new MenuFlyoutSeparator());
			}

			foreach (var item in group)
			{
				flyout.Items.Add(item);
			}
		}

		ShowContextMenu(flyout, element, args);
	}




	/// <summary>
	/// 組み立てた右クリックメニューを、押された位置に出す。位置を取れないとき(メニューキーによる呼び出し等)は要素そのものに合わせて出す。処理済みの印を付け、内側の要素で出したメニューが外側の要素のメニューに重ねて出されるのを防ぐ。
	/// </summary>
	/// <param name="flyout">出すメニュー。</param>
	/// <param name="element">メニューを載せる要素。</param>
	/// <param name="args">右クリックの通知。</param>
	private static void ShowContextMenu(MenuFlyout flyout, FrameworkElement element, ContextRequestedEventArgs args)
	{
		args.Handled = true;

		var options = new FlyoutShowOptions();
		if (args.TryGetPosition(element, out var position))
		{
			options.Position = position;
		}

		flyout.ShowAt(element, options);
	}




	/// <summary>
	/// タグを付けるダイアログを開く。入力欄は前回の内容を持ち越さないよう開くたびに初期化し、どのコミットへ付けるのかも併せて示す。既にあるタグ名を先に集めておき、打ち込んでいる最中に重なりを知らせられるようにする。タグを付ける実行そのものは <see cref="TagDialog_PrimaryButtonClick"/> が担い、失敗したときはダイアログを閉じずに理由を示す。
	/// </summary>
	/// <param name="commit">タグを付ける対象のコミット。</param>
	private async Task ShowTagDialogAsync(CommitInfo commit)
	{
		tagTarget = commit;

		existingTagNames.Clear();
		foreach (var name in await ViewModel.LoadTagNamesAsync())
		{
			existingTagNames.Add(name);
		}

		TagTargetNotice.Text = $"{commit.ShortSha}  {commit.MessageShort}";
		TagNameBox.Text = string.Empty;
		TagMessageBox.Text = string.Empty;
		TagLightweightCheck.IsChecked = false;
		SyncTagDialogState();

		// ダイアログはページの外(ポップアップ)へ載るため、ページのテーマを引き継がない。明示的に合わせないと、アプリの見た目と異なるテーマで出る。
		TagDialog.XamlRoot = XamlRoot;
		TagDialog.RequestedTheme = ActualTheme;

		await TagDialog.ShowAsync();
	}




	/// <summary>
	/// タグダイアログの「付ける」が押されたとき、対象のコミットへタグを付ける。失敗したらダイアログを閉じるのを取り消し、理由をその場に示して名前を直せるようにする。ダイアログが閉じてしまうと、失敗はステータスバーの一行だけになって見落とされるため、押した場所で知らせる。書き込みを待つ間ダイアログを閉じさせないよう、判断が済むまで確定を保留する。
	/// </summary>
	private async void TagDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
	{
		if (tagTarget is not CommitInfo commit)
		{
			return;
		}

		var deferral = args.GetDeferral();

		// 軽量タグは注釈を持たない。注釈を渡さないことで、軽量として作る意思を示す。
		var message = TagLightweightCheck.IsChecked == true ? null : TagMessageBox.Text;
		var name = TagNameBox.Text.Trim();

		var result = await ViewModel.CreateTagAsync(commit, name, message);
		if (result != TagResult.Success)
		{
			args.Cancel = true;

			// 打ち込んだ時点では見えていなかった重なり(集めた後に他所で付けられたタグ等)も、以後は打ち込んだ端から弾けるようにする。
			if (result == TagResult.AlreadyExists)
			{
				existingTagNames.Add(name);
			}

			TagErrorNotice.Text = ShellViewModel.DescribeTagCreationFailure(result, name);
			TagErrorNotice.Visibility = Visibility.Visible;
		}

		deferral.Complete();
	}




	/// <summary>
	/// タグの削除を確認するダイアログを出し、承諾されたらそのタグを削除する。
	/// </summary>
	/// <param name="name">削除するタグ名。</param>
	private async Task ConfirmDeleteTagAsync(string name)
	{
		var dialog = new ContentDialog
		{
			XamlRoot = XamlRoot,

			// ダイアログはページの外(ポップアップ)へ載るため、ページのテーマを引き継がない。明示的に合わせないと、アプリの見た目と異なるテーマで出る。
			RequestedTheme = ActualTheme,
			Title = Loc.Get("DeleteTagDialogTitle"),
			Content = string.Format(Loc.Get("DeleteTagDialogBody"), name),
			PrimaryButtonText = Loc.Get("DialogDelete"),
			CloseButtonText = Loc.Get("DialogCancel"),

			// 誤って Enter で消してしまわないよう、既定のボタンはキャンセル側に置く。
			DefaultButton = ContentDialogButton.Close,
		};

		if (await dialog.ShowAsync() == ContentDialogResult.Primary)
		{
			await ViewModel.DeleteTagAsync(name);
		}
	}




	/// <summary>
	/// タグダイアログが開いたとき、タグ名の入力欄へ焦点を移す。開いてすぐ名前を打ち始められるようにする。
	/// </summary>
	private void TagDialog_Opened(ContentDialog sender, ContentDialogOpenedEventArgs args)
	{
		TagNameBox.Focus(FocusState.Programmatic);
	}




	/// <summary>
	/// タグダイアログのタグ名の入力が変わったとき、確定できる状態かどうかを判じ直す。
	/// </summary>
	private void TagName_Changed(object sender, TextChangedEventArgs e)
	{
		SyncTagDialogState();
	}




	/// <summary>
	/// タグダイアログの軽量タグの指定が切り替わったとき、注釈欄の要否と確定できる状態を判じ直す。
	/// </summary>
	private void TagLightweight_Changed(object sender, RoutedEventArgs e)
	{
		SyncTagDialogState();
	}




	/// <summary>
	/// タグダイアログの見た目と確定の可否を、今の入力に合わせる。軽量タグは注釈も署名も記録できないため、選ばれている間は注釈欄とタグの作者の表示を畳んで、書いても残らないという食い違いを起こさせない。注釈付きタグでは署名に使われる身元を掲げ、未設定のときは付ける前にその旨を示す。注釈は省いてよく、空のまま注釈付きタグを作れば、貼った人と日時だけを刻む(git tag -a -m "" と同じ)。名前の無いタグと、既にある名前のタグは作れないため、そのどちらでもなくなるまで確定させない。重なりは打ち込んだ端から示し、押してから失敗に気づかせない。
	/// </summary>
	private void SyncTagDialogState()
	{
		bool annotated = TagLightweightCheck.IsChecked != true;
		TagMessageBox.Visibility = annotated ? Visibility.Visible : Visibility.Collapsed;

		// 身元を読めたときはその人を、読めなかったときは未設定の警告を、どちらか一方だけ出す。
		TagIdentityNotice.Text = ViewModel.TagIdentityText;
		TagIdentityNotice.Visibility = annotated && TagIdentityNotice.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
		TagIdentityMissingNotice.Text = ViewModel.TagIdentityMissingText;
		TagIdentityMissingNotice.Visibility = annotated && TagIdentityMissingNotice.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

		var name = TagNameBox.Text.Trim();
		bool duplicate = name.Length > 0 && existingTagNames.Contains(name);

		TagErrorNotice.Text = duplicate ? ShellViewModel.DescribeTagCreationFailure(TagResult.AlreadyExists, name) : string.Empty;
		TagErrorNotice.Visibility = duplicate ? Visibility.Visible : Visibility.Collapsed;
		TagDialog.IsPrimaryButtonEnabled = name.Length > 0 && !duplicate;
	}




	/// <summary>
	/// ブランチを作るダイアログを開く。入力欄は前回の内容を持ち越さないよう開くたびに初期化し、どのコミットを指すブランチなのかも併せて示す。既にあるローカルブランチ名を先に集めておき、打ち込んでいる最中に重なりを知らせられるようにする。ブランチを作る実行そのものは <see cref="BranchDialog_PrimaryButtonClick"/> が担い、失敗したときはダイアログを閉じずに理由を示す。
	/// </summary>
	/// <param name="commit">ブランチが指す対象のコミット。</param>
	private async Task ShowBranchDialogAsync(CommitInfo commit)
	{
		branchTarget = commit;

		existingBranchNames.Clear();
		foreach (var name in await ViewModel.LoadBranchNamesAsync())
		{
			existingBranchNames.Add(name);
		}

		BranchTargetNotice.Text = $"{commit.ShortSha}  {commit.MessageShort}";
		BranchNameBox.Text = string.Empty;
		SyncBranchDialogState();

		// ダイアログはページの外(ポップアップ)へ載るため、ページのテーマを引き継がない。明示的に合わせないと、アプリの見た目と異なるテーマで出る。
		BranchDialog.XamlRoot = XamlRoot;
		BranchDialog.RequestedTheme = ActualTheme;

		await BranchDialog.ShowAsync();
	}




	/// <summary>
	/// ブランチダイアログの「作成」が押されたとき、対象のコミットを指すブランチを作る。作ったブランチへの切り替えは行わない。失敗したらダイアログを閉じるのを取り消し、理由をその場に示して名前を直せるようにする。ダイアログが閉じてしまうと、失敗はステータスバーの一行だけになって見落とされるため、押した場所で知らせる。書き込みを待つ間ダイアログを閉じさせないよう、判断が済むまで確定を保留する。
	/// </summary>
	private async void BranchDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
	{
		if (branchTarget is not CommitInfo commit)
		{
			return;
		}

		var deferral = args.GetDeferral();

		var name = BranchNameBox.Text.Trim();

		var result = await ViewModel.CreateBranchAsync(commit, name);
		if (result != BranchResult.Success)
		{
			args.Cancel = true;

			// 打ち込んだ時点では見えていなかった重なり(集めた後に他所で作られたブランチ等)も、以後は打ち込んだ端から弾けるようにする。
			if (result == BranchResult.AlreadyExists)
			{
				existingBranchNames.Add(name);
			}

			BranchErrorNotice.Text = ShellViewModel.DescribeBranchCreationFailure(result, name);
			BranchErrorNotice.Visibility = Visibility.Visible;
		}

		deferral.Complete();
	}




	/// <summary>
	/// ブランチダイアログが開いたとき、ブランチ名の入力欄へ焦点を移す。開いてすぐ名前を打ち始められるようにする。
	/// </summary>
	private void BranchDialog_Opened(ContentDialog sender, ContentDialogOpenedEventArgs args)
	{
		BranchNameBox.Focus(FocusState.Programmatic);
	}




	/// <summary>
	/// ブランチダイアログのブランチ名の入力が変わったとき、確定できる状態かどうかを判じ直す。
	/// </summary>
	private void BranchName_Changed(object sender, TextChangedEventArgs e)
	{
		SyncBranchDialogState();
	}




	/// <summary>
	/// ブランチダイアログの見た目と確定の可否を、今の入力に合わせる。名前の無いブランチと、既にある名前のブランチは作れないため、そのどちらでもなくなるまで確定させない。重なりは打ち込んだ端から示し、押してから失敗に気づかせない。
	/// </summary>
	private void SyncBranchDialogState()
	{
		var name = BranchNameBox.Text.Trim();
		bool duplicate = name.Length > 0 && existingBranchNames.Contains(name);

		BranchErrorNotice.Text = duplicate ? ShellViewModel.DescribeBranchCreationFailure(BranchResult.AlreadyExists, name) : string.Empty;
		BranchErrorNotice.Visibility = duplicate ? Visibility.Visible : Visibility.Collapsed;
		BranchDialog.IsPrimaryButtonEnabled = name.Length > 0 && !duplicate;
	}




	/// <summary>
	/// フォルダーツリーの右クリックメニューを開く直前に、「アプリで開く」の中身を対象フォルダー向けに組み立て、対象フォルダーが既にお気に入り登録済みなら「お気に入りに追加」項目を無効にする。「エクスプローラーで開く」「ターミナルで開く」には開き先アプリ自身のアイコンを掲げる。
	/// </summary>
	private void TreeItemMenu_Opening(object sender, object e)
	{
		if (sender is not MenuFlyout flyout || flyout.Target is not FrameworkElement element || element.DataContext is not DirectoryNodeViewModel node)
		{
			return;
		}

		foreach (var item in flyout.Items)
		{
			switch (item)
			{
				case MenuFlyoutSubItem subItem when subItem.Tag as string == "openWith":
					PopulateOpenWithItems(subItem.Items, node.FullPath, !node.IsPlaceholder);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "addFavorite":
					menuItem.IsEnabled = !ViewModel.IsFavorite(node.FullPath);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "explorer":
					ApplyAppIcon(menuItem, ExplorerIconReference);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "terminal":
					ApplyAppIcon(menuItem, terminalIconReference);
					break;
			}
		}
	}




	/// <summary>
	/// フォルダーツリーの項目を、その右クリックメニューの「新しいウィンドウで開く」で新しいウィンドウに開く。
	/// </summary>
	private void TreeItem_OpenInNewWindow_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is DirectoryNodeViewModel node && !node.IsPlaceholder)
		{
			OpenInNewWindow(node.FullPath);
		}
	}




	/// <summary>
	/// フォルダーツリーの項目を、その右クリックメニューの「エクスプローラーで開く」で開く。
	/// </summary>
	private void TreeItem_OpenInExplorer_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is DirectoryNodeViewModel node && !node.IsPlaceholder)
		{
			OpenInExplorer(node.FullPath);
		}
	}




	/// <summary>
	/// フォルダーツリーの項目を、その右クリックメニューの「ターミナルで開く」でターミナルの作業ディレクトリとして開く。
	/// </summary>
	private void TreeItem_OpenInTerminal_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is DirectoryNodeViewModel node && !node.IsPlaceholder)
		{
			OpenInTerminal(node.FullPath);
		}
	}




	/// <summary>
	/// フォルダーツリーの項目のフルパスを、その右クリックメニューの「パスのコピー」でクリップボードへコピーする。
	/// </summary>
	private void TreeItem_CopyPath_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is DirectoryNodeViewModel node && !node.IsPlaceholder)
		{
			CopyPath(node.FullPath);
		}
	}




	/// <summary>
	/// フォルダーツリーの項目のフォルダー名を、その右クリックメニューの「フォルダー名のコピー」でクリップボードへコピーする。
	/// </summary>
	private void TreeItem_CopyName_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is DirectoryNodeViewModel node && !node.IsPlaceholder)
		{
			CopyName(node.FullPath);
		}
	}




	/// <summary>
	/// フォルダーツリーの項目を、その右クリックメニューの「お気に入りに追加」でお気に入りへ加える。
	/// </summary>
	private void TreeItem_AddFavorite_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is DirectoryNodeViewModel node && !node.IsPlaceholder)
		{
			ViewModel.AddPathToFavorites(node.FullPath);
		}
	}




	/// <summary>
	/// お気に入り項目の右クリックメニューを開く直前に、「アプリで開く」の中身を対象フォルダー向けに組み立てる。「エクスプローラーで開く」「ターミナルで開く」には開き先アプリ自身のアイコンを掲げる。
	/// </summary>
	private void FavoriteMenu_Opening(object sender, object e)
	{
		if (sender is not MenuFlyout flyout || flyout.Target is not FrameworkElement element || element.DataContext is not FavoriteItem favorite)
		{
			return;
		}

		foreach (var item in flyout.Items)
		{
			switch (item)
			{
				case MenuFlyoutSubItem subItem when subItem.Tag as string == "openWith":
					PopulateOpenWithItems(subItem.Items, favorite.FullPath, true);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "explorer":
					ApplyAppIcon(menuItem, ExplorerIconReference);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "terminal":
					ApplyAppIcon(menuItem, terminalIconReference);
					break;
			}
		}
	}




	/// <summary>
	/// お気に入り項目を、その右クリックメニューの「新しいウィンドウで開く」で新しいウィンドウに開く。
	/// </summary>
	private void Favorite_OpenInNewWindow_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is FavoriteItem favorite)
		{
			OpenInNewWindow(favorite.FullPath);
		}
	}




	/// <summary>
	/// お気に入り項目を、その右クリックメニューの「エクスプローラーで開く」で開く。
	/// </summary>
	private void Favorite_OpenInExplorer_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is FavoriteItem favorite)
		{
			OpenInExplorer(favorite.FullPath);
		}
	}




	/// <summary>
	/// お気に入り項目を、その右クリックメニューの「ターミナルで開く」でターミナルの作業ディレクトリとして開く。
	/// </summary>
	private void Favorite_OpenInTerminal_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is FavoriteItem favorite)
		{
			OpenInTerminal(favorite.FullPath);
		}
	}




	/// <summary>
	/// お気に入り項目のフルパスを、その右クリックメニューの「パスのコピー」でクリップボードへコピーする。
	/// </summary>
	private void Favorite_CopyPath_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is FavoriteItem favorite)
		{
			CopyPath(favorite.FullPath);
		}
	}




	/// <summary>
	/// お気に入り項目のフォルダー名を、その右クリックメニューの「フォルダー名のコピー」でクリップボードへコピーする。
	/// </summary>
	private void Favorite_CopyName_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is FavoriteItem favorite)
		{
			CopyName(favorite.FullPath);
		}
	}




	/// <summary>
	/// お気に入り項目を、その右クリックメニューの「お気に入りから削除」で一覧から取り除く。
	/// </summary>
	private void Favorite_Remove_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is FavoriteItem favorite)
		{
			ViewModel.RemoveFavorite(favorite);
		}
	}




	/// <summary>
	/// お気に入りツリーのノードの右クリックメニューを開く直前に、「アプリで開く」の中身を対象フォルダー向けに組み立てる。「エクスプローラーで開く」「ターミナルで開く」には開き先アプリ自身のアイコンを掲げる。「お気に入りから削除」は登録済みのノードだけの操作のため、パスの枝分かれから合成したまとめノードでは区切りごと隠す。「この配下をすべて展開」は子の無いノードでは押せないようにする。
	/// </summary>
	private void FavoriteTreeMenu_Opening(object sender, object e)
	{
		if (sender is not MenuFlyout flyout || flyout.Target is not FrameworkElement element || element.DataContext is not TreeViewNode { Content: FavoriteNodeViewModel node })
		{
			return;
		}

		foreach (var item in flyout.Items)
		{
			switch (item)
			{
				case MenuFlyoutSubItem subItem when subItem.Tag as string == "openWith":
					PopulateOpenWithItems(subItem.Items, node.FullPath, true);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "explorer":
					ApplyAppIcon(menuItem, ExplorerIconReference);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "terminal":
					ApplyAppIcon(menuItem, terminalIconReference);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "removeFavorite":
					menuItem.Visibility = node.IsGroup ? Visibility.Collapsed : Visibility.Visible;
					break;

				case MenuFlyoutSeparator separator when separator.Tag as string == "removeFavoriteSeparator":
					separator.Visibility = node.IsGroup ? Visibility.Collapsed : Visibility.Visible;
					break;
			}
		}
	}




	/// <summary>
	/// お気に入りツリーのノードを、その右クリックメニューの「新しいウィンドウで開く」で新しいウィンドウに開く。
	/// </summary>
	private void FavoriteTree_OpenInNewWindow_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is TreeViewNode { Content: FavoriteNodeViewModel node })
		{
			OpenInNewWindow(node.FullPath);
		}
	}




	/// <summary>
	/// お気に入りツリーのノードを、その右クリックメニューの「エクスプローラーで開く」で開く。
	/// </summary>
	private void FavoriteTree_OpenInExplorer_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is TreeViewNode { Content: FavoriteNodeViewModel node })
		{
			OpenInExplorer(node.FullPath);
		}
	}




	/// <summary>
	/// お気に入りツリーのノードを、その右クリックメニューの「ターミナルで開く」でターミナルの作業ディレクトリとして開く。
	/// </summary>
	private void FavoriteTree_OpenInTerminal_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is TreeViewNode { Content: FavoriteNodeViewModel node })
		{
			OpenInTerminal(node.FullPath);
		}
	}




	/// <summary>
	/// お気に入りツリーのノードのフルパスを、その右クリックメニューの「パスのコピー」でクリップボードへコピーする。
	/// </summary>
	private void FavoriteTree_CopyPath_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is TreeViewNode { Content: FavoriteNodeViewModel node })
		{
			CopyPath(node.FullPath);
		}
	}




	/// <summary>
	/// お気に入りツリーのノードのフォルダー名を、その右クリックメニューの「フォルダー名のコピー」でクリップボードへコピーする。
	/// </summary>
	private void FavoriteTree_CopyName_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is TreeViewNode { Content: FavoriteNodeViewModel node })
		{
			CopyName(node.FullPath);
		}
	}




	/// <summary>
	/// お気に入りツリーのノードが表すお気に入りを、その右クリックメニューの「お気に入りから削除」で一覧から取り除く。まとめノードには対応するお気に入りが無いため何もしない。
	/// </summary>
	private void FavoriteTree_Remove_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is TreeViewNode { Content: FavoriteNodeViewModel node } && node.Favorite is FavoriteItem favorite)
		{
			ViewModel.RemoveFavorite(favorite);
		}
	}




	/// <summary>
	/// 履歴項目の右クリックメニューを開く直前に、「アプリで開く」の中身を対象フォルダー向けに組み立てる。「エクスプローラーで開く」「ターミナルで開く」には開き先アプリ自身のアイコンを掲げる。
	/// </summary>
	private void HistoryMenu_Opening(object sender, object e)
	{
		if (sender is not MenuFlyout flyout || flyout.Target is not FrameworkElement element || element.DataContext is not HistoryItem history)
		{
			return;
		}

		foreach (var item in flyout.Items)
		{
			switch (item)
			{
				case MenuFlyoutSubItem subItem when subItem.Tag as string == "openWith":
					PopulateOpenWithItems(subItem.Items, history.FullPath, true);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "explorer":
					ApplyAppIcon(menuItem, ExplorerIconReference);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "terminal":
					ApplyAppIcon(menuItem, terminalIconReference);
					break;
			}
		}
	}




	/// <summary>
	/// 履歴項目を、その右クリックメニューの「新しいウィンドウで開く」で新しいウィンドウに開く。
	/// </summary>
	private void History_OpenInNewWindow_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is HistoryItem history)
		{
			OpenInNewWindow(history.FullPath);
		}
	}




	/// <summary>
	/// 履歴項目を、その右クリックメニューの「エクスプローラーで開く」で開く。
	/// </summary>
	private void History_OpenInExplorer_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is HistoryItem history)
		{
			OpenInExplorer(history.FullPath);
		}
	}




	/// <summary>
	/// 履歴項目を、その右クリックメニューの「ターミナルで開く」でターミナルの作業ディレクトリとして開く。
	/// </summary>
	private void History_OpenInTerminal_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is HistoryItem history)
		{
			OpenInTerminal(history.FullPath);
		}
	}




	/// <summary>
	/// 履歴項目のフルパスを、その右クリックメニューの「パスのコピー」でクリップボードへコピーする。
	/// </summary>
	private void History_CopyPath_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is HistoryItem history)
		{
			CopyPath(history.FullPath);
		}
	}




	/// <summary>
	/// 履歴項目のフォルダー名を、その右クリックメニューの「フォルダー名のコピー」でクリップボードへコピーする。
	/// </summary>
	private void History_CopyName_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is HistoryItem history)
		{
			CopyName(history.FullPath);
		}
	}




	/// <summary>
	/// 履歴項目を、その右クリックメニューの「お気に入りに追加」でお気に入りへ加える。
	/// </summary>
	private void History_AddFavorite_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is HistoryItem history)
		{
			ViewModel.AddPathToFavorites(history.FullPath);
		}
	}




	/// <summary>
	/// 履歴項目を、その右クリックメニューの「履歴から削除」で一覧から取り除く。
	/// </summary>
	private void History_Remove_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is HistoryItem history)
		{
			ViewModel.RemoveHistory(history);
		}
	}




	/// <summary>
	/// 場所の項目の右クリックメニューを開く直前に、「アプリで開く」の中身を対象フォルダー向けに組み立てる。「エクスプローラーで開く」「ターミナルで開く」には開き先アプリ自身のアイコンを掲げる。
	/// </summary>
	private void PlaceMenu_Opening(object sender, object e)
	{
		if (sender is not MenuFlyout flyout || flyout.Target is not FrameworkElement element || element.DataContext is not PlaceItem place)
		{
			return;
		}

		// ごみ箱は実体のあるフォルダーを持たないため、作業ディレクトリとして辿る操作もパスを渡して開く操作も成り立たない。新しいウィンドウで開くこと自体はできるが、フォルダーを開く操作として揃えて畳む。エクスプローラーだけはごみ箱そのものを開けるため残す。
		var isRecycleBin = ViewModel.IsRecycleBinPath(place.FullPath);

		foreach (var item in flyout.Items)
		{
			switch (item)
			{
				case MenuFlyoutSubItem subItem when subItem.Tag as string == "openWith":
					subItem.Visibility = ToVisibility(!isRecycleBin);
					if (!isRecycleBin)
					{
						PopulateOpenWithItems(subItem.Items, place.FullPath, true);
					}

					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "explorer":
					ApplyAppIcon(menuItem, ExplorerIconReference);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "terminal":
					menuItem.Visibility = ToVisibility(!isRecycleBin);
					ApplyAppIcon(menuItem, terminalIconReference);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "copyPath":
					menuItem.Visibility = ToVisibility(!isRecycleBin);
					break;

				case MenuFlyoutItem menuItem when menuItem.Tag as string == "copyName":
					menuItem.Visibility = ToVisibility(!isRecycleBin);
					break;
			}
		}
	}




	/// <summary>
	/// 場所の項目を、その右クリックメニューの「新しいウィンドウで開く」で新しいウィンドウに開く。
	/// </summary>
	private void Place_OpenInNewWindow_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is PlaceItem place)
		{
			OpenInNewWindow(place.FullPath);
		}
	}




	/// <summary>
	/// 場所の項目を、その右クリックメニューの「エクスプローラーで開く」で開く。
	/// </summary>
	private void Place_OpenInExplorer_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is PlaceItem place)
		{
			OpenInExplorer(place.FullPath);
		}
	}




	/// <summary>
	/// 場所の項目を、その右クリックメニューの「ターミナルで開く」でターミナルの作業ディレクトリとして開く。
	/// </summary>
	private void Place_OpenInTerminal_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is PlaceItem place)
		{
			OpenInTerminal(place.FullPath);
		}
	}




	/// <summary>
	/// 場所の項目のフルパスを、その右クリックメニューの「パスのコピー」でクリップボードへコピーする。
	/// </summary>
	private void Place_CopyPath_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is PlaceItem place)
		{
			CopyPath(place.FullPath);
		}
	}




	/// <summary>
	/// 場所の項目のフォルダー名を、その右クリックメニューの「フォルダー名のコピー」でクリップボードへコピーする。
	/// </summary>
	private void Place_CopyName_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is PlaceItem place)
		{
			CopyName(place.FullPath);
		}
	}




	/// <summary>
	/// 場所の項目を、その右クリックメニューの「お気に入りに追加」でお気に入りへ加える。
	/// </summary>
	private void Place_AddFavorite_Click(object sender, RoutedEventArgs e)
	{
		if ((sender as FrameworkElement)?.DataContext is PlaceItem place)
		{
			ViewModel.AddPathToFavorites(place.FullPath);
		}
	}




	/// <summary>
	/// ファイル一覧の空欄用の右クリックメニューを開く直前に、メニュー自身を控え、項目の選択を解除し、「アプリで開く」の中身を現在地向けに組み立て、現在地が実在フォルダーを指していないときは各項目を無効にする。このメニューは項目の上ではなく空欄の右クリックで開くため、選択があれば解除して、働きかける先が現在地のフォルダーであることと選択の見た目を揃える。「新規フォルダー」「ターミナルで開く」「アプリで開く」「フォルダのパスをコピー」「並べ替え」はいずれも現在地のフォルダーを対象とするため、同じ条件で有効・無効を切り替える。「ターミナルで開く」には開き先アプリ自身のアイコンを掲げる。
	/// </summary>
	private void FilesMenu_Opening(object sender, object e)
	{
		if (sender is not CommandBarFlyout flyout)
		{
			return;
		}

		filesEmptyMenuFlyout = flyout;

		// このメニューは空欄の右クリックで開く。項目に働きかけるものではないため、選択があれば全て解除する。
		ClearFileSelection();

		var recycleBin = ViewModel.IsRecycleBin;
		var enabled = ViewModel.CanCreateFolderHere();

		// 貼り付けを上段のアイコンに、残りを下段に置くため、対象は両方の列にまたがる。Tag を頼りに、どちらの列に属していても同じ手当てを施す。ごみ箱では現在地に物を置いたり開いたりできないため、それらの項目は畳んでごみ箱固有の操作だけを残す。
		void Apply(IEnumerable<ICommandBarElement> commands)
		{
			foreach (var command in commands)
			{
				// 仕切りは項目の塊を分けるためのもの。ごみ箱では分けるべき塊が並び替えの一つしか残らないため、仕切り自体を畳んで線だけが並ぶのを防ぐ。
				if (command is AppBarSeparator separator)
				{
					separator.Visibility = ToVisibility(!recycleBin);
					continue;
				}

				if (command is not AppBarButton button)
				{
					continue;
				}

				switch (button.Tag as string)
				{
					case "paste":
						button.Visibility = ToVisibility(!recycleBin);
						button.IsEnabled = ViewModel.CanPasteHere();
						break;

					case "emptyRecycleBin":
						button.Visibility = ToVisibility(recycleBin);
						button.IsEnabled = ViewModel.CanEmptyRecycleBin();
						break;

					case "newFolder":
						button.Visibility = ToVisibility(!recycleBin);
						button.IsEnabled = enabled;
						break;

					case "terminal":
						button.Visibility = ToVisibility(!recycleBin);
						button.IsEnabled = enabled;
						ApplyAppIcon(button, terminalIconReference);
						break;

					case "newWindow":
						// ごみ箱も現在地として開けるため、ここは畳まずに残す。新しいウィンドウで開くのは読み取りだけの操作のため、フォルダーへ書き込めるかどうか(enabled)ではなく現在地が定まっているかで押せるかを判ずる。
						button.IsEnabled = ViewModel.CurrentPath.Length > 0;
						break;

					case "openWith":
						button.Visibility = ToVisibility(!recycleBin);
						button.IsEnabled = enabled;
						if (button.Flyout is MenuFlyout openWith)
						{
							PopulateOpenWithItems(openWith.Items, ViewModel.CurrentPath, enabled, flyout);
						}

						break;

					case "copyFolderPath":
						button.Visibility = ToVisibility(!recycleBin);
						button.IsEnabled = enabled;
						break;

					case "copyFolderName":
						button.Visibility = ToVisibility(!recycleBin);
						button.IsEnabled = enabled;
						break;

					case "sort":
						// 並び替えはごみ箱でも意味を持つ。掲げる列に合わせて中身を出し分けるのは SyncSortMenu に任せる。
						button.IsEnabled = enabled || recycleBin;
						break;
				}
			}
		}

		Apply(flyout.PrimaryCommands);
		Apply(flyout.SecondaryCommands);

		// 隠し属性でごみ箱の項目が絞られることはないため、その切り替えはごみ箱では畳む。
		ShowHiddenToggle.Visibility = ToVisibility(!recycleBin);

		// チェックの表示を現在の設定に合わせる。切り替えは Click(または同じ設定を操るショートカット)で行うため、ここでは表示の同期だけを行う。
		ShowHiddenToggle.IsChecked = ViewModel.ShowHiddenFiles;

		// 並び替えサブメニューの各項目へラベルと現在の並びのチェックを写す。切り替えは各項目の Click で行うため、ここでは表示の同期だけを行う。
		SyncSortMenu();
	}




	/// <summary>
	/// ファイル一覧の右クリックメニューの「隠しファイルを表示」で、隠しファイル・隠しフォルダーの表示を切り替える。<see cref="AppBarToggleButton"/> はクリックで先にチェック状態が反転するため、反転後の状態をそのまま設定として渡す。
	/// </summary>
	private void ShowHidden_Click(object sender, RoutedEventArgs e)
	{
		if (sender is AppBarToggleButton item)
		{
			ViewModel.SetShowHiddenFiles(item.IsChecked == true);
		}
	}




	/// <summary>
	/// ファイル専用ツールバーの「隠しファイルを表示」で、隠しファイル・隠しフォルダーの表示を切り替える。<see cref="ToggleButton"/> はクリックで先にチェック状態が反転するため、反転後の状態をそのまま設定として渡す。
	/// </summary>
	private void ToolbarShowHidden_Click(object sender, RoutedEventArgs e)
	{
		if (sender is ToggleButton toggle)
		{
			ViewModel.SetShowHiddenFiles(toggle.IsChecked == true);
		}
	}




	/// <summary>
	/// ファイル専用ツールバーの「フォルダーを先頭に表示」で、フォルダーをファイルより先頭にまとめる並びとフォルダーとファイルを混ぜる並びを切り替える。<see cref="ToggleButton"/> はクリックで先にチェック状態が反転するため、反転後の状態をそのまま設定として渡す。
	/// </summary>
	private void ToolbarFoldersFirst_Click(object sender, RoutedEventArgs e)
	{
		if (sender is ToggleButton toggle)
		{
			ViewModel.SetSortFoldersFirst(toggle.IsChecked == true);
		}
	}




	/// <summary>
	/// ページ全体のキー入力を監視し、Ctrl+Shift+. で隠しファイル・隠しフォルダーの表示を切り替える。ピリオドキーは <see cref="Windows.System.VirtualKey"/> に名前付きの値が無いため、キーコード(VK_OEM_PERIOD = 190)で判定する。修飾キーの押下状態は現在のスレッドのキー状態から読み取る。
	/// </summary>
	private void OnPageKeyDown(object sender, KeyRoutedEventArgs e)
	{
		if ((int)e.Key != 190)
		{
			return;
		}

		var ctrl = (Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control) & Windows.UI.Core.CoreVirtualKeyStates.Down) == Windows.UI.Core.CoreVirtualKeyStates.Down;
		var shift = (Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift) & Windows.UI.Core.CoreVirtualKeyStates.Down) == Windows.UI.Core.CoreVirtualKeyStates.Down;
		if (ctrl && shift)
		{
			e.Handled = true;
			ViewModel.SetShowHiddenFiles(!ViewModel.ShowHiddenFiles);
		}
	}




	/// <summary>
	/// ファイル一覧の空きスペースを押したとき、一覧へフォーカスを移し、マウスの左ボタンなら矩形選択の追跡を始める。空きスペースのクリックでは既定では一覧がフォーカスを受け取らず、上下キーでの選択移動やキーボードショートカットが効かない。スクロールバー上の押下はスクロール操作に委ねるため素通しする。項目上の押下は、右クリックメニューの出し分けと同じ境界で振り分ける。ラベル(アイコン・名前・日時・サイズ)や選択中の行の全面に触れた押下はクリック選択などを項目に任せつつ、項目ドラッグの開始待ちとして控える(ドラッグ自体はしきい値超えでゴーストの代理要素から始める)。非選択の行のラベル外(行の地)はエクスプローラーに合わせて空欄として扱い、矩形選択の起点にする。ラベルとの接触の判定は <see cref="IsRowChrome"/> に依る。行の地の空欄扱いと矩形選択・項目ドラッグはエクスプローラーに合わせてマウスの左ボタンに限り、タッチのドラッグはスクロールに、タッチ・ペンの項目操作は行全体のまま残す。追跡はまず保留状態で始め、しきい値を超えて動いたときだけ矩形選択へ移すことで、ただのクリックと区別する。矩形選択ではポインタを捕まえて以降の入力を一覧へ集めるため、項目側でクリック選択が始まることはない。
	/// </summary>
	private void FilesView_PointerPressed(object sender, PointerRoutedEventArgs e)
	{
		// 押下ごとに項目ドラッグの開始待ちを仕切り直す。項目上の解放は項目側で処理済みになり、こちらの解放処理へ届かず開始待ちが残ることがある。残したまま次の押下を振り分けると、空欄からの矩形選択のつもりの操作を過去の項目のドラッグが乗っ取ってしまう。
		ResetItemDragTracking();

		var node = e.OriginalSource as DependencyObject;
		while (node is not null and not SelectorItem and not ScrollBar and not ButtonBase)
		{
			node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node);
		}

		// 一覧の末尾の案内のボタン上の押下は、ボタンのクリックに委ねるため素通しする。ここでポインタを捕まえると、ボタンがクリックを受け取れない。
		if (node is ScrollBar or ButtonBase)
		{
			return;
		}

		var point = e.GetCurrentPoint(FilesView);
		var isLeftMouse = e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse && point.Properties.IsLeftButtonPressed;

		if (node is SelectorItem item)
		{
			if (!isLeftMouse || item.IsSelected || !IsRowChrome(e.OriginalSource as DependencyObject, item))
			{
				// 項目に委ねる左押下(ラベル上、または選択中の行)は項目ドラッグの候補として控える。しきい値を超えて動いたらゴーストの代理要素からドラッグを始める。クリック選択などの既定動作はそのまま項目に任せる。名前編集欄の中のドラッグは文字選択のための、名前編集中の行のドラッグは編集の確定と競合するものなので、いずれも候補にしない。
				if (isLeftMouse && !itemDragInFlight && item.Content is FileSystemEntry pressedEntry && !pressedEntry.IsEditing && !IsWithinTextBox(e.OriginalSource as DependencyObject, item))
				{
					itemDragPending = true;
					itemDragPointerId = e.Pointer.PointerId;
					itemDragPressViewport = point.Position;
					itemDragPressedEntry = pressedEntry;

					// ドラッグが始まる場合に備え、ゴーストに使うアイコンの解決を先に温めておく。しきい値を超えるまでの間に貯まれば、ゴーストの初回から実物のアイコンが出る。
					_ = IconCache.GetAsync(pressedEntry, GhostIconPixelSize());
				}

				return;
			}

			// 空欄扱いに決めた押下は、項目ではなく一覧へフォーカスを移す。項目が押下時にポインタを捕まえていると続く一覧側の捕獲が失敗するため、先に手放させる。項目側は捕獲の喪失を受けて押下状態を片付ける。
			FilesView.Focus(FocusState.Pointer);
			item.ReleasePointerCaptures();
		}
		else
		{
			FilesView.Focus(FocusState.Pointer);

			if (!isLeftMouse)
			{
				return;
			}
		}

		// ポインタを一覧の外へ出してもドラッグを追い続けられるよう、ポインタを捕まえる。捕まえられなかったときは矩形選択を始めない。
		if (!FilesView.CapturePointer(e.Pointer))
		{
			return;
		}

		marqueePending = true;
		marqueePointerId = e.Pointer.PointerId;
		marqueePressViewport = point.Position;
		marqueeLastViewport = point.Position;
		marqueeHasRowAnchor = TryGetCellMetrics(out var metrics);
		marqueeAnchorRow = marqueeHasRowAnchor ? metrics.ReferenceRow + ((point.Position.Y - metrics.ReferenceTop) / metrics.RowPitch) : 0;
		marqueeAdditive = (e.KeyModifiers & (Windows.System.VirtualKeyModifiers.Control | Windows.System.VirtualKeyModifiers.Shift)) != 0;
	}




	/// <summary>
	/// ポインタが動いたとき、追跡中の状態に応じて処理を振り分ける。項目ドラッグの開始待ちなら、しきい値を超えた時点でゴーストの代理要素からドラッグを始める。矩形選択の追跡中なら矩形と選択を更新する。いずれも押しただけの保留状態では、しきい値を超えるまで何もせずただのクリックと区別する。
	/// </summary>
	private void FilesView_PointerMoved(object sender, PointerRoutedEventArgs e)
	{
		if (itemDragPending && e.Pointer.PointerId == itemDragPointerId)
		{
			var point = e.GetCurrentPoint(FilesView);

			// ボタンが離れているのに開始待ちが残っていたら片付ける。解放が別の場所で起きた(捕獲喪失等)後のホバー移動での誤発火を防ぐ。
			if (!point.Properties.IsLeftButtonPressed)
			{
				ResetItemDragTracking();
				return;
			}

			if (Math.Abs(point.Position.X - itemDragPressViewport.X) < MarqueeDragThreshold
				&& Math.Abs(point.Position.Y - itemDragPressViewport.Y) < MarqueeDragThreshold)
			{
				return;
			}

			var pressedEntry = itemDragPressedEntry;
			ResetItemDragTracking();

			if (pressedEntry is not null)
			{
				BeginItemDrag(e, pressedEntry);
			}

			return;
		}

		if ((!marqueePending && !marqueeActive) || e.Pointer.PointerId != marqueePointerId)
		{
			return;
		}

		marqueeLastViewport = e.GetCurrentPoint(FilesView).Position;

		if (marqueePending)
		{
			if (Math.Abs(marqueeLastViewport.X - marqueePressViewport.X) < MarqueeDragThreshold
				&& Math.Abs(marqueeLastViewport.Y - marqueePressViewport.Y) < MarqueeDragThreshold)
			{
				return;
			}

			BeginMarquee();
		}

		UpdateMarquee();
	}




	/// <summary>
	/// 矩形選択の追跡中にポインタが離されたとき、追跡を終える。しきい値を超えないまま離されたらそれは空欄のただのクリックのため、エクスプローラーに合わせて選択を解除する。ただし Ctrl・Shift を押しながらの空欄クリックは、追加選択の下地を消してしまわないよう選択を保つ。
	/// </summary>
	private void FilesView_PointerReleased(object sender, PointerRoutedEventArgs e)
	{
		// しきい値を超えないまま離された項目ドラッグの開始待ちは、ただのクリックとして片付ける。クリックそのものの処理(選択など)は項目に任せてある。
		if (itemDragPending && e.Pointer.PointerId == itemDragPointerId)
		{
			ResetItemDragTracking();
		}

		if ((!marqueePending && !marqueeActive) || e.Pointer.PointerId != marqueePointerId)
		{
			return;
		}

		var wasClick = marqueePending;
		var keepSelection = marqueeAdditive;
		EndMarquee();
		FilesView.ReleasePointerCapture(e.Pointer);

		if (wasClick)
		{
			if (!keepSelection)
			{
				ClearFileSelection();
			}
		}
		else
		{
			e.Handled = true;
		}
	}




	/// <summary>
	/// 追跡中にポインタの捕捉を失ったとき、追跡を打ち切る。自前の解放でもこのイベントは届くが、後始末は冪等のため差し支えない。項目ドラッグの開始待ちは、届かない経路(項目側で処理済みになる等)があってもポインタ移動時のボタン状態の確認で拾われるため、ここでの片付けは早道にすぎない。
	/// </summary>
	private void FilesView_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
	{
		if (itemDragPending && e.Pointer.PointerId == itemDragPointerId)
		{
			ResetItemDragTracking();
		}

		if ((marqueePending || marqueeActive) && e.Pointer.PointerId == marqueePointerId)
		{
			EndMarquee();
		}
	}




	/// <summary>
	/// 追跡中にポインタ入力が取り消されたとき、追跡を打ち切る。
	/// </summary>
	private void FilesView_PointerCanceled(object sender, PointerRoutedEventArgs e)
	{
		if (itemDragPending && e.Pointer.PointerId == itemDragPointerId)
		{
			ResetItemDragTracking();
		}

		if ((marqueePending || marqueeActive) && e.Pointer.PointerId == marqueePointerId)
		{
			EndMarquee();
		}
	}




	/// <summary>
	/// 矩形選択を始める。通常のドラッグは選択を引き直すためまず全解除し、追加選択(Ctrl・Shift)ではその時点の選択を控えて矩形の外でも保つ。矩形を可視化し、上下端の自動スクロールを回すタイマーを起こす。
	/// </summary>
	private void BeginMarquee()
	{
		marqueePending = false;
		marqueeActive = true;
		marqueePrevRanges = [];
		marqueeBaseSelection.Clear();

		if (marqueeAdditive)
		{
			foreach (var range in FilesView.SelectedRanges)
			{
				for (int i = range.FirstIndex; i <= range.LastIndex; i++)
				{
					marqueeBaseSelection.Add(i);
				}
			}
		}
		else
		{
			ClearFileSelection();
		}

		MarqueeRect.Visibility = Visibility.Visible;

		if (marqueeTimer is null)
		{
			marqueeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
			marqueeTimer.Tick += MarqueeTimer_Tick;
		}

		marqueeTimer.Start();
	}




	/// <summary>
	/// 矩形選択を終え、矩形と自動スクロールのタイマーを片付ける。追跡前の保留状態からの打ち切りにも使うため、何度呼んでも差し支えない後始末だけを行う。
	/// </summary>
	private void EndMarquee()
	{
		marqueePending = false;
		marqueeActive = false;
		marqueeTimer?.Stop();
		MarqueeRect.Visibility = Visibility.Collapsed;
		marqueeBaseSelection.Clear();
		marqueePrevRanges = [];
	}




	/// <summary>
	/// 矩形選択の矩形の描画と項目の選択を、起点と最新のポインタ位置から引き直す。項目の位置は実体化済みの項目の実測位置と寸法を物差しにした行・列単位の換算で求め、スクロール量や仮想化パネルの見積もり(スクロール領域の総高さは一覧が短いときビューポートの高さまで水増しされる)に頼らない。詳細表示の行は一覧の幅いっぱいに並ぶため、矩形との交差は縦方向だけで決まる。サムネイル表示のタイルは行と列の格子に並ぶため、交差は縦横の両方で決め、行ごとの連続したインデックス範囲へ落とす。行間・タイル間の隙間は項目の一部ではないため、隙間しか掠っていない項目は選択に含めない。描画はビューポート座標で行い、一覧からはみ出す分は切り詰める。
	/// </summary>
	private void UpdateMarquee()
	{
		int count = FilesView.Items.Count;
		double anchorY = marqueePressViewport.Y;
		var ranges = new List<(int First, int Last)>();

		if (count > 0 && marqueeHasRowAnchor && TryGetCellMetrics(out var metrics))
		{
			// 行単位で持つ起点を、現在の行の実測位置からビューポート座標へ戻す。スクロールで行が流れても起点は行の並びに追従する。
			anchorY = metrics.ReferenceTop + ((marqueeAnchorRow - metrics.ReferenceRow) * metrics.RowPitch);

			double top = Math.Min(anchorY, marqueeLastViewport.Y);
			double bottom = Math.Max(anchorY, marqueeLastViewport.Y);

			// 矩形の上下端が落ちる行ピッチ帯から交差候補の行範囲を求める。端の行が行間の隙間しか掠っていない(見かけの行に重ならない)ときは範囲から除く。
			int firstRow = metrics.ReferenceRow + (int)Math.Floor((top - metrics.ReferenceTop) / metrics.RowPitch);
			if (metrics.ReferenceTop + ((firstRow - metrics.ReferenceRow) * metrics.RowPitch) + metrics.RowHeight <= top)
			{
				firstRow++;
			}

			int lastRow = metrics.ReferenceRow + (int)Math.Floor((bottom - metrics.ReferenceTop) / metrics.RowPitch);
			if (metrics.ReferenceTop + ((lastRow - metrics.ReferenceRow) * metrics.RowPitch) >= bottom)
			{
				lastRow--;
			}

			firstRow = Math.Max(firstRow, 0);
			lastRow = Math.Min(lastRow, (count - 1) / metrics.Columns);

			// 列も同じ要領で、矩形の左右端が落ちる列ピッチ帯から交差する列範囲を求める。詳細表示(1 列)では行が幅いっぱいに並ぶため、列は常に交差しているものと扱う。
			int firstColumn = 0;
			int lastColumn = 0;
			if (metrics.Columns > 1)
			{
				double left = Math.Min(marqueePressViewport.X, marqueeLastViewport.X);
				double right = Math.Max(marqueePressViewport.X, marqueeLastViewport.X);

				firstColumn = (int)Math.Floor((left - metrics.ColumnOrigin) / metrics.ColumnPitch);
				if (metrics.ColumnOrigin + (firstColumn * metrics.ColumnPitch) + metrics.ColumnWidth <= left)
				{
					firstColumn++;
				}

				lastColumn = (int)Math.Floor((right - metrics.ColumnOrigin) / metrics.ColumnPitch);
				if (metrics.ColumnOrigin + (lastColumn * metrics.ColumnPitch) >= right)
				{
					lastColumn--;
				}

				firstColumn = Math.Max(firstColumn, 0);
				lastColumn = Math.Min(lastColumn, metrics.Columns - 1);
			}

			if (firstRow <= lastRow && firstColumn <= lastColumn)
			{
				if (firstColumn == 0 && lastColumn == metrics.Columns - 1)
				{
					// 全列が交差しているときは行をまたいでもインデックスが連続するため、1 つの範囲にまとめて範囲操作の回数を抑える。詳細表示は常にこちらを通る。
					ranges.Add((firstRow * metrics.Columns, Math.Min(((lastRow + 1) * metrics.Columns) - 1, count - 1)));
				}
				else
				{
					for (int row = firstRow; row <= lastRow; row++)
					{
						int start = (row * metrics.Columns) + firstColumn;
						int end = Math.Min((row * metrics.Columns) + lastColumn, count - 1);
						if (start <= end)
						{
							ranges.Add((start, end));
						}
					}
				}
			}
		}

		double viewLeft = Math.Clamp(Math.Min(marqueePressViewport.X, marqueeLastViewport.X), 0, FilesView.ActualWidth);
		double viewRight = Math.Clamp(Math.Max(marqueePressViewport.X, marqueeLastViewport.X), 0, FilesView.ActualWidth);
		double viewTop = Math.Clamp(Math.Min(anchorY, marqueeLastViewport.Y), 0, FilesView.ActualHeight);
		double viewBottom = Math.Clamp(Math.Max(anchorY, marqueeLastViewport.Y), 0, FilesView.ActualHeight);
		Canvas.SetLeft(MarqueeRect, viewLeft);
		Canvas.SetTop(MarqueeRect, viewTop);
		MarqueeRect.Width = viewRight - viewLeft;
		MarqueeRect.Height = viewBottom - viewTop;

		ApplyMarqueeSelection(ranges);
	}




	/// <summary>
	/// 実体化済みの項目から取り出した、ファイル一覧の格子の物差し。矩形選択で任意の項目の位置を外挿するために用いる。詳細表示は 1 列の格子として表し、そのとき列の物差し(ピッチ・原点・幅)は使われない。
	/// </summary>
	/// <param name="Columns">1 行に並ぶ項目数。詳細表示では 1。</param>
	/// <param name="ReferenceRow">基準行の行番号。</param>
	/// <param name="ReferenceTop">基準行のファイル一覧基準での上端位置(DIP)。隙間(Margin)は含まない、項目そのものの上端。</param>
	/// <param name="RowPitch">行の並びの周期(DIP)。項目の高さに行間の隙間を足したもの。</param>
	/// <param name="RowHeight">項目そのもの(当たり判定と選択の見た目が及ぶ範囲)の高さ(DIP)。</param>
	/// <param name="ColumnPitch">列の並びの周期(DIP)。項目の幅に列間の隙間を足したもの。</param>
	/// <param name="ColumnOrigin">列 0 の項目のファイル一覧基準での左端位置(DIP)。隙間(Margin)は含まない、項目そのものの左端。</param>
	/// <param name="ColumnWidth">項目そのもの(当たり判定と選択の見た目が及ぶ範囲)の幅(DIP)。</param>
	private readonly record struct FilesCellMetrics(int Columns, int ReferenceRow, double ReferenceTop, double RowPitch, double RowHeight, double ColumnPitch, double ColumnOrigin, double ColumnWidth);




	/// <summary>
	/// 実体化済みの項目から、矩形選択の行・列の換算に使う格子の物差しを取り出す。基準には仮想化パネルの先頭可視項目を使う。詳細表示(ItemsStackPanel)は行の高さと行間が全行で均一なため、サムネイル表示(ItemsWrapGrid)はセル寸法が固定のため、いずれもこの物差しだけで実体化していない項目も含む任意の項目の位置を外挿できる。一覧が空など、実体化済みの項目が無いときは false を返す。
	/// </summary>
	/// <param name="metrics">取り出した物差し。</param>
	/// <returns>物差しを取り出せたら true。</returns>
	private bool TryGetCellMetrics(out FilesCellMetrics metrics)
	{
		metrics = default;

		if (FilesView.ItemsPanelRoot is ItemsStackPanel stack && stack.FirstVisibleIndex >= 0)
		{
			if (FilesView.ContainerFromIndex(stack.FirstVisibleIndex) is not FrameworkElement row || row.ActualHeight <= 0)
			{
				return false;
			}

			// 詳細表示は行が縦一列に並ぶ 1 列の格子。行ピッチは行の高さに行間の隙間(コンテナの上下 Margin)を足したもの。
			double top = row.TransformToVisual(FilesView).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;
			metrics = new FilesCellMetrics(1, stack.FirstVisibleIndex, top, row.ActualHeight + row.Margin.Top + row.Margin.Bottom, row.ActualHeight, 0, 0, 0);
			return true;
		}

		if (FilesView.ItemsPanelRoot is ItemsWrapGrid grid && grid.FirstVisibleIndex >= 0 && grid.ItemWidth > 0 && grid.ItemHeight > 0)
		{
			if (FilesView.ContainerFromIndex(grid.FirstVisibleIndex) is not FrameworkElement tile || tile.ActualHeight <= 0)
			{
				return false;
			}

			// サムネイル表示はセル寸法が固定の格子で、行ピッチ・列ピッチはそのままセルの高さ・幅。コンテナはセルの中で Margin の分だけ縮んでいるため、実測の位置と寸法が項目そのもの(当たり判定と選択の見た目が及ぶ範囲)を表す。先頭可視項目が行の途中の列にあっても、列番号 × 列ピッチの分だけ左へ戻せば列 0 の位置が得られる。
			int columns = Math.Max(1, (int)Math.Floor(grid.ActualWidth / grid.ItemWidth));
			var origin = tile.TransformToVisual(FilesView).TransformPoint(new Windows.Foundation.Point(0, 0));
			metrics = new FilesCellMetrics(columns, grid.FirstVisibleIndex / columns, origin.Y, grid.ItemHeight, tile.ActualHeight, grid.ItemWidth, origin.X - ((grid.FirstVisibleIndex % columns) * grid.ItemWidth), tile.ActualWidth);
			return true;
		}

		return false;
	}




	/// <summary>
	/// 矩形と交差する項目範囲の変化を選択へ反映する。全項目を選び直すとポインタの移動ごとに選択変更が量産されるため、直前の範囲群との差分だけを出し入れする。
	/// </summary>
	/// <param name="ranges">矩形と交差する項目範囲の一覧。昇順で互いに重ならないこと。</param>
	private void ApplyMarqueeSelection(List<(int First, int Last)> ranges)
	{
		if (RangesEqual(ranges, marqueePrevRanges))
		{
			return;
		}

		// ドラッグ中に一覧の中身が入れ替わると、控えた範囲が現在の件数からはみ出しうる。範囲操作が範囲外で失敗しないよう件数へ切り詰める。
		int maxIndex = FilesView.Items.Count - 1;

		// 新しく矩形へ入った項目を選択に加える。選択済みの項目が混ざっていても SelectRange は選択のまま保つ。
		foreach (var (start, end) in SubtractRanges(ranges, marqueePrevRanges))
		{
			var cappedEnd = Math.Min(end, maxIndex);
			if (start <= cappedEnd)
			{
				FilesView.SelectRange(new Microsoft.UI.Xaml.Data.ItemIndexRange(start, (uint)(cappedEnd - start + 1)));
			}
		}

		// 矩形から出た項目を選択から外す。
		foreach (var (start, end) in SubtractRanges(marqueePrevRanges, ranges))
		{
			var cappedEnd = Math.Min(end, maxIndex);
			if (start <= cappedEnd)
			{
				DeselectMarqueeRows(start, cappedEnd);
			}
		}

		marqueePrevRanges = ranges;
	}




	/// <summary>
	/// 2 つの項目範囲の一覧が、同じ範囲の同じ並びかどうかを判定する。
	/// </summary>
	/// <param name="a">比べる一覧。</param>
	/// <param name="b">比べる一覧。</param>
	/// <returns>同じ並びなら true。</returns>
	private static bool RangesEqual(List<(int First, int Last)> a, List<(int First, int Last)> b)
	{
		if (a.Count != b.Count)
		{
			return false;
		}

		for (int i = 0; i < a.Count; i++)
		{
			if (a[i] != b[i])
			{
				return false;
			}
		}

		return true;
	}




	/// <summary>
	/// 項目範囲の一覧 A から、一覧 B のいずれかの範囲と重なる部分を除いた残りを返す。両一覧とも昇順で互いに重ならないこと。
	/// </summary>
	/// <param name="a">元となる範囲の一覧。</param>
	/// <param name="b">取り除く範囲の一覧。</param>
	/// <returns>一覧 A のうち一覧 B に含まれない部分。昇順で返る。</returns>
	private static IEnumerable<(int First, int Last)> SubtractRanges(List<(int First, int Last)> a, List<(int First, int Last)> b)
	{
		int searchStart = 0;
		foreach (var (aFirst, aLast) in a)
		{
			int current = aFirst;

			// A も B も昇順のため、B の走査の開始位置は前の範囲で進んだところから戻さなくてよい。
			while (searchStart < b.Count && b[searchStart].Last < current)
			{
				searchStart++;
			}

			int probe = searchStart;
			while (current <= aLast && probe < b.Count && b[probe].First <= aLast)
			{
				if (b[probe].First > current)
				{
					yield return (current, b[probe].First - 1);
				}

				current = Math.Max(current, b[probe].Last + 1);
				probe++;
			}

			if (current <= aLast)
			{
				yield return (current, aLast);
			}
		}
	}




	/// <summary>
	/// 指定範囲の行を選択から外す。追加選択の矩形選択では、開始時から選択されていた行(<see cref="marqueeBaseSelection"/>)は外さずに保つため、保つ行を挟んで途切れる連続区間ごとにまとめて外す。
	/// </summary>
	/// <param name="first">外す行範囲の先頭インデックス。</param>
	/// <param name="last">外す行範囲の末尾インデックス。</param>
	private void DeselectMarqueeRows(int first, int last)
	{
		int runStart = -1;
		for (int i = first; i <= last + 1; i++)
		{
			var keep = i > last || marqueeBaseSelection.Contains(i);
			if (!keep && runStart < 0)
			{
				runStart = i;
			}
			else if (keep && runStart >= 0)
			{
				FilesView.DeselectRange(new Microsoft.UI.Xaml.Data.ItemIndexRange(runStart, (uint)(i - runStart)));
				runStart = -1;
			}
		}
	}




	/// <summary>
	/// 矩形選択中の自動スクロールを進める。ポインタが一覧の上下端の近く、または外にあるとき、食い込み量に応じた速さでスクロールし、ポインタが止まったままでも矩形と選択を引き直す。移動イベントはポインタが動いたときしか届かないため、時間駆動のタイマーから呼ぶ。
	/// </summary>
	private void MarqueeTimer_Tick(object? sender, object e)
	{
		if (!marqueeActive)
		{
			return;
		}

		var scroll = GetFilesScrollViewer();
		if (scroll is null)
		{
			return;
		}

		double y = marqueeLastViewport.Y;
		double penetration = 0;
		if (y < MarqueeEdgeZone)
		{
			penetration = y - MarqueeEdgeZone;
		}
		else if (y > FilesView.ActualHeight - MarqueeEdgeZone)
		{
			penetration = y - (FilesView.ActualHeight - MarqueeEdgeZone);
		}

		if (penetration != 0)
		{
			double delta = Math.Clamp(penetration * MarqueeEdgeScrollFactor, -MarqueeEdgeScrollMax, MarqueeEdgeScrollMax);
			double target = Math.Clamp(scroll.VerticalOffset + delta, 0, scroll.ScrollableHeight);
			if (target != scroll.VerticalOffset)
			{
				scroll.ChangeView(null, target, null, true);
			}
		}

		UpdateMarquee();
	}




	/// <summary>
	/// ファイル一覧の選択をすべて解除する。
	/// </summary>
	private void ClearFileSelection()
	{
		if (FilesView.Items.Count > 0)
		{
			FilesView.DeselectRange(new Microsoft.UI.Xaml.Data.ItemIndexRange(0, (uint)FilesView.Items.Count));
		}
	}




	/// <summary>
	/// ファイル一覧の内側のスクロールビューアを返す。テンプレートの実体化前は見つからず null。一度見つけたら控えて使い回す。
	/// </summary>
	/// <returns>ファイル一覧のスクロールビューア。まだ実体化していなければ null。</returns>
	private ScrollViewer? GetFilesScrollViewer()
	{
		filesScrollViewer ??= FindDescendant<ScrollViewer>(FilesView);
		return filesScrollViewer;
	}




	/// <summary>
	/// ファイルツールバーの新規フォルダーボタンと、ファイル一覧の空欄の右クリックメニューの「新規フォルダー」で、現在地に新しいフォルダーを作成する。メニューが開いている間はフォーカスがメニュー側にあり、閉じる際に元の要素へ戻されて編集欄から奪われるため、メニューから呼ばれたときは畳み終えてから作成へ移る。ツールバーのボタンにはメニューが絡まないため、そのまま作成する。
	/// </summary>
	private void NewFolder_Click(object sender, RoutedEventArgs e)
	{
		// メニューの項目は AppBarButton、ツールバーのボタンは Button で、呼び元はこれで見分けられる。
		if (sender is not AppBarButton || filesEmptyMenuFlyout is not CommandBarFlyout flyout)
		{
			CreateNewFolderAndRename();
			return;
		}

		void OnClosed(object? closedSender, object args)
		{
			flyout.Closed -= OnClosed;
			CreateNewFolderAndRename();
		}

		flyout.Closed += OnClosed;
		flyout.Hide();
	}




	/// <summary>
	/// 現在地に新しいフォルダーを作成し、その名前をインラインの編集モードにして編集欄へフォーカスを与える。
	/// </summary>
	private void CreateNewFolderAndRename()
	{
		if (ViewModel.CreateNewFolder() is FileSystemEntry entry)
		{
			BeginRename(entry);
		}
	}




	/// <summary>
	/// ファイル一覧の空欄用の右クリックメニューの「新しいウィンドウで開く」で、現在地フォルダーを新しいウィンドウに開く。
	/// </summary>
	private void NewWindowHere_Click(object sender, RoutedEventArgs e)
	{
		OpenInNewWindow(ViewModel.CurrentPath);
	}




	/// <summary>
	/// ファイル一覧の右クリックメニューの「ターミナルで開く」で、現在地フォルダーを作業ディレクトリとしてターミナルを起動する。
	/// </summary>
	private void TerminalHere_Click(object sender, RoutedEventArgs e)
	{
		OpenInTerminal(ViewModel.CurrentPath);
	}




	/// <summary>
	/// ファイル一覧の空欄用の右クリックメニューの「フォルダのパスをコピー」で、現在地フォルダーのフルパスをクリップボードへコピーする。
	/// </summary>
	private void CopyFolderPath_Click(object sender, RoutedEventArgs e)
	{
		CopyPath(ViewModel.CurrentPath);
	}




	/// <summary>
	/// ファイル一覧の空欄用の右クリックメニューの「フォルダー名をコピー」で、現在地のフォルダー名をクリップボードへコピーする。
	/// </summary>
	private void CopyFolderName_Click(object sender, RoutedEventArgs e)
	{
		CopyName(ViewModel.CurrentPath);
	}




	/// <summary>
	/// 共用ツールバーの「アプリで開く」のメニューを開く直前に、その中身を現在地向けに組み立てる。
	/// </summary>
	private void OpenWithMenu_Opening(object sender, object e)
	{
		if (sender is MenuFlyout flyout)
		{
			PopulateOpenWithItems(flyout.Items, ViewModel.CurrentPath, ViewModel.CanCreateFolderHere());
		}
	}




	/// <summary>
	/// 共用ツールバーの「エクスプローラーで開く」で、現在地フォルダーをエクスプローラーで開く。
	/// </summary>
	private void ExplorerHere_Click(object sender, RoutedEventArgs e)
	{
		OpenInExplorer(ViewModel.CurrentPath);
	}




	/// <summary>
	/// ファイル一覧の項目の右クリックメニューを開く直前に、対象項目とメニュー自身を控え、メニューが働きかける先と一覧の選択を揃える。エクスプローラーに合わせ、選択済みの行の上で開いたときは選択をそのまま対象とし、未選択の行の上で開いたときはその行だけを選び直して対象とする。複数の項目を対象にできる操作(切り取り・コピー・複製・削除・ファイルパスのコピー)は複数選択でもそのまま掲げ、単一の項目にしか働きかけられない操作(名前の変更・開く・エクスプローラーやターミナルで開く・アプリで開く・お気に入りに追加)は複数選択のときは畳む。既にお気に入り登録済みなら「お気に入りに追加」項目を無効にする。「ターミナルで開く」「アプリで開く」はいずれもフォルダーを対象とする操作のため、フォルダーのときだけ表示する。「アプリで開く」の中身は、その対象フォルダー向けに組み立てる。「開く」には、その項目を開く既定のアプリのアイコンと名前を、「エクスプローラーで開く」「ターミナルで開く」には開き先アプリ自身のアイコンを掲げる。
	/// </summary>
	private void FileItemMenu_Opening(object sender, object e)
	{
		if (sender is not CommandBarFlyout flyout)
		{
			return;
		}

		fileMenuEntry = (flyout.Target as FrameworkElement)?.DataContext as FileSystemEntry;
		fileMenuFlyout = flyout;

		// 未選択の行の上で開いたときだけ、その行を単独で選択し直す。選択済みの行の上なら選択を保ち、メニューは選択中の全項目へ働きかける。
		if (fileMenuEntry is not null && !FilesView.SelectedItems.Contains(fileMenuEntry))
		{
			FilesView.SelectedItem = fileMenuEntry;
		}

		fileMenuTargets = GetSelectedEntries().OfType<FileSystemEntry>().ToList();
		if (fileMenuTargets.Count == 0 && fileMenuEntry is not null)
		{
			fileMenuTargets.Add(fileMenuEntry);
		}

		var multiple = fileMenuTargets.Count > 1;
		var isDirectory = fileMenuEntry is not null && fileMenuEntry.IsDirectory;

		// 単一対象の操作は上段(アイコン)と下段の両方の列に散らばるため、Tag を頼りにどちらの列に属していても同じ手当てを施す。行ごとにメニューの実体が分かれ、以前に開いたときの状態が残るため、表示・非表示は毎回すべて決め直す。
		void Apply(IEnumerable<ICommandBarElement> commands)
		{
			foreach (var command in commands)
			{
				if (command is not AppBarButton button)
				{
					continue;
				}

				switch (button.Tag as string)
				{
					case "rename":
						button.Visibility = multiple ? Visibility.Collapsed : Visibility.Visible;
						break;

					case "open":
						button.Visibility = multiple ? Visibility.Collapsed : Visibility.Visible;
						ApplyDefaultApp(button, multiple ? null : fileMenuEntry);
						break;

					case "addFavorite":
						button.Visibility = multiple ? Visibility.Collapsed : Visibility.Visible;
						button.IsEnabled = fileMenuEntry is not null && !ViewModel.IsFavorite(fileMenuEntry.FullPath);
						break;

					case "openWith":
						button.Visibility = isDirectory && !multiple ? Visibility.Visible : Visibility.Collapsed;
						if (isDirectory && !multiple && button.Flyout is MenuFlyout openWith)
						{
							PopulateOpenWithItems(openWith.Items, fileMenuEntry!.FullPath, true, flyout);
						}

						break;

					case "explorer":
						button.Visibility = multiple ? Visibility.Collapsed : Visibility.Visible;
						ApplyAppIcon(button, ExplorerIconReference);
						break;

					case "terminal":
						button.Visibility = isDirectory && !multiple ? Visibility.Visible : Visibility.Collapsed;
						ApplyAppIcon(button, terminalIconReference);
						break;

					case "newWindow":
						button.Visibility = isDirectory && !multiple ? Visibility.Visible : Visibility.Collapsed;
						break;
				}
			}
		}

		Apply(flyout.PrimaryCommands);
		Apply(flyout.SecondaryCommands);
	}




	/// <summary>
	/// ごみ箱の項目の右クリックメニューを開く直前に、対象項目とメニュー自身を控え、メニューが働きかける先と一覧の選択を揃える。選択の扱いは通常のファイル一覧と同じで、未選択の行の上で開いたときだけその行を選び直す。元に戻すと完全に削除するは複数の項目へまとめて働きかけられるためそのまま掲げ、単一の項目にしか意味の無い操作(元の場所を開く・元のパスのコピー)は複数選択のときは畳む。捨てられる前のフォルダーが既に無い項目では、そこを開けないため無効にする。
	/// </summary>
	private void RecycleBinItemMenu_Opening(object sender, object e)
	{
		if (sender is not CommandBarFlyout flyout)
		{
			return;
		}

		recycleBinMenuEntry = (flyout.Target as FrameworkElement)?.DataContext as RecycleBinEntry;
		recycleBinMenuFlyout = flyout;

		// 未選択の行の上で開いたときだけ、その行を単独で選択し直す。選択済みの行の上なら選択を保ち、メニューは選択中の全項目へ働きかける。
		if (recycleBinMenuEntry is not null && !FilesView.SelectedItems.Contains(recycleBinMenuEntry))
		{
			FilesView.SelectedItem = recycleBinMenuEntry;
		}

		recycleBinMenuTargets = GetSelectedRecycleBinEntries();
		if (recycleBinMenuTargets.Count == 0 && recycleBinMenuEntry is not null)
		{
			recycleBinMenuTargets.Add(recycleBinMenuEntry);
		}

		var single = recycleBinMenuTargets.Count == 1 && recycleBinMenuEntry is not null;
		var originalLocation = recycleBinMenuEntry?.OriginalLocation ?? string.Empty;

		// 行ごとにメニューの実体が分かれ、以前に開いたときの状態が残るため、表示・非表示は毎回すべて決め直す。
		foreach (var command in flyout.SecondaryCommands)
		{
			if (command is not AppBarButton button)
			{
				continue;
			}

			switch (button.Tag as string)
			{
				case "openOriginalLocation":
					button.Visibility = ToVisibility(single);
					button.IsEnabled = originalLocation.Length > 0 && Directory.Exists(originalLocation);
					break;

				case "copyOriginalPath":
					button.Visibility = ToVisibility(single);
					button.IsEnabled = originalLocation.Length > 0;
					break;
			}
		}
	}




	/// <summary>
	/// ごみ箱の選択中の項目を、右クリックメニューの「元に戻す」で捨てられる前の場所へ戻す。上段のボタンは押しても自らは畳まれないため、明示的に閉じる。
	/// </summary>
	private void RecycleBinItem_Restore_Click(object sender, RoutedEventArgs e)
	{
		recycleBinMenuFlyout?.Hide();
		ViewModel.RestoreEntries(recycleBinMenuTargets);
	}




	/// <summary>
	/// ごみ箱の選択中の項目を、右クリックメニューの「完全に削除」で消す。取り返しが付かないが、可否の確認はシェルが出すため、ここでは自前の確認を挟まない。
	/// </summary>
	private void RecycleBinItem_Delete_Click(object sender, RoutedEventArgs e)
	{
		recycleBinMenuFlyout?.Hide();
		ViewModel.DeleteEntriesPermanently(recycleBinMenuTargets);
	}




	/// <summary>
	/// ごみ箱の項目が捨てられる前に入っていたフォルダーを、右クリックメニューの「元の場所を開く」で現在地として開く。
	/// </summary>
	private async void RecycleBinItem_OpenOriginalLocation_Click(object sender, RoutedEventArgs e)
	{
		if (recycleBinMenuEntry is { OriginalLocation.Length: > 0 } entry)
		{
			await NavigateWithFeedbackAsync(entry.OriginalLocation);
		}
	}




	/// <summary>
	/// ごみ箱の項目が捨てられる前のフルパスを、右クリックメニューの「元のパスをコピー」でクリップボードへコピーする。
	/// </summary>
	private void RecycleBinItem_CopyOriginalPath_Click(object sender, RoutedEventArgs e)
	{
		if (recycleBinMenuEntry is { OriginalLocation.Length: > 0 } entry)
		{
			CopyPath(Path.Combine(entry.OriginalLocation, entry.Name));
		}
	}




	/// <summary>
	/// ファイル一覧の空欄用の右クリックメニューの「ごみ箱を空にする」で、ごみ箱の中身をすべて消す。取り返しが付かないが、可否の確認はシェルが出すため、ここでは自前の確認を挟まない。上段のボタンは押しても自らは畳まれないため、明示的に閉じる。
	/// </summary>
	private void EmptyRecycleBin_Click(object sender, RoutedEventArgs e)
	{
		FilesView.ContextFlyout?.Hide();
		ViewModel.EmptyRecycleBin();
	}




	/// <summary>
	/// 「開く」の項目に、その対象を開く既定のアプリのアイコンとアプリ名のツールチップを与える。アプリの解決はシェルへの問い合わせを伴うため、メニューを開く手を止めずに済むよう、掲げるのは解決が届いてからにする。届くまでの間と、開く相手の決まっていない項目ではアイコンを掲げない。解決を待つ間にメニューが別の項目で開き直されていたら、遅れて届いたアプリは捨てる。
	/// </summary>
	/// <param name="button">「開く」の項目。</param>
	/// <param name="entry">開く対象の項目。</param>
	private async void ApplyDefaultApp(AppBarButton button, FileSystemEntry? entry)
	{
		button.Icon = null;
		ToolTipService.SetToolTip(button, null);

		if (entry is null)
		{
			return;
		}

		var app = await defaultApps.GetAsync(entry);
		if (app is null || !ReferenceEquals(fileMenuEntry, entry))
		{
			return;
		}

		if (app.Icon is not null)
		{
			button.Icon = new ImageIcon { Source = app.Icon, Width = MenuIconSize, Height = MenuIconSize };
		}

		if (app.DisplayName is not null)
		{
			ToolTipService.SetToolTip(button, string.Format(Loc.Get("OpenWithAppTooltip"), app.DisplayName));
		}
	}




	/// <summary>
	/// ファイル一覧の項目を、その右クリックメニューの「開く」で開く。
	/// </summary>
	private async void FileItem_Open_Click(object sender, RoutedEventArgs e)
	{
		if (fileMenuEntry is not null)
		{
			await OpenEntryAsync(fileMenuEntry);
		}
	}




	/// <summary>
	/// ファイル一覧のフォルダー項目を、その右クリックメニューの「新しいウィンドウで開く」で新しいウィンドウに開く。この項目はフォルダーのときだけ表示するため、対象がフォルダーでなければ何もしない。
	/// </summary>
	private void FileItem_OpenInNewWindow_Click(object sender, RoutedEventArgs e)
	{
		if (fileMenuEntry is not null && fileMenuEntry.IsDirectory)
		{
			OpenInNewWindow(fileMenuEntry.FullPath);
		}
	}




	/// <summary>
	/// ファイル一覧の項目を、その右クリックメニューの「エクスプローラーで開く」で開く。フォルダーはその中身を開き、ファイルはエクスプローラー上で選択状態にして所在を示す。
	/// </summary>
	private void FileItem_OpenInExplorer_Click(object sender, RoutedEventArgs e)
	{
		if (fileMenuEntry is null)
		{
			return;
		}

		if (fileMenuEntry.IsDirectory)
		{
			OpenInExplorer(fileMenuEntry.FullPath);
		}
		else
		{
			RevealInExplorer(fileMenuEntry.FullPath);
		}
	}




	/// <summary>
	/// ファイル一覧のフォルダー項目を、その右クリックメニューの「ターミナルで開く」でターミナルの作業ディレクトリとして開く。この項目はフォルダーのときだけ表示するため、対象がフォルダーでなければ何もしない。
	/// </summary>
	private void FileItem_OpenInTerminal_Click(object sender, RoutedEventArgs e)
	{
		if (fileMenuEntry is not null && fileMenuEntry.IsDirectory)
		{
			OpenInTerminal(fileMenuEntry.FullPath);
		}
	}




	/// <summary>
	/// ファイル一覧の選択中の項目のフルパスを、右クリックメニューの「ファイルパスのコピー」でクリップボードへコピーする。複数選択では各パスを改行で区切り、一覧の表示順に並べてコピーする。
	/// </summary>
	private void FileItem_CopyPath_Click(object sender, RoutedEventArgs e)
	{
		if (fileMenuTargets.Count > 0)
		{
			CopyPath(string.Join(Environment.NewLine, fileMenuTargets.Select(entry => entry.FullPath)));
		}
	}




	/// <summary>
	/// ファイル一覧の選択中の項目の名前を、右クリックメニューの「ファイル名のコピー」でクリップボードへコピーする。複数選択では各名前を改行で区切り、一覧の表示順に並べてコピーする。
	/// </summary>
	private void FileItem_CopyName_Click(object sender, RoutedEventArgs e)
	{
		if (fileMenuTargets.Count > 0)
		{
			CopyPath(string.Join(Environment.NewLine, fileMenuTargets.Select(entry => entry.Name)));
		}
	}




	/// <summary>
	/// ファイル一覧の選択中の項目を、右クリックメニューの「コピー」でクリップボードへ載せる。エクスプローラーを含む他のアプリからも貼り付けられる。上段のボタンは押しても自らは畳まれないため、明示的に閉じる。
	/// </summary>
	private void FileItem_Copy_Click(object sender, RoutedEventArgs e)
	{
		ViewModel.CopyEntriesToClipboard(fileMenuTargets, false);
		fileMenuFlyout?.Hide();
	}




	/// <summary>
	/// ファイル一覧の選択中の項目を、右クリックメニューの「切り取り」でクリップボードへ載せる。貼り付け先へ移動する切り取りとして扱われる。上段のボタンは押しても自らは畳まれないため、明示的に閉じる。
	/// </summary>
	private void FileItem_Cut_Click(object sender, RoutedEventArgs e)
	{
		ViewModel.CopyEntriesToClipboard(fileMenuTargets, true);
		fileMenuFlyout?.Hide();
	}




	/// <summary>
	/// ファイル一覧の選択中の項目を、右クリックメニューの「複製」で同じフォルダーの中へ複製する。宛先にコピー元と同名の項目があるため、複製には「 - コピー」などの別名が付く。下段のボタンは押すと自ら畳まれるため、明示的な後始末は要らない。
	/// </summary>
	private async void FileItem_Duplicate_Click(object sender, RoutedEventArgs e)
	{
		await ViewModel.DuplicateEntriesAsync(fileMenuTargets);
	}




	/// <summary>
	/// ファイル一覧の空きスペースの右クリックメニューの「貼り付け」で、クリップボードのファイル・フォルダーを現在地へ貼り付ける。
	/// </summary>
	private async void Paste_Click(object sender, RoutedEventArgs e)
	{
		await ViewModel.PasteIntoCurrentFolderAsync();
	}




	/// <summary>
	/// ファイル一覧の全キーボードショートカットの共通入口。アクセラレータはサブツリー内のインライン名前編集欄(TextBox)より先にキーを捕まえるため、フォーカスがテキスト入力欄にある間はどのショートカットも発火させず、Handled にしないまま退いてキー本来のテキスト編集(切り取り・貼り付け・文字削除など)に委ねる。この抑止を一箇所で済ませるため、ファイル一覧へアクセラレータを追加するときは必ずこのハンドラを入口にすること。
	/// Ctrl+C / Ctrl+X は選択中の全項目をクリップボードへコピー・切り取り、Ctrl+D は同じフォルダーの中へ複製する。いずれも選択が無ければ何もしない。
	/// Ctrl+V はクリップボードのファイル・フォルダーを現在地へ貼り付ける。
	/// Ctrl+Shift+N はエクスプローラーと同じく、現在地に新しいフォルダーを作成してその名前の編集を始める。ごみ箱のように物を作れない場所では何もしない。
	/// Delete は選択中の全項目をごみ箱へ送る。取り返しの付かない結果を招きうるため、右クリックメニューの削除と同じく確認を挟む。ごみ箱を表示しているときは送り先がもう無いため、代わりに完全削除として扱い、可否の確認は OS に委ねる。選択が無ければ何もしない。
	/// F2 は選択中の項目をインラインの名前編集に切り替える。名前を編集できる項目は一つだけのため、選択がちょうど一つのときだけ働き、名前を変えられないごみ箱の項目では何もしない。
	/// </summary>
	private async void FilesViewAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
	{
		if (FocusManager.GetFocusedElement(XamlRoot) is TextBox)
		{
			return;
		}

		switch ((sender.Key, sender.Modifiers))
		{
			case (Windows.System.VirtualKey.C, Windows.System.VirtualKeyModifiers.Control):
				ViewModel.CopyEntriesToClipboard(GetSelectedFileEntries(), false);
				args.Handled = true;
				break;

			case (Windows.System.VirtualKey.X, Windows.System.VirtualKeyModifiers.Control):
				ViewModel.CopyEntriesToClipboard(GetSelectedFileEntries(), true);
				args.Handled = true;
				break;

			case (Windows.System.VirtualKey.V, Windows.System.VirtualKeyModifiers.Control):
				args.Handled = true;
				await ViewModel.PasteIntoCurrentFolderAsync();
				break;

			case (Windows.System.VirtualKey.D, Windows.System.VirtualKeyModifiers.Control):
				args.Handled = true;
				await ViewModel.DuplicateEntriesAsync(GetSelectedFileEntries());
				break;

			case (Windows.System.VirtualKey.N, Windows.System.VirtualKeyModifiers.Control | Windows.System.VirtualKeyModifiers.Shift):
				args.Handled = true;
				CreateNewFolderAndRename();
				break;

			case (Windows.System.VirtualKey.Delete, Windows.System.VirtualKeyModifiers.None):
			{
				var targets = GetSelectedEntries();
				if (targets.Count == 0)
				{
					break;
				}

				args.Handled = true;

				if (ViewModel.IsRecycleBin)
				{
					ViewModel.DeleteEntriesPermanently(GetSelectedRecycleBinEntries());
					break;
				}

				if (await ConfirmDeleteEntriesAsync(targets))
				{
					ViewModel.DeleteEntries(targets);
				}
				break;
			}

			case (Windows.System.VirtualKey.F2, Windows.System.VirtualKeyModifiers.None):
			{
				if (GetSelectedEntries() is [FileSystemEntry entry])
				{
					args.Handled = true;
					BeginRename(entry);
				}
				break;
			}
		}
	}




	/// <summary>
	/// ファイル一覧の項目を、その右クリックメニューの「お気に入りに追加」でお気に入りへ加える。
	/// </summary>
	private void FileItem_AddFavorite_Click(object sender, RoutedEventArgs e)
	{
		if (fileMenuEntry is not null)
		{
			ViewModel.AddPathToFavorites(fileMenuEntry.FullPath);
		}
	}




	/// <summary>
	/// ファイル一覧の項目を、その右クリックメニューの「名前の変更」でインライン編集に切り替える。メニューが開いている間はフォーカスがメニュー側にあり、閉じる際に元の項目へ戻されて編集欄から奪われるため、メニューを畳み終えてから編集へ移す。
	/// </summary>
	private void FileItem_Rename_Click(object sender, RoutedEventArgs e)
	{
		if (fileMenuEntry is not FileSystemEntry entry)
		{
			return;
		}

		if (fileMenuFlyout is not CommandBarFlyout flyout)
		{
			BeginRename(entry);
			return;
		}

		void OnClosed(object? closedSender, object args)
		{
			flyout.Closed -= OnClosed;
			BeginRename(entry);
		}

		flyout.Closed += OnClosed;
		flyout.Hide();
	}




	/// <summary>
	/// ファイル一覧の選択中の項目を、右クリックメニューの「削除」でごみ箱へ送る。確認を待つ間にメニューが別の項目で開き直されうるため、対象は先に控えておく。
	/// </summary>
	private async void FileItem_Delete_Click(object sender, RoutedEventArgs e)
	{
		var targets = fileMenuTargets;
		if (targets.Count == 0)
		{
			return;
		}

		// ダイアログはメニューより手前の層に載るため、メニューは自ら畳まないと背後に残ったままになる。畳んでから確認を求める。
		fileMenuFlyout?.Hide();

		if (await ConfirmDeleteEntriesAsync(targets))
		{
			ViewModel.DeleteEntries(targets);
		}
	}




	/// <summary>
	/// ファイル一覧の項目の削除を確認するダイアログを出し、承諾されたかどうかを返す。単一の項目では名前を掲げ、フォルダーは中身ごと消えるためその旨を添えるほか、消し間違いに気づけるようフルパスなどの詳細も掲げる。複数の項目では件数を掲げ、対象のフルパスを列挙する。
	/// </summary>
	/// <param name="entries">削除する項目の一覧。</param>
	/// <returns>削除してよければ true。</returns>
	private async Task<bool> ConfirmDeleteEntriesAsync(IReadOnlyList<FileSystemEntryBase> entries)
	{
		var content = new StackPanel { Spacing = 12 };

		if (entries.Count == 1)
		{
			var entry = entries[0];
			content.Children.Add(new TextBlock
			{
				Text = string.Format(Loc.Get(entry.IsDirectory ? "DeleteDialogBodyFolder" : "DeleteDialogBodyFile"), entry.Name),
				TextWrapping = TextWrapping.Wrap,
			});

			var details = CreateDeleteDetailsGrid();
			AddDeleteDetailRow(details, Loc.Get("DeleteDialogDetailPath"), entry.FullPath);

			// フォルダーはサイズを持たないため、サイズの行はファイルにだけ出す。
			if (!entry.IsDirectory)
			{
				AddDeleteDetailRow(details, Loc.Get("FilesHeaderSize/Text"), entry.SizeText);
			}

			// 更新日時は通常のファイル・フォルダーの項目だけが持つ。
			if (entry is FileSystemEntry file)
			{
				AddDeleteDetailRow(details, Loc.Get("FilesHeaderModified/Text"), file.ModifiedText);
			}

			content.Children.Add(details);
		}
		else
		{
			content.Children.Add(new TextBlock
			{
				Text = string.Format(Loc.Get("DeleteDialogBodyMultiple"), entries.Count),
				TextWrapping = TextWrapping.Wrap,
			});

			// 件数だけでは何が消えるのか掴めないため、対象のフルパスを列挙する。全項目を並べるとダイアログが縦に伸びきってしまうため、一定数で打ち切って残りは件数で示す。
			const int maxListedPaths = 10;
			var list = new StackPanel { Spacing = 2 };
			foreach (var entry in entries.Take(maxListedPaths))
			{
				list.Children.Add(new TextBlock
				{
					Text = entry.FullPath,
					TextTrimming = TextTrimming.CharacterEllipsis,
					IsTextSelectionEnabled = true,
				});
			}

			if (entries.Count > maxListedPaths)
			{
				list.Children.Add(new TextBlock { Text = string.Format(Loc.Get("DeleteDialogMoreItems"), entries.Count - maxListedPaths) });
			}

			content.Children.Add(list);

			// 合計サイズはファイルの分だけを集める。フォルダーはサイズを持たず中身の分を含められないため、フォルダーが混じる選択ではその旨を添え、ファイルが 1 つも無い選択では行ごと省く。
			if (entries.Any(entry => !entry.IsDirectory))
			{
				var totalText = FileSystemEntryBase.FormatSize(entries.Where(entry => !entry.IsDirectory).Sum(entry => entry.Size));
				if (entries.Any(entry => entry.IsDirectory))
				{
					totalText = string.Format(Loc.Get("DeleteDialogTotalSizeExcludingFolders"), totalText);
				}

				var totals = CreateDeleteDetailsGrid();
				AddDeleteDetailRow(totals, Loc.Get("DeleteDialogTotalSize"), totalText);
				content.Children.Add(totals);
			}
		}

		var dialog = new ContentDialog
		{
			XamlRoot = XamlRoot,

			// ダイアログはページの外(ポップアップ)へ載るため、ページのテーマを引き継がない。明示的に合わせないと、アプリの見た目と異なるテーマで出る。
			RequestedTheme = ActualTheme,
			Title = Loc.Get("DeleteDialogTitle"),
			Content = content,
			PrimaryButtonText = Loc.Get("DialogDelete"),
			CloseButtonText = Loc.Get("DialogCancel"),

			// 誤って Enter で消してしまわないよう、既定のボタンはキャンセル側に置く。
			DefaultButton = ContentDialogButton.Close,
		};

		return await dialog.ShowAsync() == ContentDialogResult.Primary;
	}




	/// <summary>
	/// 削除確認ダイアログの詳細欄となる、ラベル列と値列の 2 列グリッドを生成する。行は <see cref="AddDeleteDetailRow"/> で追加する。
	/// </summary>
	/// <returns>行が空の 2 列グリッド。</returns>
	private static Grid CreateDeleteDetailsGrid()
	{
		var details = new Grid { ColumnSpacing = 12, RowSpacing = 4 };
		details.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		details.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
		return details;
	}




	/// <summary>
	/// 削除確認ダイアログの詳細欄へ、ラベルと値の 1 行を追加する。値は長いパスでも読み切れるよう折り返し、コピーして確かめられるよう選択可能にする。
	/// </summary>
	/// <param name="details">行を追加する 2 列のグリッド。1 列目がラベル、2 列目が値。</param>
	/// <param name="label">行のラベル。</param>
	/// <param name="value">表示する値。</param>
	private static void AddDeleteDetailRow(Grid details, string label, string value)
	{
		int row = details.RowDefinitions.Count;
		details.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		var labelBlock = new TextBlock { Text = label };
		Grid.SetRow(labelBlock, row);
		details.Children.Add(labelBlock);

		var valueBlock = new TextBlock
		{
			Text = value,
			TextWrapping = TextWrapping.Wrap,
			IsTextSelectionEnabled = true,
		};
		Grid.SetRow(valueBlock, row);
		Grid.SetColumn(valueBlock, 1);
		details.Children.Add(valueBlock);
	}




	/// <summary>
	/// 指定項目をインラインの名前編集モードにし、その編集欄へフォーカスして全選択する。編集欄は可視化とレイアウトの反映が要るため、次のタイミングでコンテナの中から探して操作する。
	/// </summary>
	/// <param name="entry">名前を編集する項目。</param>
	private void BeginRename(FileSystemEntry entry)
	{
		entry.IsEditing = true;
		FilesView.ScrollIntoView(entry);

		FilesView.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
		{
			if (FilesView.ContainerFromItem(entry) is FrameworkElement container && FindDescendant<TextBox>(container) is TextBox box)
			{
				box.Focus(FocusState.Programmatic);
				box.SelectAll();
			}
		});
	}




	/// <summary>
	/// 名前編集欄が実体化したとき、その項目が編集中であればフォーカスを与えて全選択する。可視性の反映を待つため、レイアウト後の次のタイミングへ送って行う。
	/// </summary>
	private void RenameBox_Loaded(object sender, RoutedEventArgs e)
	{
		if (sender is TextBox box && box.DataContext is FileSystemEntry entry && entry.IsEditing)
		{
			box.DispatcherQueue.TryEnqueue(() =>
			{
				box.Focus(FocusState.Programmatic);
				box.SelectAll();
			});
		}
	}




	/// <summary>
	/// 名前編集欄でのキー操作を処理する。Enter で入力内容を確定し、Escape で編集を取り消して元の名前へ戻す。
	/// </summary>
	private void RenameBox_KeyDown(object sender, KeyRoutedEventArgs e)
	{
		if (sender is not TextBox box || box.DataContext is not FileSystemEntry entry)
		{
			return;
		}

		if (e.Key == Windows.System.VirtualKey.Enter)
		{
			e.Handled = true;
			CommitRename(entry, box.Text);
		}
		else if (e.Key == Windows.System.VirtualKey.Escape)
		{
			e.Handled = true;
			entry.IsEditing = false;
		}
	}




	/// <summary>
	/// 名前編集欄からフォーカスが外れたとき、編集中のままであれば入力内容を確定する。Enter や Escape で既に確定・取消が済んでいる場合は何もしない。
	/// </summary>
	private void RenameBox_LostFocus(object sender, RoutedEventArgs e)
	{
		if (sender is TextBox box && box.DataContext is FileSystemEntry entry && entry.IsEditing)
		{
			CommitRename(entry, box.Text);
		}
	}




	/// <summary>
	/// 名前編集欄の入力内容で改名を確定する。既に編集が終わっている項目に対しては、確定の二重呼び出しを避けるため何もしない。改名に失敗したときは、その理由をダイアログで報せる。
	/// </summary>
	/// <param name="entry">改名対象の項目。</param>
	/// <param name="newName">編集欄に入力された名前。</param>
	private void CommitRename(FileSystemEntry entry, string newName)
	{
		if (!entry.IsEditing)
		{
			return;
		}

		if (ViewModel.RenameEntry(entry, newName) is string error)
		{
			_ = ShowRenameErrorAsync(error);
		}
	}




	/// <summary>
	/// 改名に失敗した理由をダイアログで報せる。失敗はファイル一覧ビューの操作中に起きるが、そのときステータスバーは項目数の表示に使われているため、見落とされない置き場としてダイアログに出す。
	/// </summary>
	/// <param name="message">失敗の理由を示す文。</param>
	private async Task ShowRenameErrorAsync(string message)
	{
		var dialog = new ContentDialog
		{
			XamlRoot = XamlRoot,

			// ダイアログはページの外(ポップアップ)へ載るため、ページのテーマを引き継がない。明示的に合わせないと、アプリの見た目と異なるテーマで出る。
			RequestedTheme = ActualTheme,
			Title = Loc.Get("RenameErrorDialogTitle"),
			Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
			CloseButtonText = Loc.Get("DialogOK"),
			DefaultButton = ContentDialogButton.Close,
		};

		await dialog.ShowAsync();
	}




	/// <summary>
	/// 移動先のフォルダーが見つからなかったことをダイアログで報せる。ステータスバーはファイル表示中は項目数の表示に使われているため、見落とされない置き場としてダイアログに出す。
	/// </summary>
	/// <param name="path">見つからなかったフォルダーのフルパス。</param>
	private async Task ShowPathNotFoundAsync(string path)
	{
		var dialog = new ContentDialog
		{
			XamlRoot = XamlRoot,

			// ダイアログはページの外(ポップアップ)へ載るため、ページのテーマを引き継がない。明示的に合わせないと、アプリの見た目と異なるテーマで出る。
			RequestedTheme = ActualTheme,
			Title = Loc.Get("PathNotFoundDialogTitle"),
			Content = new TextBlock { Text = string.Format(Loc.Get("PathNotFoundDialogBody"), path), TextWrapping = TextWrapping.Wrap },
			CloseButtonText = Loc.Get("DialogOK"),
			DefaultButton = ContentDialogButton.Close,
		};

		await dialog.ShowAsync();
	}




	/// <summary>
	/// 移動先のフォルダーが見つからなかったことをダイアログで報せたうえで、それを指す登録(お気に入り・履歴)を取り除くかどうかを尋ねる。
	/// </summary>
	/// <param name="path">見つからなかったフォルダーのフルパス。</param>
	/// <param name="removePrompt">登録を取り除くかどうかを尋ねる文。</param>
	/// <returns>取り除くと選ばれたら true。</returns>
	private async Task<bool> ConfirmRemoveMissingPathAsync(string path, string removePrompt)
	{
		var dialog = new ContentDialog
		{
			XamlRoot = XamlRoot,

			// ダイアログはページの外(ポップアップ)へ載るため、ページのテーマを引き継がない。明示的に合わせないと、アプリの見た目と異なるテーマで出る。
			RequestedTheme = ActualTheme,
			Title = Loc.Get("PathNotFoundDialogTitle"),
			Content = new TextBlock { Text = string.Format(Loc.Get("PathNotFoundDialogBody"), path) + Environment.NewLine + removePrompt, TextWrapping = TextWrapping.Wrap },
			PrimaryButtonText = Loc.Get("DialogDelete"),
			CloseButtonText = Loc.Get("DialogCancel"),

			// 誤って Enter で消してしまわないよう、既定のボタンはキャンセル側に置く。
			DefaultButton = ContentDialogButton.Close,
		};

		return await dialog.ShowAsync() == ContentDialogResult.Primary;
	}




	/// <summary>
	/// 指定フォルダーへの移動を試み、移動先が見つからなければダイアログで報せる。見つからなかった項目への働きかけ(お気に入りや履歴からの削除の提案)を持たない移動の入り口は、すべてこの入り口を通す。
	/// </summary>
	/// <param name="path">移動先のフォルダーのフルパス。</param>
	private async Task NavigateWithFeedbackAsync(string path)
	{
		if (!await ViewModel.NavigateToPathAsync(path))
		{
			await ShowPathNotFoundAsync(path);
		}
	}




	/// <summary>
	/// 「戻る」の移動を行い、戻る先がもう実在しなかったときはダイアログで報せる。
	/// </summary>
	/// <param name="steps">遡る段数。1 が直前にいたフォルダー。</param>
	private async Task GoBackWithFeedbackAsync(int steps = 1)
	{
		if (await ViewModel.GoBackAsync(steps) is string missing)
		{
			await ShowPathNotFoundAsync(missing);
		}
	}




	/// <summary>
	/// 「進む」の移動を行い、進む先がもう実在しなかったときはダイアログで報せる。
	/// </summary>
	/// <param name="steps">進む段数。1 が直近の進む先。</param>
	private async Task GoForwardWithFeedbackAsync(int steps = 1)
	{
		if (await ViewModel.GoForwardAsync(steps) is string missing)
		{
			await ShowPathNotFoundAsync(missing);
		}
	}




	/// <summary>
	/// 上位フォルダーへの移動を行い、その上位フォルダーがもう実在しなかったときはダイアログで報せる。
	/// </summary>
	/// <param name="levels">遡る段数。1 が親フォルダー。</param>
	private async Task GoUpWithFeedbackAsync(int levels = 1)
	{
		if (await ViewModel.GoUpAsync(levels) is string missing)
		{
			await ShowPathNotFoundAsync(missing);
		}
	}
}
