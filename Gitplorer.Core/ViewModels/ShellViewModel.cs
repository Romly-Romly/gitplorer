// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using Gitplorer.Core.Helpers;
using Gitplorer.Core.Models;
using Gitplorer.Core.Services;

namespace Gitplorer.Core.ViewModels;

/// <summary>
/// アプリケーションのルートとなる ViewModel。サイドバーのディレクトリツリーとクライアント領域のコミットログを束ねる。
/// </summary>
public partial class ShellViewModel : ObservableObject, IDisposable
{
	/// <summary>
	/// コミットログを一度に読み込む件数。最初の読み込みも、末尾からの追加読み込みも、この件数を単位にする。
	/// </summary>
	private const int CommitPageSize = 200;

	/// <summary>
	/// 履歴に残す最大件数。これを超えたら古いものから捨てる。
	/// </summary>
	private const int MaxHistory = 100;

	/// <summary>
	/// 参照ピッカーから読み込み範囲の外のコミットへ跳ぶとき、コミットログの並びを辿って位置を探す上限の件数。巨大リポジトリで際限なく歩いて固まらないための打ち切りで、これより深いコミットへの移動は諦める。
	/// </summary>
	private const int JumpSearchLimit = 10000;

	/// <summary>
	/// サブフォルダーの検索で一覧に表示する項目の数の上限。一致した項目がこの数に達したら検索を打ち切る。
	/// </summary>
	private const int SubfolderSearchLimit = 1000;

	/// <summary>
	/// サブフォルダーの検索で、一度に一覧へ加える項目の数の上限。
	/// </summary>
	private const int SubfolderSearchBatchSize = 100;

	/// <summary>
	/// サブフォルダーの検索で、一致した項目を一覧へ加えずに貯めておく時間の上限(ミリ秒)。
	/// </summary>
	private const int SubfolderSearchBatchMilliseconds = 100;

	/// <summary>
	/// サブフォルダーの検索を継続している間に検索語が変更されたとき、新しい検索語での検索を開始するまで待つ時間(ミリ秒)。入力の途中の検索語ごとにフォルダーを走査しないためのもの。
	/// </summary>
	private const int SubfolderSearchDelayMilliseconds = 300;

	/// <summary>
	/// サブフォルダーの検索で一致した項目。見付かった順に並ぶ。<see cref="VisibleEntries"/> を作成し直すときに、現在地の直下の項目の後ろへ加える。
	/// </summary>
	private readonly List<FileSystemEntry> subfolderHits = new();

	/// <summary>
	/// 実行中のサブフォルダーの検索を取り消すための取り消し元。検索していないときは null。
	/// </summary>
	private CancellationTokenSource? subfolderSearchCancellation;

	/// <summary>
	/// サブフォルダーの検索を継続しているかどうか。<see cref="SearchSubfoldersAsync"/> で true になり、検索語が空になると false へ戻る。true の間は、検索語が変更されるたびに新しい検索語でサブフォルダーを検索し直す。
	/// </summary>
	private bool subfolderSearchContinues;

	private readonly FileSystemService fileSystem;
	private readonly GitService gitService;
	private readonly IFavoritesStore favoritesStore;
	private readonly ISessionStore sessionStore;
	private readonly WindowSessionContext windowSession;
	private readonly IHistoryStore historyStore;
	private readonly ISortStore sortStore;
	private readonly IFileViewStore fileViewStore;
	private readonly IClientViewStore viewStore;
	private readonly FolderWatcher folderWatcher;
	private readonly IUiDispatcher uiDispatcher;
	private readonly IRecycleBin recycleBin;
	private readonly IRecycleBinFolder recycleBinFolder;
	private readonly IClipboardService clipboard;
	private readonly IPlacesProvider placesProvider;

	/// <summary>
	/// 直近の読み込み要求を識別する世代番号。フォルダーを素早く切り替えたとき、後から始まった読み込みの結果で先行する読み込みの結果を上書きしないために用いる。
	/// </summary>
	private int loadGeneration;

	/// <summary>
	/// フォルダペイン最下部のステータスバーに表示する状態文。選択中フォルダーがリポジトリかどうかや、その所在とコミット件数を示す。
	/// </summary>
	[ObservableProperty]
	public partial string StatusText { get; set; } = CoreLoc.Get("StatusSelectFolderForLog");

	/// <summary>
	/// サイドバーのディレクトリツリーのルート項目(ドライブ)。
	/// </summary>
	public ObservableCollection<DirectoryNodeViewModel> RootItems { get; } = new();

	/// <summary>
	/// クライアント領域に表示する、選択中リポジトリのコミットログ。
	/// </summary>
	public ObservableCollection<CommitInfo> Commits { get; } = new();

	/// <summary>
	/// <see cref="Commits"/> を日付の新しさで束ねたグループ。コミットログを期間ごとの見出し付きで表示するために用いる。<see cref="Commits"/> の内容が変わるたびに作り直す。
	/// </summary>
	public ObservableCollection<CommitGroup> CommitGroups { get; } = new();

	/// <summary>
	/// 現在のコミットログのグラフ全体で使う最大レーン数。グラフ桁の幅の決め手となり、各行・見出し・列見出しのグラフ桁をこの幅で揃える。<see cref="Commits"/> からグラフを組み直すたびに更新する。
	/// </summary>
	[ObservableProperty]
	public partial int GraphLaneCount { get; set; }

	/// <summary>
	/// 参照ピッカーに並べる、現在地リポジトリのブランチとタグを種別で束ねたグループ。ピッカーを開くたびに読み直し、検索語の変化に応じて絞り込んで組み直す。
	/// </summary>
	public ObservableCollection<RefGroup> RefGroups { get; } = new();

	/// <summary>
	/// 参照ピッカーの一覧が、読み込みを終えたうえで 1 件も表示するものが無いかどうか。絞り込みで全滅したときや参照の無いリポジトリで、一覧の代わりに該当なしの案内を出すために用いる。
	/// </summary>
	[ObservableProperty]
	public partial bool RefListEmpty { get; set; }

	/// <summary>
	/// 現在地リポジトリの HEAD の表示名。チェックアウト中のブランチ名、切り離された HEAD では指すコミットの短縮ハッシュ。参照ピッカーの入口ボタンに現在地の枝として掲げる。リポジトリ外では空。
	/// </summary>
	[ObservableProperty]
	public partial string HeadName { get; set; } = string.Empty;

	/// <summary>
	/// 現在チェックアウト中のブランチと上流(追跡先のリモート追跡枝)との進み・遅れ。上流を持たないブランチや detached HEAD、リポジトリ外では null。参照ピッカーの入口ボタンに添える印と、上流の取り込みボタンの出し入れに用いる。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(UpstreamMarkText))]
	[NotifyPropertyChangedFor(nameof(HasUpstreamMark))]
	[NotifyPropertyChangedFor(nameof(UpstreamTooltip))]
	[NotifyPropertyChangedFor(nameof(ShowMergeUpstream))]
	[NotifyPropertyChangedFor(nameof(MergeUpstreamTooltip))]
	public partial UpstreamStatus? Upstream { get; set; }

	/// <summary>
	/// 参照ピッカーの入口ボタンでブランチ名に添える、上流との進み・遅れの印。進みを「↑件数」、遅れを「↓件数」で示し、どちらか一方だけのときはその側だけを出す。上流が無いか進みも遅れも無いときは空。
	/// </summary>
	public string UpstreamMarkText
	{
		get
		{
			if (Upstream is not UpstreamStatus upstream)
			{
				return string.Empty;
			}

			var parts = new List<string>(2);
			if (upstream.Ahead > 0)
			{
				parts.Add($"↑{upstream.Ahead}");
			}

			if (upstream.Behind > 0)
			{
				parts.Add($"↓{upstream.Behind}");
			}

			return string.Join(' ', parts);
		}
	}

	/// <summary>
	/// 上流との進み・遅れの印を表示するかどうか。進みか遅れのいずれかがあるときだけ出す。
	/// </summary>
	public bool HasUpstreamMark => UpstreamMarkText.Length > 0;

	/// <summary>
	/// 上流との進み・遅れの印のツールチップ。比較相手の上流の名前と、進み・遅れの数を言葉で示す。印を出していないときは空。
	/// </summary>
	public string UpstreamTooltip => Upstream is UpstreamStatus upstream ? CoreLoc.Format("UpstreamTooltip", upstream.UpstreamName, upstream.Ahead, upstream.Behind) : string.Empty;

	/// <summary>
	/// 上流の取り込みボタンを表示するかどうか。コミットログが見えていて、かつ上流が現在のブランチより進んでいるときだけ出す。
	/// </summary>
	public bool ShowMergeUpstream => ActiveView != ClientView.Files && Upstream is { Behind: > 0 };

	/// <summary>
	/// 上流の取り込みボタンのツールチップ。取り込む上流の名前と遅れの数を示す。ボタンを出していないときは空。
	/// </summary>
	public string MergeUpstreamTooltip => Upstream is UpstreamStatus upstream ? CoreLoc.Format("MergeUpstreamTooltip", upstream.UpstreamName, upstream.Behind) : string.Empty;

	/// <summary>
	/// 関連リポジトリピッカーに並べる、現在地リポジトリのサブモジュールとリモートを種別で束ねたグループ。ピッカーを開くたびに読み直す。
	/// </summary>
	public ObservableCollection<RelatedRepoGroup> RelatedGroups { get; } = new();

	/// <summary>
	/// 関連リポジトリの一覧が、読み込みを終えたうえで 1 件も無いかどうか。サブモジュールもリモートも持たないリポジトリで、一覧の代わりに無い旨の案内を出すために用いる。
	/// </summary>
	[ObservableProperty]
	public partial bool RelatedListEmpty { get; set; }

	/// <summary>
	/// 現在地のリポジトリがサブモジュールであるとき、タブ行に掲げる「(親リポジトリ名) のサブモジュール」の文言。サブモジュールでないときとリポジトリ外では空。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsSubmodule))]
	public partial string SubmoduleBannerText { get; set; } = string.Empty;

	/// <summary>
	/// タブ行のサブモジュール表示のツールチップ。親リポジトリの所在と、親リポジトリ内でのサブモジュールのパスを示す。サブモジュールでないときは空。
	/// </summary>
	[ObservableProperty]
	public partial string SubmoduleBannerTooltip { get; set; } = string.Empty;

	/// <summary>
	/// 現在地のリポジトリがサブモジュールかどうか。タブ行のサブモジュール表示の出し入れに用いる。
	/// </summary>
	public bool IsSubmodule => SubmoduleBannerText.Length > 0;

	/// <summary>
	/// コミットログで選択した項目(コミットまたは WIP 行)の変更ファイルを束ねたグループ。右の変更ファイル一覧に表示する。項目を選ぶたびに読み直して差し替える。
	/// </summary>
	public ObservableCollection<DiffFileGroup> SelectedChangeGroups { get; } = new();

	/// <summary>
	/// 右の変更ファイル一覧を表示するかどうか。コミットログの項目を選んでいるときに true にし、未選択やリポジトリ外では false にして畳む。
	/// </summary>
	[ObservableProperty]
	public partial bool HasSelectedChanges { get; set; }

	/// <summary>
	/// コミットログで選択中のコミットの詳細。右の変更ファイル一覧の見出しに、件名・本文・作者・親・完全なハッシュを示すために用いる。WIP 行を選んでいるときや、未選択・リポジトリ外では null。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsCommitSelected))]
	public partial CommitDetail? SelectedCommitDetail { get; set; }

	/// <summary>
	/// コミットログでコミットを選んでいて、その詳細を読み終えているかどうか。true のときだけ右のペインの見出しにコミットの詳細を出す。
	/// </summary>
	public bool IsCommitSelected => SelectedCommitDetail is not null;

	/// <summary>
	/// コミットログで選択中の項目が HEAD のコミットかどうか。true のときだけ詳細に修正(amend)の入口を出す。amend が差し替えられるのは HEAD だけであり、また作業ツリーに変更が無いと WIP 行自体が現れずコミット欄も出ないため、HEAD のコミットを選ぶ道がメッセージだけを直す唯一の入口になる。スタッシュは実体がコミットでも HEAD にはならない。
	/// </summary>
	[ObservableProperty]
	public partial bool IsHeadCommitSelected { get; set; }

	/// <summary>
	/// 選択中のコミットの親を、詳細に並べるリンクとして持つ。マージコミットでは複数、ルートコミットでは空。押されたコミットログの表示範囲外の親は飛べないため、リンクを組む時点で飛べるかどうかを見定めておく。
	/// </summary>
	public ObservableCollection<CommitParentLink> SelectedCommitParents { get; } = new();

	/// <summary>
	/// 選択中の対象に変更ファイルが 1 件も無いかどうか。空のコミットを選んだときなどに true になり、変更ファイル一覧の代わりに案内文を出すために用いる。
	/// </summary>
	[ObservableProperty]
	public partial bool SelectedChangesEmpty { get; set; }

	/// <summary>
	/// コミットログで選択中の項目が、作業ツリーの WIP 行かどうか。true のときだけ変更ファイル一覧の下にコミット欄を出す。コミットの差分を見ているときは false。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanCommit))]
	[NotifyPropertyChangedFor(nameof(CanComposeCommit))]
	public partial bool IsWorkingTreeSelected { get; set; }

	/// <summary>
	/// 現在表示中の作業ツリーの変更に、ステージ済みのものが 1 件でもあるかどうか。通常のコミットはステージ済みが無いと行えないため、コミットボタンの可否に用いる。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanCommit))]
	[NotifyPropertyChangedFor(nameof(CanComposeCommit))]
	public partial bool HasStagedChanges { get; set; }

	/// <summary>
	/// コミット欄に入力中のメッセージ。1 行目を件名、空行を挟んだ以降を本文とする git の流儀に沿って、そのまま全文をコミットへ渡す。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanCommit))]
	public partial string CommitMessage { get; set; } = string.Empty;

	/// <summary>
	/// コミット時に、新しいコミットを作らず直前のコミット(HEAD)を差し替える(amend する)かどうか。true にした時点で、まだ何も入力していなければ直前のコミットのメッセージを引き継いで編集できるようにする。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CanCommit))]
	[NotifyPropertyChangedFor(nameof(CanComposeCommit))]
	public partial bool IsAmend { get; set; }

	/// <summary>
	/// 今コミットを組み立てられる状態かどうか。作業ツリーを選んでいて、ステージ済みが 1 件以上あるか、あるいは amend を入れているときに true。false のときはコミット欄からメッセージ欄とコミットボタンを畳み、amend のチェックボックスだけを残す。amend はステージ済みが無くても直前のコミットのメッセージを直す手段として行えるため、そのチェックボックスを欄の外に残しておかないとメッセージ欄を開く手立てが無くなる。
	/// </summary>
	public bool CanComposeCommit => IsWorkingTreeSelected && (IsAmend || HasStagedChanges);

	/// <summary>
	/// 今の状態でコミットを行えるかどうか。作業ツリーを選んでいて、メッセージが空でなく、かつ通常コミットならステージ済みが 1 件以上ある(amend のときはステージ済みが無くてもメッセージの修正として行える)ときに true。コミットボタンの可否に用いる。
	/// </summary>
	public bool CanCommit => IsWorkingTreeSelected && !string.IsNullOrWhiteSpace(CommitMessage) && (IsAmend || HasStagedChanges);

	/// <summary>
	/// コミット欄の上に示す、これからのコミットに使われる身元の表示文字列。通常は現在の署名 1 人分、amend で作者とコミッターが異なるときは両者を並べた形になる。リポジトリ外や未設定のときは空。
	/// </summary>
	[ObservableProperty]
	public partial string CommitIdentityText { get; set; } = string.Empty;

	/// <summary>
	/// リポジトリに居るのに user.name / user.email が未設定で、コミットの署名を作れない状態かどうか。true のときコミット欄の身元表示を未設定の警告へ差し替え、コミットを実行してから失敗で気付くのではなく、書き始める前に設定漏れへ気付けるようにする。
	/// </summary>
	[ObservableProperty]
	public partial bool CommitIdentityMissing { get; set; }

	/// <summary>
	/// タグダイアログに示す、注釈付きタグへタグの作者として刻まれる見込みの身元の表示文字列。注釈付きタグの署名もコミットと同じ git config の user.name / user.email から作られるため、コミットに使われる身元をそのまま用いる。リポジトリ外や未設定のときは空。軽量タグは署名を持たないため、この表示は注釈付きタグを作るときにだけ意味を持つ。
	/// </summary>
	public string TagIdentityText => commitIdentity is null ? string.Empty : CoreLoc.Format("TagIdentityTagger", commitIdentity.Display);

	/// <summary>
	/// タグダイアログに示す、user.name / user.email が未設定で注釈付きタグの署名を作れない旨の文。設定済みのときやリポジトリ外では空。タグを付けてから失敗で気付くのではなく、ダイアログを開いた時点で設定漏れへ気付けるようにするために用いる。
	/// </summary>
	public string TagIdentityMissingText => IsRepository && commitIdentity is null ? CoreLoc.Get("TagIdentityMissing") : string.Empty;

	/// <summary>
	/// サイドバーのお気に入りペインに表示するフォルダーの一覧。追加・削除のたびに永続化する。
	/// </summary>
	public ObservableCollection<FavoriteItem> Favorites { get; } = new();

	/// <summary>
	/// お気に入りペインのツリー表示に載せるノードの森。<see cref="Favorites"/> の各パスの階層関係から導出したもので、お気に入りが増減するたびに組み直す。
	/// </summary>
	public ObservableCollection<FavoriteNodeViewModel> FavoriteTree { get; } = new();

	/// <summary>
	/// お気に入りペインをツリー表示にするかどうか。false のときは登録順の一覧を平らに並べる。切り替えは <see cref="SetShowFavoritesTree"/> で行い、セッションの記憶として保存する。
	/// </summary>
	[ObservableProperty]
	public partial bool ShowFavoritesTree { get; set; }

	/// <summary>
	/// サイドバーの履歴ペインに表示する、訪れたフォルダーの一覧。新しい順に並ぶ。移動のたびに先頭へ積み、上限を超えた分は古いものから捨てて永続化する。
	/// </summary>
	public ObservableCollection<HistoryItem> History { get; } = new();

	/// <summary>
	/// サイドバーの場所ペインに表示する、OS があらかじめ用意しているフォルダーの一覧。顔ぶれは OS が決めるため増減させられず、起動時に一度読み込むだけで永続化もしない。
	/// </summary>
	public ObservableCollection<PlaceItem> Places { get; } = new();

	/// <summary>
	/// 「戻る」で辿れる過去の現在地。末尾が直前にいたフォルダー。通常の移動のたびに移動前の現在地を末尾へ積み、上限を超えた分は古い先頭から捨てる。
	/// </summary>
	private readonly List<string> backStack = new();

	/// <summary>
	/// 「進む」で辿れる、戻る操作で離れた現在地。末尾が直前に戻る元だったフォルダー。戻る・進む以外の移動で足取りが分岐したら、元の進む先は辿れなくなるため空へ戻す。
	/// </summary>
	private readonly List<string> forwardStack = new();

	/// <summary>
	/// 戻る・進むによる移動の最中かどうか。履歴を辿る移動では移動前の現在地を戻る側へ積み直さないための旗。
	/// </summary>
	private bool navigatingThroughHistory;

	/// <summary>
	/// 「戻る」で辿れる過去の現在地があるかどうか。アドレスバー左の戻るボタンの可否に用いる。
	/// </summary>
	[ObservableProperty]
	public partial bool CanGoBack { get; set; }

	/// <summary>
	/// 「進む」で辿れる現在地があるかどうか。アドレスバー左の進むボタンの可否に用いる。
	/// </summary>
	[ObservableProperty]
	public partial bool CanGoForward { get; set; }

	/// <summary>
	/// 現在地に親フォルダーがあるかどうか。アドレスバー左の上へボタンの可否に用いる。ドライブのルートなど、これ以上遡れない場所では false になる。
	/// </summary>
	[ObservableProperty]
	public partial bool CanGoUp { get; set; }

	/// <summary>
	/// アドレスバーに表示する現在地のパンくず。ルートから現在フォルダーまでの各階層を順に並べる。
	/// </summary>
	public ObservableCollection<PathSegment> PathSegments { get; } = new();

	/// <summary>
	/// 現在地フォルダーのフルパス。アドレスバーの編集モードで初期表示するテキストにも用いる。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(FileStatusText))]
	[NotifyPropertyChangedFor(nameof(IsCurrentPathFavorite))]
	[NotifyPropertyChangedFor(nameof(CurrentFavorite))]
	[NotifyPropertyChangedFor(nameof(CurrentFolderName))]
	public partial string CurrentPath { get; set; } = string.Empty;

	/// <summary>
	/// 現在地フォルダーの表示名。複数のウィンドウをタスクバーや Alt+Tab の一覧で見分けられるよう、ウィンドウのタイトルに用いる。導出の規則は <see cref="GetFolderDisplayName"/> に依る。現在地が未設定なら空文字列。
	/// </summary>
	public string CurrentFolderName => GetFolderDisplayName(CurrentPath, recycleBinFolder);

	/// <summary>
	/// 現在地フォルダーがお気に入りに登録済みかどうか。アドレスバーの星ボタンの見た目と、押されたときに追加と削除のどちらを行うかの判断に用いる。現在地の移動と、お気に入りの増減の双方に追随して変化する。
	/// </summary>
	public bool IsCurrentPathFavorite => IsFavorite(CurrentPath);

	/// <summary>
	/// 現在地フォルダーを指す登録済みのお気に入り。お気に入りペインの一覧表示で現在地の項目を選択状態にするために用いる。現在地が未登録なら null。現在地の移動と、お気に入りの増減の双方に追随して変化する。
	/// </summary>
	public FavoriteItem? CurrentFavorite => FindFavorite(CurrentPath);

	/// <summary>
	/// サイドバーのディレクトリツリーで現在地まで展開・選択するためのノード列。ルート(ドライブ)から現在地フォルダーまでの各階層を順に並べる。展開とスクロール表示はツリー描画側がこの列を辿って行う。ツリー上に該当ノードが無い(隠し・システム属性のフォルダーを経由するなど、ツリーが列挙しない階層を含む)場合は null。
	/// </summary>
	[ObservableProperty]
	public partial IReadOnlyList<DirectoryNodeViewModel>? SelectedNodePath { get; set; }

	/// <summary>
	/// クライアント領域のファイル一覧ビューに表示する、現在地フォルダー直下の項目(サブフォルダーとファイル)。絞り込みの有無に依らず全項目を保持する原本で、検索はこの並び順を崩さずヒットした項目だけを <see cref="VisibleEntries"/> へ写す。
	/// </summary>
	public ObservableCollection<FileSystemEntryBase> Entries { get; } = new();

	/// <summary>
	/// ファイル一覧ビューの絞り込みに用いる検索語。ファイル専用ツールバーの検索ボックスへ入力された文字列を保持し、変化するたびに <see cref="VisibleEntries"/> をヒットした項目だけへ絞り込む。空のときは絞り込みを行わない。
	/// </summary>
	[ObservableProperty]
	public partial string FileSearchQuery { get; set; } = string.Empty;

	/// <summary>
	/// 現在ファイル一覧を検索語で絞り込んでいるかどうか。検索語が空でないときに true になる。true のときファイル一覧ビューは <see cref="VisibleEntries"/> を、そうでないときは <see cref="Entries"/> をそのまま表示する。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(FilesSource))]
	[NotifyPropertyChangedFor(nameof(IsSubfolderSearchOffered))]
	public partial bool IsFiltering { get; set; }

	/// <summary>
	/// 検索語にヒットした項目だけを、<see cref="Entries"/> の並び順のまま写したコレクション。絞り込み中にファイル一覧ビューが表示する。原本の <see cref="Entries"/> には手を入れず、ここへヒットした項目だけを移すことで、絞り込みを解けば原本の全項目へ戻れるようにする。サブフォルダーの検索で一致した項目は、現在地の直下の項目の後ろへ、見付かった順に続く。
	/// </summary>
	public ObservableCollection<FileSystemEntryBase> VisibleEntries { get; } = new();

	/// <summary>
	/// サブフォルダーの検索の進み具合。検索語が空になると <see cref="SubfolderSearchState.Idle"/> へ戻る。現在地の移動も検索語を空にするため、同じく戻る。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(SubfolderSearchText))]
	[NotifyPropertyChangedFor(nameof(CanSearchSubfolders))]
	public partial SubfolderSearchState SubfolderSearch { get; set; }

	/// <summary>
	/// サブフォルダーの検索で一致し、一覧に表示している項目の数。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(SubfolderSearchText))]
	public partial int SubfolderHitCount { get; set; }

	/// <summary>
	/// サブフォルダーの検索の案内を一覧の末尾に表示するかどうか。検索語で絞り込んでいる間だけ true になる。ごみ箱はサブフォルダーを持たないため、常に false になる。
	/// </summary>
	public bool IsSubfolderSearchOffered => IsFiltering && !IsRecycleBin;

	/// <summary>
	/// サブフォルダーの検索を開始できるかどうか。サブフォルダーをまだ検索していないときだけ true になる。
	/// </summary>
	public bool CanSearchSubfolders => SubfolderSearch == SubfolderSearchState.Idle;

	/// <summary>
	/// 一覧の末尾に表示する、サブフォルダーの検索の案内文。検索の前は検索の開始を促し、検索の最中と後は一致した項目の数を示す。
	/// </summary>
	public string SubfolderSearchText
	{
		get
		{
			switch (SubfolderSearch)
			{
				case SubfolderSearchState.Searching:
					return CoreLoc.Format("SubfolderSearchRunning", SubfolderHitCount);

				case SubfolderSearchState.Completed:
					if (SubfolderHitCount == 0)
						return CoreLoc.Get("SubfolderSearchNoMatch");
					else
						return CoreLoc.Format("SubfolderSearchCompleted", SubfolderHitCount);

				case SubfolderSearchState.Truncated:
					return CoreLoc.Format("SubfolderSearchTruncated", SubfolderHitCount);

				default:
					return CoreLoc.Get("SubfolderSearchOffer");
			}
		}
	}

	/// <summary>
	/// ファイル一覧ビューが表示する項目の供給元。絞り込み中はヒットした項目だけの <see cref="VisibleEntries"/> を、そうでないときは全項目の <see cref="Entries"/> を返す。絞り込みの入り切りに応じて供給元を差し替えるため、<see cref="IsFiltering"/> の変化とともに変化を通知する。
	/// </summary>
	public System.Collections.IEnumerable FilesSource => IsFiltering ? VisibleEntries : Entries;

	/// <summary>
	/// 現在地フォルダー直下にあるフォルダーの数。ステータスバーの件数表示に用いる。<see cref="Entries"/> の増減に追随して更新する。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(FileStatusText))]
	public partial int DirectoryCount { get; set; }

	/// <summary>
	/// 現在地フォルダー直下にあるファイルの数。ステータスバーの件数表示に用いる。<see cref="Entries"/> の増減に追随して更新する。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(FileStatusText))]
	public partial int FileCount { get; set; }

	/// <summary>
	/// ファイル一覧で現在選択されている項目の数。ステータスバーの選択件数表示に用いる。選択の把握はビュー側の責務のため、選択が変わるたびにビューが設定する。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(FileStatusText))]
	public partial int SelectedEntryCount { get; set; }

	/// <summary>
	/// ファイル一覧ビューのステータスバーに表示する状態文。現在地フォルダー直下のフォルダー数とファイル数を示し、項目を選択しているときはその件数を続けて添える。現在地が未設定のときは操作を促す案内文にする。
	/// </summary>
	public string FileStatusText
	{
		get
		{
			if (string.IsNullOrEmpty(CurrentPath))
			{
				return CoreLoc.Get("StatusSelectFolderForCounts");
			}

			var text = CoreLoc.Format("StatusFolderFileCounts", DirectoryCount, FileCount);
			if (SelectedEntryCount > 0)
			{
				text += " | " + CoreLoc.Format("StatusSelectedItemCount", SelectedEntryCount);
			}

			return text;
		}
	}

	/// <summary>
	/// 現在地がごみ箱かどうか。ごみ箱は掲げる列も行える操作も通常のフォルダーとは異なるため、一覧の列見出し・行の見た目・右クリックメニューはこの値で出し分ける。ごみ箱では git 管理下の判定そのものを行わないため、常にファイル一覧ビューに固定される。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(IsSubfolderSearchOffered))]
	public partial bool IsRecycleBin { get; set; }

	/// <summary>
	/// 現在地フォルダーが git 管理下かどうか。リポジトリのときのみ前回のビューを復元し、ビュー切替をそのリポジトリの記憶へ書き戻す。
	/// </summary>
	[ObservableProperty]
	public partial bool IsRepository { get; set; }

	/// <summary>
	/// クライアント領域に現在表示しているビュー。リポジトリのフォルダーではタブで切り替え、非リポジトリのフォルダーでは常に <see cref="ClientView.Files"/> に固定する。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(ShowMergeUpstream))]
	public partial ClientView ActiveView { get; set; } = ClientView.Files;

	/// <summary>
	/// サイドバーに現在表示しているペイン。ツールバーのボタンで切り替え、切り替えるたびに永続化して再起動をまたいで復元する。
	/// </summary>
	[ObservableProperty]
	public partial SidebarPane ActiveSidebarPane { get; set; } = SidebarPane.Tree;

	/// <summary>
	/// サイドバーを表示しているかどうか。ツールバーでアクティブなペインのボタンをもう一度押すか Ctrl+B で畳み、畳んでいる状態でいずれかのペインのボタンか Ctrl+B を押すと開き直す。値の変更は永続化し、再起動をまたいで保つ。
	/// </summary>
	[ObservableProperty]
	public partial bool IsSidebarVisible { get; set; } = true;

	/// <summary>
	/// 前回保存したサイドバーの幅(DIP)。起動時にビュー側がこの値でサイドバー列の幅を復元する。保存がまだ無ければ null で、その場合はビュー側の既定幅で開く。ドラッグでの変更は <see cref="SaveSidebarWidth"/> を通じて永続化する。
	/// </summary>
	public double? SidebarWidth { get; private set; }

	/// <summary>
	/// 前回保存したコミットログの変更ファイル一覧ペインの幅(DIP)。変更ファイル一覧を開くたびにビュー側がこの値でその列の幅を復元する。保存がまだ無ければ null で、その場合はビュー側の既定幅で開く。ドラッグでの変更は <see cref="SaveChangesPanelWidth"/> を通じて永続化する。
	/// </summary>
	public double? ChangesPanelWidth { get; private set; }

	/// <summary>
	/// 前回保存した、分割表示で上下の合計に対してコミットログのペインが占める割合(0〜1)。分割表示へ切り替えるたびにビュー側がこの値で上下の配分を復元する。保存がまだ無ければ null で、その場合はビュー側の既定の配分で開く。ドラッグでの変更は <see cref="SaveSplitLogRatio"/> を通じて永続化する。
	/// </summary>
	public double? SplitLogRatio { get; private set; }

	/// <summary>
	/// ファイル一覧の表示モード。切り替えは <see cref="SetFilesViewMode"/> を通じて行い、フォルダーごとの記憶と既定のモードへ書き込んで永続化する。フォルダーを開くとその都度、開いたフォルダーの記憶(無ければ既定)で上書きされる。
	/// </summary>
	[ObservableProperty]
	public partial FileViewMode FilesViewMode { get; set; } = FileViewMode.Details;

	/// <summary>
	/// ファイル一覧を並べる基準の列。列見出しのクリック(<see cref="SortEntriesBy"/>)か、空欄の右クリックメニューの並び替え(<see cref="SetSortState"/>)で切り替える。
	/// </summary>
	[ObservableProperty]
	public partial FileSortColumn SortColumn { get; set; } = FileSortColumn.Name;

	/// <summary>
	/// ファイル一覧の並び順が昇順かどうか。同じ列見出しを再びクリックすると反転し、空欄の右クリックメニューの並び替えでは昇順・降順を直接選べる。
	/// </summary>
	[ObservableProperty]
	public partial bool SortAscending { get; set; } = true;

	/// <summary>
	/// ファイル一覧でフォルダーをファイルより先頭にまとめて並べるかどうか。false のときはフォルダーとファイルを区別せず、並び基準の列の値だけで混ぜて並べる。切り替えは <see cref="SetSortFoldersFirst"/> を通じて行う。値の変更を永続化し、再起動をまたいで保つ。
	/// </summary>
	[ObservableProperty]
	public partial bool SortFoldersFirst { get; set; } = true;

	/// <summary>
	/// ファイル一覧とディレクトリツリーに隠しファイル・隠しフォルダーを表示するかどうか。切り替えは <see cref="SetShowHiddenFiles"/> を通じて行い、変更を <see cref="fileSystem"/> へ伝えたうえで一覧とツリーを読み直す。値の変更を永続化し、再起動をまたいで保つ。
	/// </summary>
	[ObservableProperty]
	public partial bool ShowHiddenFiles { get; set; }

	/// <summary>
	/// アドレスバー行に戻るボタンを表示するかどうか。行の右クリックメニューで切り替える。値の変更は自動で永続化し、再起動をまたいで保つ。
	/// </summary>
	[ObservableProperty]
	public partial bool ShowBackButton { get; set; } = true;

	/// <summary>
	/// アドレスバー行に進むボタンを表示するかどうか。行の右クリックメニューで切り替える。値の変更は自動で永続化し、再起動をまたいで保つ。
	/// </summary>
	[ObservableProperty]
	public partial bool ShowForwardButton { get; set; } = true;

	/// <summary>
	/// 進むボタンに足取りのドロップダウンを添えるかどうか。false のときは進むボタンをドロップダウンの無いボタンとして出す。進むボタン自体を隠しているときは意味を持たない。値の変更は自動で永続化し、再起動をまたいで保つ。
	/// </summary>
	[ObservableProperty]
	public partial bool ShowForwardDropDown { get; set; } = true;

	/// <summary>
	/// アドレスバー行に上へボタンを表示するかどうか。行の右クリックメニューで切り替える。値の変更は自動で永続化し、再起動をまたいで保つ。
	/// </summary>
	[ObservableProperty]
	public partial bool ShowUpButton { get; set; } = true;

	/// <summary>
	/// 上へボタンに上位フォルダー一覧のドロップダウンを添えるかどうか。false のときは上へボタンをドロップダウンの無いボタンとして出す。上へボタン自体を隠しているときは意味を持たない。値の変更は自動で永続化し、再起動をまたいで保つ。
	/// </summary>
	[ObservableProperty]
	public partial bool ShowUpDropDown { get; set; } = true;

	/// <summary>
	/// アドレスバー行に、現在地のお気に入り登録を切り替えるボタンを表示するかどうか。行の右クリックメニューで切り替える。値の変更は自動で永続化し、再起動をまたいで保つ。
	/// </summary>
	[ObservableProperty]
	public partial bool ShowFavoriteButton { get; set; } = true;

	/// <summary>
	/// 保存済みのアドレスバー行のボタンの表示・非表示を復元している最中かどうか。復元による値の代入をそのまま保存し返さないよう、この間は永続化を控える。
	/// </summary>
	private bool restoringToolBarLayout;

	/// <summary>
	/// フォルダーごとに、そのフォルダーで明示的に選ばれたファイル一覧の並び順を覚えておく辞書。キーはフォルダーのフルパスを正規化したもの。明示的に並べ替えたフォルダーだけが載る。フォルダーを開くたびにここを引き当て、無ければ <see cref="defaultSort"/> を用いる。<see cref="sortStore"/> を通じて永続化する。
	/// </summary>
	private readonly Dictionary<string, FileSortState> sortByFolder = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// まだ並び順を保存していないフォルダーへ適用する既定の並び。最後に並べ替えた並びを覚えておき、未保存のフォルダーはこれを引き継ぐ。<see cref="sortStore"/> を通じて永続化する。
	/// </summary>
	private FileSortState defaultSort = new(FileSortColumn.Name, true);

	/// <summary>
	/// フォルダーごとに、そのフォルダーで明示的に選ばれたファイル一覧の表示モードを覚えておく辞書。キーはフォルダーのフルパスを正規化したもの。明示的に切り替えたフォルダーだけが載る。フォルダーを開くたびにここを引き当て、無ければ <see cref="defaultFileView"/> を用いる。<see cref="fileViewStore"/> を通じて永続化する。
	/// </summary>
	private readonly Dictionary<string, FileViewMode> fileViewByFolder = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// まだ表示モードを保存していないフォルダーへ適用する既定のモード。最後に切り替えたモードを覚えておき、未保存のフォルダーはこれを引き継ぐ。<see cref="fileViewStore"/> を通じて永続化する。
	/// </summary>
	private FileViewMode defaultFileView = FileViewMode.Details;

	/// <summary>
	/// リポジトリごとに最後に選んでいたビューを覚えておく辞書。キーはリポジトリの作業ツリーのフルパス。同じリポジトリへ戻ったとき前回のビューを復元するために用いる。<see cref="viewStore"/> を通じて永続化し、再起動をまたいで保つ。初めて訪れるリポジトリはここに載らず、既定でコミットログを表示する。
	/// </summary>
	private readonly Dictionary<string, ClientView> viewByRepository = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// 現在地が属するリポジトリの作業ツリーのフルパス。git 管理下でなければ null。ビュー切替を <see cref="viewByRepository"/> へ記憶する際のキーに用いる。
	/// </summary>
	private string? currentRepositoryWorkingDirectory;

	/// <summary>
	/// 現在地が属するリポジトリの .git ディレクトリのフルパス。git 管理下でなければ null。選択したコミットや作業ツリーの変更ファイルを取得する際の対象に用いる。
	/// </summary>
	private string? currentGitPath;

	/// <summary>
	/// 右の変更ファイル一覧に現在表示している対象の項目。読み直しのとき、作業ツリーを表示中であれば変更ファイル一覧も最新化する判断に用いる。未選択のときは null。
	/// </summary>
	private ICommitLogItem? selectedLogItem;

	/// <summary>
	/// 直近の変更ファイル読み込み要求を識別する世代番号。項目を素早く選び替えたとき、後から始まった読み込みの結果で先行する読み込みの結果を上書きしないために用いる。
	/// </summary>
	private int changesGeneration;

	/// <summary>
	/// 現在地リポジトリの作業ツリーの未コミットの変更の集計。コミットログ先頭の WIP 行(<see cref="CommitGroups"/> の先頭グループ)を組み立てる元にする。git 管理下でないフォルダーや変更が無いときは <see cref="WorkingTreeStatus.Empty"/>。
	/// </summary>
	private WorkingTreeStatus workingTree = WorkingTreeStatus.Empty;

	/// <summary>
	/// 現在地リポジトリで、これからのコミットに作者・コミッターとして使われる見込みの身元。user.name / user.email が未設定のときやリポジトリ外では null。
	/// </summary>
	private CommitIdentity? commitIdentity;

	/// <summary>
	/// 現在地リポジトリの HEAD のコミットの作者。amend では作者がこのまま保たれるため、amend 時の身元表示に用いる。コミットがまだ無いときやリポジトリ外では null。
	/// </summary>
	private CommitIdentity? headAuthorIdentity;

	/// <summary>
	/// 現在のリポジトリで読み込むコミットの上限。フォルダーを移るたびに 1 ページ分へ戻し、追加読み込みのたびに 1 ページ分ずつ広げる。読み直しではこの上限を保ち、追加読み込みで広げた範囲をそのまま維持する。
	/// </summary>
	private int commitLimit = CommitPageSize;

	/// <summary>
	/// 読み込み済みの範囲より前に、まだ古いコミットが残っているかどうか。コミットログ末尾の行を、追加読み込みの誘いにするか、これより前にコミットが無い旨の案内にするかの決め手にする。
	/// </summary>
	private bool hasMoreCommits;

	/// <summary>
	/// 追加読み込みの最中かどうか。ボタンの連打で読み込みが重ならないようにするために用いる。
	/// </summary>
	private bool loadingMoreCommits;

	/// <summary>
	/// 最後のコミットの下端に生きているレーン。コミットログ末尾の行へ渡し、まだ読み込んでいない古いコミットへ続く軌道をそのまま縦線として描かせる。
	/// </summary>
	private IReadOnlyList<GraphLane> trailingLanes = [];

	/// <summary>
	/// 直近のグラフ計算で、WIP 行から HEAD へ下ろすレーンを起こしたかどうか。WIP 行の描き方(下の行へ連ねる点線か、行き先が未読込であることを示す切れ端か)を決めるのに用いる。
	/// </summary>
	private bool hasWorkingTreeLane;

	/// <summary>
	/// 参照ピッカーのために読み込んだ、現在地リポジトリのすべてのブランチとタグの控え。絞り込みのたびにここからグループを組み直す。リポジトリを移るときに空へ戻す。
	/// </summary>
	private IReadOnlyList<RepoRefItem> allRefs = [];

	/// <summary>
	/// 参照ピッカーの現在の検索語。空のときは絞り込まない。
	/// </summary>
	private string refQuery = string.Empty;

	/// <summary>
	/// 参照ピッカーの参照を一度でも読み込めたかどうか。まだ読み込んでいない間は、該当なしの案内を出さないために用いる。
	/// </summary>
	private bool refsLoaded;

	/// <summary>
	/// 現在監視しているフォルダーと .git ディレクトリのパス。読み直しのたびに監視を無駄に張り替えないよう、対象が変わったときだけ張り替えるための直近値。
	/// </summary>
	private string? watchedFolder;
	private string? watchedGitPath;

	/// <summary>
	/// ルートとなるドライブを列挙してツリーへ読み込む。
	/// </summary>
	/// <param name="fileSystem">フォルダー列挙に用いるサービス。</param>
	/// <param name="gitService">リポジトリ検出とコミットログ取得に用いるサービス。</param>
	/// <param name="favoritesStore">お気に入り一覧の読み書きに用いるストア。</param>
	/// <param name="sessionStore">前回表示していた現在地フォルダーの読み書きに用いるストア。</param>
	/// <param name="historyStore">訪れたフォルダーの履歴の読み書きに用いるストア。</param>
	/// <param name="sortStore">フォルダーごとのファイル一覧の並び順の読み書きに用いるストア。</param>
	/// <param name="fileViewStore">フォルダーごとのファイル一覧の表示モードの読み書きに用いるストア。</param>
	/// <param name="viewStore">リポジトリごとの最後のビューの読み書きに用いるストア。</param>
	/// <param name="folderWatcher">現在地フォルダーとリポジトリの変化を監視するサービス。</param>
	/// <param name="uiDispatcher">監視の通知を UI スレッドへ戻すためのディスパッチャー。</param>
	/// <param name="recycleBin">ファイル一覧の項目をごみ箱へ送るのに用いるサービス。</param>
	/// <param name="recycleBinFolder">ごみ箱を現在地として開き、その中身を読み書きするのに用いるサービス。</param>
	/// <param name="clipboard">ファイル一覧の項目のコピー・切り取り・貼り付けに用いるサービス。</param>
	/// <param name="placesProvider">OS があらかじめ用意しているフォルダーの一覧を引くのに用いるサービス。</param>
	public ShellViewModel(FileSystemService fileSystem, GitService gitService, IFavoritesStore favoritesStore, ISessionStore sessionStore, WindowSessionContext windowSession, IHistoryStore historyStore, ISortStore sortStore, IFileViewStore fileViewStore, IClientViewStore viewStore, FolderWatcher folderWatcher, IUiDispatcher uiDispatcher, IRecycleBin recycleBin, IRecycleBinFolder recycleBinFolder, IClipboardService clipboard, IPlacesProvider placesProvider)
	{
		this.fileSystem = fileSystem;
		this.gitService = gitService;
		this.favoritesStore = favoritesStore;
		this.sessionStore = sessionStore;
		this.windowSession = windowSession;
		this.historyStore = historyStore;
		this.sortStore = sortStore;
		this.fileViewStore = fileViewStore;
		this.viewStore = viewStore;
		this.folderWatcher = folderWatcher;
		this.uiDispatcher = uiDispatcher;
		this.recycleBin = recycleBin;
		this.recycleBinFolder = recycleBinFolder;
		this.clipboard = clipboard;
		this.placesProvider = placesProvider;

		// 監視の通知はスレッドプール上で届くため、UI スレッドへ戻してから現在地を読み直す。
		this.folderWatcher.Changed += OnWatchedChanged;

		// ごみ箱の変化はファイルシステムの監視では拾えないため別の経路で届くが、読み直しの契機としては同じ扱いでよい。
		this.recycleBinFolder.Changed += OnWatchedChanged;

		// クリップボードの中身が入れ替わったら、切り取り中の項目の淡色表示を現状へ合わせ直す。別の内容のコピー・切り取りや、貼り付け後・他アプリによる書き換えでの解除もこの経路で追随する。通知の届くスレッドは定まらないため UI スレッドへ戻す。
		this.clipboard.ContentChanged += OnClipboardContentChanged;

		// ファイル一覧の項目が増減するたびにフォルダー数・ファイル数を追随させる。増減した項目の分だけ数を足し引きする差分更新にして、項目の一括追加でも項目数に対して線形の手間に収める。
		Entries.CollectionChanged += OnEntriesChanged;

		// お気に入りは、アドレスバーの星ボタンだけでなく、ツリーやファイル一覧の右クリックメニュー、お気に入りペインからも増減する。どの経路の増減でも現在地の登録状態の表示が追随するよう、コレクションの変化そのものを契機に通知する。
		Favorites.CollectionChanged += OnFavoritesChanged;

		LoadRoots();
		LoadFavorites();
		LoadHistory();
		LoadPlaces();
		LoadSortPreferences();
		LoadFileViewPreferences();
		LoadViewPreferences();
		LoadSessionPreferences();
	}










	/// <summary>
	/// 利用可能なドライブをツリーのルート項目として読み込む。
	/// </summary>
	private void LoadRoots()
	{
		foreach (var entry in fileSystem.GetRoots())
		{
			RootItems.Add(new DirectoryNodeViewModel(fileSystem, entry.Name, entry.FullPath, fileSystem.HasSubDirectories(entry.FullPath), entry.IsHidden));
		}
	}




	/// <summary>
	/// 保存済みのお気に入りをストアから読み込み、<see cref="Favorites"/> に反映する。
	/// </summary>
	private void LoadFavorites()
	{
		foreach (var item in favoritesStore.Load())
		{
			Favorites.Add(item);
		}
	}




	/// <summary>
	/// 保存済みの履歴をストアから読み込み、<see cref="History"/> に反映する。保存時の並び(新しい順)をそのまま保つ。
	/// </summary>
	private void LoadHistory()
	{
		foreach (var item in historyStore.Load())
		{
			History.Add(item);
		}
	}




	/// <summary>
	/// OS があらかじめ用意しているフォルダーを引き、<see cref="Places"/> に反映する。
	/// </summary>
	private void LoadPlaces()
	{
		foreach (var item in placesProvider.GetPlaces())
		{
			Places.Add(item);
		}
	}




	/// <summary>
	/// 保存済みの並び順の記憶をストアから読み込み、既定の並びと <see cref="sortByFolder"/> に反映する。あわせて、初期表示の並び基準を既定の並びに合わせる。フォルダーを開くとその都度、開いたフォルダーの記憶(無ければ既定)で上書きされる。
	/// </summary>
	private void LoadSortPreferences()
	{
		var preferences = sortStore.Load();
		defaultSort = preferences.Default;

		foreach (var pair in preferences.Folders)
		{
			sortByFolder[NormalizeKey(pair.Key)] = pair.Value;
		}

		SortColumn = defaultSort.Column;
		SortAscending = defaultSort.Ascending;
	}




	/// <summary>
	/// 保存済みの表示モードの記憶をストアから読み込み、既定のモードと <see cref="fileViewByFolder"/> に反映する。あわせて、初期表示のモードを既定のモードに合わせる。フォルダーを開くとその都度、開いたフォルダーの記憶(無ければ既定)で上書きされる。
	/// </summary>
	private void LoadFileViewPreferences()
	{
		var preferences = fileViewStore.Load();
		defaultFileView = preferences.Default;

		foreach (var pair in preferences.Folders)
		{
			fileViewByFolder[NormalizeKey(pair.Key)] = pair.Value;
		}

		FilesViewMode = defaultFileView;
	}




	/// <summary>
	/// 保存済みの、リポジトリごとの最後のビューをストアから読み込み、<see cref="viewByRepository"/> に反映する。これにより、同じリポジトリへ戻ったとき前回のビューを再起動をまたいで復元できる。
	/// </summary>
	private void LoadViewPreferences()
	{
		foreach (var pair in viewStore.Load())
		{
			viewByRepository[NormalizeKey(pair.Key)] = pair.Value;
		}
	}




	/// <summary>
	/// このウィンドウが引き継いだセッション状態から、サイドバーの表示ペイン・表示状態、サイドバー・変更ファイル一覧ペインの幅、分割表示の配分を <see cref="ActiveSidebarPane"/>・<see cref="IsSidebarVisible"/>・<see cref="SidebarWidth"/>・<see cref="ChangesPanelWidth"/>・<see cref="SplitLogRatio"/> に反映する。引き継ぐものが無ければ表示ペインは既定のフォルダーツリーのまま表示状態で開き、幅と配分は null にしてビュー側の既定で開かせる。あわせて、ウィンドウに依らないアプリ全体の設定をストアから読み込む。
	/// </summary>
	private void LoadSessionPreferences()
	{
		if (windowSession.InitialState?.ActivePane is SidebarPane pane)
		{
			ActiveSidebarPane = pane;
		}

		// サイドバーの表示・非表示を戻す。畳んだまま終了していたら、次の起動も畳んだ状態で開く。
		if (windowSession.InitialState?.SidebarVisible is bool sidebarVisible)
		{
			IsSidebarVisible = sidebarVisible;
		}

		SidebarWidth = windowSession.InitialState?.SidebarWidth;
		ChangesPanelWidth = windowSession.InitialState?.ChangesPanelWidth;
		SplitLogRatio = windowSession.InitialState?.SplitLogRatio;

		// 隠しファイルの表示設定は、最初のフォルダーを読み込むより前にフィルターへ反映しておく。以降の一覧・ツリーの列挙がこの設定に従う。ここでは列挙し直しは不要で、起動時のフォルダー復帰がこの設定で読み込む。
		if (sessionStore.LoadShowHiddenFiles() is bool showHidden)
		{
			ShowHiddenFiles = showHidden;
			fileSystem.IncludeHidden = showHidden;
		}

		// フォルダーを先頭にまとめるかどうかも、最初のフォルダーを読み込むより前に戻しておく。起動時のフォルダー復帰の整列がこの設定に従う。
		if (sessionStore.LoadSortFoldersFirst() is bool foldersFirst)
		{
			SortFoldersFirst = foldersFirst;
		}

		// お気に入りペインの表示(ツリーか一覧か)を戻す。
		if (sessionStore.LoadFavoritesTree() is bool favoritesTree)
		{
			ShowFavoritesTree = favoritesTree;
		}

		// 保存済みのボタンの表示・非表示を戻す。代入のたびに走る永続化を、復元の間だけ止める。
		if (sessionStore.LoadToolBarLayout() is ToolBarLayout layout)
		{
			restoringToolBarLayout = true;
			try
			{
				ShowBackButton = layout.ShowBackButton;
				ShowForwardButton = layout.ShowForwardButton;
				ShowForwardDropDown = layout.ShowForwardDropDown;
				ShowFavoriteButton = layout.ShowFavoriteButton;
				ShowUpButton = layout.ShowUpButton;
				ShowUpDropDown = layout.ShowUpDropDown;
			}
			finally
			{
				restoringToolBarLayout = false;
			}
		}
	}




	/// <summary>
	/// アドレスバー行のボタンの表示・非表示が変わったとき、その全体をセッションの記憶として保存する。
	/// </summary>
	partial void OnShowBackButtonChanged(bool value)
	{
		PersistToolBarLayout();
	}




	/// <inheritdoc cref="OnShowBackButtonChanged"/>
	partial void OnShowForwardButtonChanged(bool value)
	{
		PersistToolBarLayout();
	}




	/// <inheritdoc cref="OnShowBackButtonChanged"/>
	partial void OnShowForwardDropDownChanged(bool value)
	{
		PersistToolBarLayout();
	}




	/// <inheritdoc cref="OnShowBackButtonChanged"/>
	partial void OnShowFavoriteButtonChanged(bool value)
	{
		PersistToolBarLayout();
	}




	/// <inheritdoc cref="OnShowBackButtonChanged"/>
	partial void OnShowUpButtonChanged(bool value)
	{
		PersistToolBarLayout();
	}




	/// <inheritdoc cref="OnShowBackButtonChanged"/>
	partial void OnShowUpDropDownChanged(bool value)
	{
		PersistToolBarLayout();
	}




	/// <summary>
	/// 現在のアドレスバー行のボタンの表示・非表示をセッションの記憶として保存する。保存済みの値を復元している最中は、書き戻す必要が無いため何もしない。
	/// </summary>
	private void PersistToolBarLayout()
	{
		if (restoringToolBarLayout)
		{
			return;
		}

		sessionStore.SaveToolBarLayout(new ToolBarLayout(ShowBackButton, ShowForwardButton, ShowForwardDropDown, ShowFavoriteButton, ShowUpButton, ShowUpDropDown));
	}




	/// <summary>
	/// ファイル一覧の項目が増減したとき、増減した項目の分だけフォルダー数とファイル数を更新する。全項目を数え直さず差分だけを反映することで、項目の一括追加でも項目数に対して線形の手間に収める。一覧を空にする操作(<see cref="NotifyCollectionChangedAction.Reset"/>)では数を 0 に戻す。並べ替えによる移動は数を変えないため何もしない。
	/// </summary>
	private void OnEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		switch (e.Action)
		{
			case NotifyCollectionChangedAction.Add:
				ApplyCountDelta(e.NewItems, 1);
				break;

			case NotifyCollectionChangedAction.Remove:
				ApplyCountDelta(e.OldItems, -1);
				break;

			case NotifyCollectionChangedAction.Replace:
				ApplyCountDelta(e.OldItems, -1);
				ApplyCountDelta(e.NewItems, 1);
				break;

			case NotifyCollectionChangedAction.Reset:
				DirectoryCount = 0;
				FileCount = 0;
				break;
		}

		// 絞り込み中に原本が変化(読み直しでの項目の増減や並べ替え)したときは、ヒットした項目の写しも作り直して表示を最新の内容・並び順へ揃える。
		if (IsFiltering)
		{
			ApplyFilter();
		}
	}




	/// <summary>
	/// お気に入りが増減したとき、現在地の登録状態の変化を通知し、ツリー表示のノードの森を組み直す。増減したのが現在地とは別のフォルダーであることもあるが、判定は軽く、通知が空振りしても害は無いため、増減した項目を問わず一律に通知する。
	/// </summary>
	private void OnFavoritesChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		OnPropertyChanged(nameof(IsCurrentPathFavorite));
		OnPropertyChanged(nameof(CurrentFavorite));
		RebuildFavoriteTree();
	}




	/// <summary>
	/// お気に入りツリーのノードの森を <see cref="Favorites"/> から導出し直す。
	/// </summary>
	private void RebuildFavoriteTree()
	{
		FavoriteTree.Clear();
		foreach (var node in FavoriteNodeViewModel.BuildForest(Favorites))
		{
			FavoriteTree.Add(node);
		}
	}




	/// <summary>
	/// 与えた項目群に含まれるフォルダーとファイルの数を数え、符号に応じて <see cref="DirectoryCount"/> と <see cref="FileCount"/> へ足し引きする。
	/// </summary>
	/// <param name="items">数える対象の項目群。追加時は追加された項目、削除時は削除された項目を渡す。</param>
	/// <param name="sign">足すなら 1、引くなら -1。</param>
	private void ApplyCountDelta(System.Collections.IList? items, int sign)
	{
		if (items is null)
		{
			return;
		}

		int directories = 0;
		int files = 0;
		foreach (var item in items)
		{
			if (item is FileSystemEntryBase entry)
			{
				if (entry.IsDirectory)
				{
					directories += 1;
				}
				else
				{
					files += 1;
				}
			}
		}

		DirectoryCount += directories * sign;
		FileCount += files * sign;
	}




	/// <summary>
	/// このウィンドウが引き継いだセッション状態の現在地フォルダーへ復帰する。引き継ぐものが無い場合や、そのフォルダーが現在は実在しない場合は何もしない。ツリーの展開・選択まで含めて通常の移動と同じ経路で読み込むため、呼び出し側は購読の結線を済ませてから呼ぶ。
	/// </summary>
	public async Task RestoreLastLocationAsync()
	{
		var path = windowSession.InitialState?.LastPath;
		if (string.IsNullOrEmpty(path) || !CanNavigateTo(path))
		{
			return;
		}

		await SetCurrentPathAsync(path);
	}




	/// <summary>
	/// コマンドラインの起動指示に従って、最初に表示するフォルダー・ビュー・サイドバーの表示状態を整える。フォルダーの指定があればそこへ移動し、無ければ前回保存した現在地フォルダーへ復帰する。ツリーの展開・選択まで含めて通常の移動と同じ経路で読み込むため、呼び出し側は購読の結線を済ませてから呼ぶ。
	/// </summary>
	/// <param name="options">コマンドライン引数から読み取った起動時の指示。</param>
	public async Task StartAsync(StartupOptions options)
	{
		// サイドバーの表示指定は、フォルダーの読み込みを待たず最初に適用して表示への反映を最速にする。SetSidebarVisible を通すとセッションの記憶として永続化され、次回の素の起動にまで及んでしまうため、一度きりの上書きとしてプロパティへ直接反映する。
		if (options.SidebarVisible is bool sidebarVisible)
		{
			IsSidebarVisible = sidebarVisible;
		}

		if (options.TargetPath is { Length: > 0 } targetPath && CanNavigateTo(targetPath))
		{
			await SetCurrentPathAsync(targetPath);
		}
		else
		{
			await RestoreLastLocationAsync();
		}

		// ビューの指定はリポジトリのフォルダーでだけ意味を持つ。非リポジトリのフォルダーはファイル一覧に固定されるため、指定は黙って無視する。SetActiveView を通すとリポジトリごとのビューの記憶として永続化されてしまうため、一度きりの上書きとしてプロパティへ直接反映する。
		if (options.View is ClientView view && IsRepository)
		{
			ActiveView = view;
		}
	}




	/// <summary>
	/// 現在地フォルダーをお気に入りに追加する。現在地が未設定の場合や、既に同じフォルダーが登録済みの場合は何もしない。追加したときは一覧を永続化する。
	/// </summary>
	public void AddCurrentPathToFavorites()
	{
		AddPathToFavorites(CurrentPath);
	}




	/// <summary>
	/// 指定フォルダーをお気に入りに追加する。パスが空の場合や、既に同じフォルダーが登録済みの場合は何もしない。追加したときは一覧を永続化する。
	/// </summary>
	/// <param name="path">お気に入りに追加するフォルダーのフルパス。</param>
	public void AddPathToFavorites(string path)
	{
		if (string.IsNullOrEmpty(path) || IsFavorite(path))
		{
			return;
		}

		Favorites.Add(new FavoriteItem(DisplayNameFor(path), path));
		favoritesStore.Save(Favorites);
	}




	/// <summary>
	/// 指定フォルダーが既にお気に入りに登録されているかを返す。末尾の区切り記号の有無や大文字小文字の違いは無視する。
	/// </summary>
	/// <param name="path">判定するフォルダーのフルパス。</param>
	/// <returns>登録済みなら true。</returns>
	public bool IsFavorite(string path)
	{
		return FindFavorite(path) is not null;
	}




	/// <summary>
	/// 指定フォルダーを指すお気に入りを一覧から探す。末尾の区切り記号の有無や大文字小文字の違いは無視する。
	/// </summary>
	/// <param name="path">探すフォルダーのフルパス。</param>
	/// <returns>見つかったお気に入り。無ければ null。</returns>
	private FavoriteItem? FindFavorite(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return null;
		}

		foreach (var existing in Favorites)
		{
			if (PathsEqual(existing.FullPath, path))
			{
				return existing;
			}
		}

		return null;
	}




	/// <summary>
	/// 指定したお気に入りを一覧から取り除く。取り除いたときは一覧を永続化する。
	/// </summary>
	/// <param name="item">取り除くお気に入り。</param>
	public void RemoveFavorite(FavoriteItem item)
	{
		if (Favorites.Remove(item))
		{
			favoritesStore.Save(Favorites);
		}
	}




	/// <summary>
	/// 指定フォルダーを指すお気に入りを一覧から取り除く。登録されていない場合は何もしない。取り除いたときは一覧を永続化する。
	/// </summary>
	/// <param name="path">お気に入りから取り除くフォルダーのフルパス。</param>
	public void RemovePathFromFavorites(string path)
	{
		if (FindFavorite(path) is FavoriteItem item)
		{
			RemoveFavorite(item);
		}
	}




	/// <summary>
	/// 指定フォルダーを履歴の先頭へ記録する。同じフォルダーが既にあれば重複させず、取り除いてから先頭へ積み直す。上限を超えた分は最も古い末尾から捨て、そのつど永続化する。パスが空なら何もしない。
	/// </summary>
	/// <param name="path">履歴へ記録するフォルダーのフルパス。</param>
	private void RecordHistory(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return;
		}

		// 同じ場所への再訪は重複させず先頭へ引き上げる。既存の項目を取り除いてから先頭へ入れ直す。
		for (int i = History.Count - 1; i >= 0; i--)
		{
			if (PathsEqual(History[i].FullPath, path))
			{
				History.RemoveAt(i);
			}
		}

		History.Insert(0, new HistoryItem(DisplayNameFor(path), path));

		// 履歴は新しい順に並ぶため、上限を超えたときは末尾(最も古いもの)から捨てる。
		while (History.Count > MaxHistory)
		{
			History.RemoveAt(History.Count - 1);
		}

		historyStore.Save(History);
	}




	/// <summary>
	/// 指定した履歴項目を一覧から取り除く。取り除いたときは一覧を永続化する。
	/// </summary>
	/// <param name="item">取り除く履歴項目。</param>
	public void RemoveHistory(HistoryItem item)
	{
		if (History.Remove(item))
		{
			historyStore.Save(History);
		}
	}










	/// <summary>
	/// 現在地フォルダーに新しいフォルダーを作れる状態かどうかを返す。現在地が実在するフォルダーを指しているときに限り作成できる。ごみ箱は捨てられた物を置くだけの場所で、そこへ新たに物を作ることはできない。
	/// </summary>
	/// <returns>作成できるなら true。</returns>
	public bool CanCreateFolderHere()
	{
		return !IsRecycleBin && !string.IsNullOrEmpty(CurrentPath) && Directory.Exists(CurrentPath);
	}




	/// <summary>
	/// 現在地フォルダーの直下に新しいフォルダーを作成し、その項目を編集中の状態でファイル一覧へ加える。呼び出し側は返された項目に対して直ちにインラインの名前編集を始める。作成できなければ状態文に理由を示して null を返す。
	/// </summary>
	/// <returns>作成した項目。作成できなかった場合は null。</returns>
	public FileSystemEntry? CreateNewFolder()
	{
		if (!CanCreateFolderHere())
		{
			return null;
		}

		// 作成した項目は空の名前で名前編集を始めるが、空の名前は検索語に一致せず絞り込み中の一覧には現れない。見える位置で編集させるため、絞り込みを解いて全項目表示へ戻してから加える。
		FileSearchQuery = string.Empty;

		var entry = fileSystem.CreateDirectory(CurrentPath);
		if (entry is null)
		{
			StatusText = CoreLoc.Format("StatusCreateFolderFailed", CurrentPath);
			return null;
		}

		entry.IsEditing = true;
		Entries.Insert(SortedIndexOf(entry), entry);
		return entry;
	}




	/// <summary>
	/// ファイル一覧の項目を新しい名前へ改名する。名前が空、または現在と同じ場合は改名を試みず、成功と同じく null を返す。改名できたときは表示名・フルパス・種類を更新し、並び順の中の正しい位置へ置き直す。改名に失敗したときは、その理由を示す文を返して呼び出し側に利用者へ報せさせる。いずれの場合も編集中の状態は解除する。
	/// </summary>
	/// <param name="entry">改名対象の項目。</param>
	/// <param name="newName">入力された新しい名前。</param>
	/// <returns>改名に失敗したときは、その理由を示す文。成功したとき、および改名を試みなかったときは null。</returns>
	public string? RenameEntry(FileSystemEntry entry, string newName)
	{
		entry.IsEditing = false;

		var trimmed = newName?.Trim() ?? string.Empty;
		if (trimmed.Length == 0 || string.Equals(trimmed, entry.Name, StringComparison.Ordinal))
		{
			return null;
		}

		var result = fileSystem.Rename(entry.FullPath, trimmed);
		if (result.Entry is null)
		{
			return DescribeRenameFailure(result, trimmed);
		}

		var oldPath = entry.FullPath;
		entry.Name = result.Entry.Name;
		entry.FullPath = result.Entry.FullPath;

		// 改名で拡張子が変わると種類も変わるため、改名後の項目から写し取る。
		entry.TypeText = result.Entry.TypeText;

		// 改名で名前が変わったため、並び順の中の位置も変わりうる。一旦外して正しい位置へ入れ直す。
		// サブフォルダーの検索で一致した項目は Entries に含まれず、見付かった順に並べているため、位置を変更しない。
		if (Entries.Remove(entry))
		{
			Entries.Insert(SortedIndexOf(entry), entry);
		}

		// お気に入りや履歴などパスを覚えている場所が古いパスを指したままにならないよう、改名後のパスへ揃える。
		HandlePathRenamed(oldPath, result.Entry.FullPath);
		return null;
	}




	/// <summary>
	/// 改名の失敗理由を利用者へ示す文へ変換する。ファイルシステム操作の失敗では、OS が報せた詳細メッセージがあればそれを続けて添える。
	/// </summary>
	/// <param name="result">改名の結果。成功の結果を渡してはならない。</param>
	/// <param name="name">付けようとした名前。</param>
	/// <returns>失敗の理由を示す文。</returns>
	public static string DescribeRenameFailure(RenameResult result, string name)
	{
		return result.Failure switch
		{
			RenameFailure.InvalidName => CoreLoc.Format("RenameInvalidName", name),
			RenameFailure.AlreadyExists => CoreLoc.Format("RenameAlreadyExists", name),
			_ => result.Detail is string detail
				? CoreLoc.Format("RenameFailed", name) + Environment.NewLine + detail
				: CoreLoc.Format("RenameFailed", name),
		};
	}




	/// <summary>
	/// フォルダーの改名を、パスを覚えている各所へ行き渡らせる。お気に入りと履歴は、改名されたフォルダー自身とその配下を指す項目のパスを書き換えて保存し直し、戻る・進むの足取りも同様に書き換える。これらは改名を知らされない限り古いパスを指し続け、選んでも行き先が見つからなくなるため。他のウィンドウが在中で持つ一覧までは書き換えられないが、それはお気に入りの増減がウィンドウ間で同期しないことと同じ既存の性質として扱う。
	/// </summary>
	/// <param name="oldPath">改名前のフルパス。</param>
	/// <param name="newPath">改名後のフルパス。</param>
	private void HandlePathRenamed(string oldPath, string newPath)
	{
		var favoritesChanged = false;
		for (int i = 0; i < Favorites.Count; i++)
		{
			if (TryReplacePathPrefix(Favorites[i].FullPath, oldPath, newPath) is string replaced)
			{
				// 表示名は登録時にパスの末端から導いたものなので、書き換え後のパスから導き直す。配下の項目では末端は変わらず、名前もそのまま保たれる。
				Favorites[i] = new FavoriteItem(DisplayNameFor(replaced), replaced);
				favoritesChanged = true;
			}
		}

		if (favoritesChanged)
		{
			favoritesStore.Save(Favorites);
		}

		var historyChanged = false;
		for (int i = 0; i < History.Count; i++)
		{
			if (TryReplacePathPrefix(History[i].FullPath, oldPath, newPath) is string replaced)
			{
				History[i] = new HistoryItem(DisplayNameFor(replaced), replaced);
				historyChanged = true;
			}
		}

		if (historyChanged)
		{
			// 書き換えの結果、同じ場所を指す項目が重複しうる(改名後と同じパスが、過去に消えたフォルダーの履歴として残っていた場合)。新しい順の並びを保ったまま、古い側の重複を取り除く。
			for (int i = History.Count - 1; i >= 1; i--)
			{
				for (int j = 0; j < i; j++)
				{
					if (PathsEqual(History[i].FullPath, History[j].FullPath))
					{
						History.RemoveAt(i);
						break;
					}
				}
			}

			historyStore.Save(History);
		}

		ReplaceTrailPaths(backStack, oldPath, newPath);
		ReplaceTrailPaths(forwardStack, oldPath, newPath);
	}




	/// <summary>
	/// パスが指定の旧パス自身またはその配下を指すとき、その部分を新パスへ差し替えたパスを返す。判定は大文字小文字と末尾の区切り記号の有無を無視する。
	/// </summary>
	/// <param name="path">書き換え対象のパス。</param>
	/// <param name="oldPath">差し替え元のフルパス。</param>
	/// <param name="newPath">差し替え先のフルパス。</param>
	/// <returns>書き換えたパス。旧パスにもその配下にも当たらないときは null。</returns>
	private static string? TryReplacePathPrefix(string path, string oldPath, string newPath)
	{
		if (PathsEqual(path, oldPath))
		{
			return newPath;
		}

		var oldPrefix = oldPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
		if (path.StartsWith(oldPrefix, StringComparison.OrdinalIgnoreCase))
		{
			return newPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar + path[oldPrefix.Length..];
		}

		return null;
	}




	/// <summary>
	/// 足取りのスタックの各パスのうち、指定の旧パス自身またはその配下を指すものを新パスへ書き換える。
	/// </summary>
	/// <param name="trail">書き換える足取りのスタック。</param>
	/// <param name="oldPath">差し替え元のフルパス。</param>
	/// <param name="newPath">差し替え先のフルパス。</param>
	private static void ReplaceTrailPaths(List<string> trail, string oldPath, string newPath)
	{
		for (int i = 0; i < trail.Count; i++)
		{
			if (TryReplacePathPrefix(trail[i], oldPath, newPath) is string replaced)
			{
				trail[i] = replaced;
			}
		}
	}




	/// <summary>
	/// ファイル一覧の項目をまとめてごみ箱へ送り、一覧から取り除く。フォルダーはその中身ごと送る。複数の項目も一度のシェル操作として送るため、進捗の表示やごみ箱からの復元はまとまりごとに扱われる。送れなかったときは一覧をそのままにし、状態文にその旨を示す。途中まで送られていた場合の一覧との食い違いは、現在地の監視による読み直しが吸収する。取り返しの付かない結果を招きうる操作のため、呼び出し側はこれを呼ぶ前に利用者へ可否を確かめる。
	/// </summary>
	/// <param name="entries">削除する項目の一覧。</param>
	public void DeleteEntries(IReadOnlyList<FileSystemEntryBase> entries)
	{
		if (entries.Count == 0)
		{
			return;
		}

		var paths = new List<string>();
		foreach (var entry in entries)
		{
			paths.Add(entry.FullPath);
		}

		if (!recycleBin.Send(paths))
		{
			StatusText = entries.Count == 1
				? CoreLoc.Format("StatusDeleteCancelled", entries[0].Name)
				: CoreLoc.Format("StatusDeleteCancelledMultiple", entries.Count);
			return;
		}

		// 現在地の監視でもいずれ一覧は読み直されるが、その通知を待たずに消えた項目を退けて操作の結果を即座に映す。
		foreach (var entry in entries)
		{
			Entries.Remove(entry);

			// サブフォルダーの検索で一致した項目は現在地の監視の対象ではなく、読み直しでは一覧から取り除かれないため、ここで取り除く。
			if (entry is FileSystemEntry hit && subfolderHits.Remove(hit))
			{
				VisibleEntries.Remove(hit);
			}
		}

		SubfolderHitCount = subfolderHits.Count;
	}




	/// <summary>
	/// ごみ箱の項目をまとめて捨てられる前の場所へ戻し、一覧から取り除く。戻し先での名前の衝突など、続けてよいかの確認と進捗の表示は OS が受け持つ。戻せなかったときは一覧をそのままにし、状態文にその旨を示す。
	/// </summary>
	/// <param name="entries">元に戻す項目の一覧。</param>
	public void RestoreEntries(IReadOnlyList<RecycleBinEntry> entries)
	{
		if (entries.Count == 0)
		{
			return;
		}

		if (!recycleBinFolder.Restore(entries))
		{
			StatusText = entries.Count == 1
				? CoreLoc.Format("StatusRestoreCancelled", entries[0].Name)
				: CoreLoc.Format("StatusRestoreCancelledMultiple", entries.Count);
			return;
		}

		// ごみ箱の監視でもいずれ一覧は読み直されるが、その通知を待たずに戻った項目を退けて操作の結果を即座に映す。
		foreach (var entry in entries)
		{
			Entries.Remove(entry);
		}

		UpdateRecycleBinStatusText();
	}




	/// <summary>
	/// ごみ箱の項目をまとめて完全に削除し、一覧から取り除く。取り返しが付かないため、可否の確認は OS が利用者に問う。削除できなかったときと確認が取り消されたときは一覧をそのままにし、状態文にその旨を示す。
	/// </summary>
	/// <param name="entries">完全に削除する項目の一覧。</param>
	public void DeleteEntriesPermanently(IReadOnlyList<RecycleBinEntry> entries)
	{
		if (entries.Count == 0)
		{
			return;
		}

		if (!recycleBinFolder.DeletePermanently(entries))
		{
			StatusText = entries.Count == 1
				? CoreLoc.Format("StatusDeleteCancelled", entries[0].Name)
				: CoreLoc.Format("StatusDeleteCancelledMultiple", entries.Count);
			return;
		}

		foreach (var entry in entries)
		{
			Entries.Remove(entry);
		}

		UpdateRecycleBinStatusText();
	}




	/// <summary>
	/// ごみ箱の中身をすべて完全に削除し、一覧を空にする。取り返しが付かないため、可否の確認は OS が利用者に問う。
	/// </summary>
	public void EmptyRecycleBin()
	{
		if (!recycleBinFolder.Empty())
		{
			return;
		}

		Entries.Clear();
		UpdateRecycleBinStatusText();
	}




	/// <summary>
	/// ごみ箱を空にできる状態かどうかを返す。ごみ箱を表示していて、かつ中身があるときに限り空にできる。
	/// </summary>
	/// <returns>空にできるなら true。</returns>
	public bool CanEmptyRecycleBin()
	{
		return IsRecycleBin && !recycleBinFolder.IsEmpty();
	}




	/// <summary>
	/// ごみ箱を表示しているときの状態文を、中身の件数に応じて更新する。
	/// </summary>
	private void UpdateRecycleBinStatusText()
	{
		StatusText = Entries.Count == 0
			? CoreLoc.Get("StatusRecycleBinEmpty")
			: CoreLoc.Format("StatusRecycleBinItemCount", Entries.Count);
	}




	/// <summary>
	/// 指定したファイル一覧の項目をクリップボードへ載せる。エクスプローラーを含む他のアプリからも、通常のファイルのコピー・切り取りとして貼り付けられる。
	/// </summary>
	/// <param name="entries">クリップボードへ載せる項目。</param>
	/// <param name="cut">true なら切り取り(貼り付け先へ移動)、false ならコピーとして載せる。</param>
	public void CopyEntriesToClipboard(IEnumerable<FileSystemEntryBase> entries, bool cut)
	{
		var paths = new List<string>();
		foreach (var entry in entries)
		{
			paths.Add(entry.FullPath);
		}

		if (paths.Count == 0)
		{
			return;
		}

		clipboard.SetFiles(paths, cut);
		StatusText = cut
			? CoreLoc.Format("StatusItemsCut", paths.Count)
			: CoreLoc.Format("StatusItemsCopied", paths.Count);

		// クリップボードの変更通知を待たず、その場で切り取り中の淡色表示を付け直して即座に見た目へ映す。
		ApplyCutMarks();
	}




	/// <summary>
	/// クリップボードの中身が入れ替わったとき、切り取り中の項目の淡色表示を現状へ合わせ直す。通知の届くスレッドは定まらないため、UI スレッドへ戻してから項目へ触れる。
	/// </summary>
	private void OnClipboardContentChanged(object? sender, EventArgs e)
	{
		uiDispatcher.Post(ApplyCutMarks);
	}




	/// <summary>
	/// ファイル一覧の各項目の切り取り中の印を、クリップボードの現状に合わせて付け直す。クリップボードへ切り取りとして載っている項目にだけ印を立て、それ以外からは印を外す。パスの比較は Windows のファイルシステムに合わせて大文字小文字の違いを無視する。
	/// </summary>
	private void ApplyCutMarks()
	{
		var cutPaths = clipboard.GetCutFiles();
		if (cutPaths.Count == 0)
		{
			foreach (var entry in Entries)
			{
				entry.IsCut = false;
			}

			return;
		}

		var cutSet = new HashSet<string>(cutPaths, StringComparer.OrdinalIgnoreCase);
		foreach (var entry in Entries)
		{
			entry.IsCut = cutSet.Contains(entry.FullPath);
		}
	}




	/// <summary>
	/// 現在地へファイルを貼り付けられるかどうかを返す。クリップボードに貼り付け可能なファイル・フォルダーが載っており、かつ現在地が書き込み可能なフォルダーであるときに貼り付けられる。
	/// </summary>
	/// <returns>貼り付けられるなら true。</returns>
	public bool CanPasteHere()
	{
		return CanCreateFolderHere() && clipboard.ContainsFiles;
	}




	/// <summary>
	/// クリップボードのファイル・フォルダーを現在地へ貼り付ける。複製か移動かはクリップボードの内容に従い、進捗の表示と衝突時の確認はシェルが受け持つ。貼り付けたあとは現在地を読み直して結果を一覧へ映す。名前の衝突を避けて別名で複製されることもあり、増える項目の最終的な名前はここでは定まらないため、読み直しに一覧の更新を委ねる。
	/// </summary>
	public async Task PasteIntoCurrentFolderAsync()
	{
		if (!CanPasteHere())
		{
			return;
		}

		if (!clipboard.Paste(CurrentPath))
		{
			return;
		}

		await RefreshAsync();
	}




	/// <summary>
	/// ドラッグアンドドロップで持ち込まれた項目を、指定のフォルダーへ移動または複製する。進捗の表示と衝突時の確認はシェルが受け持つ。操作のあとは現在地を読み直して結果を一覧へ映す。移動で現在地から出た項目は一覧から外れ、名前の衝突を避けて別名が付くこともあり、増減する項目の最終的な姿はここでは定まらないため、読み直しに一覧の更新を委ねる。
	/// </summary>
	/// <param name="paths">移動・複製する項目のフルパスの一覧。</param>
	/// <param name="destinationFolder">宛先フォルダーのフルパス。</param>
	/// <param name="move">true なら移動、false なら複製。</param>
	public async Task DropIntoFolderAsync(IReadOnlyList<string> paths, string destinationFolder, bool move)
	{
		if (!clipboard.TransferInto(paths, destinationFolder, move))
		{
			return;
		}

		await RefreshAsync();
	}




	/// <summary>
	/// 指定した項目を、それが今あるフォルダーの中へ複製する。宛先にコピー元と同名の項目が既にあるため、複製された項目には「 - コピー」などの別名が付く。複製したあとは現在地を読み直して結果を一覧へ映す。付く名前はここでは定まらないため、読み直しに一覧の更新を委ねる。
	/// </summary>
	/// <param name="entries">複製する項目。</param>
	public async Task DuplicateEntriesAsync(IEnumerable<FileSystemEntryBase> entries)
	{
		var paths = new List<string>();
		foreach (var entry in entries)
		{
			paths.Add(entry.FullPath);
		}

		if (paths.Count == 0)
		{
			return;
		}

		if (!clipboard.Duplicate(paths))
		{
			return;
		}

		await RefreshAsync();
	}




	/// <summary>
	/// 現在の並び基準における指定項目の挿入位置を、既に整列済みの <see cref="Entries"/> の中から返す。判定は一覧に含まれる指定項目自身を除いて行うため、並べ替えの入れ直しにもそのまま使える。
	/// </summary>
	/// <param name="entry">挿入位置を求める項目。</param>
	/// <returns>この項目を挿入すべき <see cref="Entries"/> 内の位置。</returns>
	private int SortedIndexOf(FileSystemEntryBase entry)
	{
		for (int i = 0; i < Entries.Count; i++)
		{
			var other = Entries[i];
			if (ReferenceEquals(other, entry))
			{
				continue;
			}

			if (CompareEntries(entry, other) < 0)
			{
				return i;
			}
		}

		return Entries.Count;
	}




	/// <summary>
	/// 列見出しのクリックを受けて、ファイル一覧の並び基準を切り替える。指定した列が現在の並び基準と同じであれば昇順・降順を反転し、異なれば その列の昇順に切り替える。切り替えたあと表示中の一覧をその場で並べ替え、選んだ並びを現在フォルダーの記憶として保存する。
	/// </summary>
	/// <param name="column">並び替えの基準にする列。</param>
	public void SortEntriesBy(FileSortColumn column)
	{
		if (SortColumn == column)
		{
			SortAscending = !SortAscending;
		}
		else
		{
			SortColumn = column;
			SortAscending = true;
		}

		ResortEntries();
		SaveCurrentFolderSort();
	}




	/// <summary>
	/// ファイル一覧の並び基準の列と昇順・降順を、指定した状態へ切り替える。列と方向の組み合わせを明示的に選ぶ右クリックメニューの並び替えから呼ぶため、列見出しのクリックと違い反転はせず、指定された状態をそのまま適用する。現在の並びと同じ指定なら何もしない。切り替えたあと表示中の一覧をその場で並べ替え、選んだ並びを現在フォルダーの記憶として保存する。
	/// </summary>
	/// <param name="column">並び替えの基準にする列。</param>
	/// <param name="ascending">昇順なら true、降順なら false。</param>
	public void SetSortState(FileSortColumn column, bool ascending)
	{
		if (SortColumn == column && SortAscending == ascending)
		{
			return;
		}

		SortColumn = column;
		SortAscending = ascending;
		ResortEntries();
		SaveCurrentFolderSort();
	}




	/// <summary>
	/// ファイル一覧でフォルダーをファイルより先頭にまとめて並べるかどうかを切り替える。設定を保存したうえで、表示中の一覧をその場で並べ替えて反映する。フォルダーごとの並び順とは独立したアプリ全体の設定のため、フォルダーごとの記憶には書き込まない。すでに同じ状態のときは何もしない。
	/// </summary>
	/// <param name="foldersFirst">フォルダーを先頭にまとめるなら true、フォルダーとファイルを混ぜて並べるなら false。</param>
	public void SetSortFoldersFirst(bool foldersFirst)
	{
		if (SortFoldersFirst == foldersFirst)
		{
			return;
		}

		SortFoldersFirst = foldersFirst;
		sessionStore.SaveSortFoldersFirst(foldersFirst);
		ResortEntries();
	}




	/// <summary>
	/// これから開くフォルダーに適用する並び順を定める。そのフォルダーの並びを保存済みならそれを、無ければ既定の並びを引き当てて並び基準へ反映する。フォルダーを読み込む前に呼び、以降の整列と列見出しの表示をこの並びに合わせる。引き当てた列が移動先に無いときは、どこにでもある名前順へ寄せる。
	/// </summary>
	/// <param name="path">これから開くフォルダーのフルパス。</param>
	private void ApplyFolderSort(string path)
	{
		var state = sortByFolder.TryGetValue(NormalizeKey(path), out var saved) ? saved : defaultSort;
		SortColumn = IsSortColumnAvailable(state.Column, recycleBinFolder.IsRecycleBinPath(path)) ? state.Column : FileSortColumn.Name;
		SortAscending = state.Ascending;
	}




	/// <summary>
	/// 指定の列が、移動先の一覧に掲げられるかどうかを返す。更新日時・作成日時・アクセス日時・種類は通常のフォルダーにしかなく、元の場所・削除日時はごみ箱にしかない。
	/// </summary>
	/// <param name="column">判定する列。</param>
	/// <param name="recycleBin">移動先がごみ箱なら true。</param>
	/// <returns>掲げられるなら true。</returns>
	private static bool IsSortColumnAvailable(FileSortColumn column, bool recycleBin)
	{
		return column switch
		{
			FileSortColumn.Modified or FileSortColumn.Created or FileSortColumn.Accessed or FileSortColumn.Type => !recycleBin,
			FileSortColumn.OriginalLocation or FileSortColumn.DeletedAt => recycleBin,
			_ => true,
		};
	}




	/// <summary>
	/// これから開くフォルダーに適用する表示モードを定める。そのフォルダーのモードを保存済みならそれを、無ければ既定のモードを引き当てて反映する。フォルダーを読み込む前に呼び、ファイル一覧の見た目をこのモードに合わせる。
	/// </summary>
	/// <param name="path">これから開くフォルダーのフルパス。</param>
	private void ApplyFolderFileView(string path)
	{
		FilesViewMode = fileViewByFolder.TryGetValue(NormalizeKey(path), out var saved) ? saved : defaultFileView;
	}




	/// <summary>
	/// ファイル一覧の表示モードを切り替える。選んだモードを現在フォルダーの記憶と既定のモードの両方へ書き込んで永続化する。既定のモードも更新することで、次にまだ表示モードを保存していないフォルダーを開いたときこのモードを引き継ぐ。現在地が未設定のときはモードの反映だけを行う。
	/// </summary>
	/// <param name="mode">切り替え先の表示モード。</param>
	public void SetFilesViewMode(FileViewMode mode)
	{
		FilesViewMode = mode;

		if (string.IsNullOrEmpty(CurrentPath))
		{
			return;
		}

		fileViewByFolder[NormalizeKey(CurrentPath)] = mode;
		defaultFileView = mode;
		PersistFileView();
	}




	/// <summary>
	/// 表示モードの記憶(既定のモードとフォルダーごとのモード)をストアへ書き出す。
	/// </summary>
	private void PersistFileView()
	{
		var preferences = new FileViewPreferences { Default = defaultFileView };
		foreach (var pair in fileViewByFolder)
		{
			preferences.Folders[pair.Key] = pair.Value;
		}

		fileViewStore.Save(preferences);
	}




	/// <summary>
	/// 現在フォルダーで選ばれている並びを、そのフォルダーの記憶と既定の並びの両方へ書き込んで永続化する。既定の並びも更新することで、次にまだ並び順を保存していないフォルダーを開いたときこの並びを引き継ぐ。現在地が未設定のときは何もしない。
	/// </summary>
	private void SaveCurrentFolderSort()
	{
		if (string.IsNullOrEmpty(CurrentPath))
		{
			return;
		}

		var state = new FileSortState(SortColumn, SortAscending);
		sortByFolder[NormalizeKey(CurrentPath)] = state;
		defaultSort = state;
		PersistSort();
	}




	/// <summary>
	/// 並び順の記憶(既定の並びとフォルダーごとの並び)をストアへ書き出す。
	/// </summary>
	private void PersistSort()
	{
		var preferences = new SortPreferences { Default = defaultSort };
		foreach (var pair in sortByFolder)
		{
			preferences.Folders[pair.Key] = pair.Value;
		}

		sortStore.Save(preferences);
	}




	/// <summary>
	/// 与えた項目群を、現在の並び基準に従って整列した新しいリストにして返す。フォルダーを移動して読み込んだ直後の並べ方に用いる。
	/// </summary>
	/// <param name="entries">整列する項目群。</param>
	/// <returns>整列済みの新しいリスト。</returns>
	private List<FileSystemEntryBase> SortEntries(IReadOnlyList<FileSystemEntryBase> entries)
	{
		var list = new List<FileSystemEntryBase>(entries);
		list.Sort(CompareEntries);
		return list;
	}




	/// <summary>
	/// 表示中の <see cref="Entries"/> を、現在の並び基準に従ってその場で並べ替える。項目の入れ替えは移動で行うため、参照の同一性・選択・スクロール位置を保つ。
	/// </summary>
	private void ResortEntries()
	{
		if (Entries.Count < 2)
		{
			return;
		}

		var sorted = new List<FileSystemEntryBase>(Entries);
		sorted.Sort(CompareEntries);

		for (int i = 0; i < sorted.Count; i++)
		{
			if (ReferenceEquals(Entries[i], sorted[i]))
			{
				continue;
			}

			var from = Entries.IndexOf(sorted[i]);
			Entries.Move(from, i);
		}
	}




	/// <summary>
	/// 検索語が変わったとき、ファイル一覧の絞り込みを最新の検索語で掛け直す。
	/// </summary>
	/// <param name="value">新しい検索語。</param>
	partial void OnFileSearchQueryChanged(string value)
	{
		// サブフォルダーの検索の結果は、変更前の検索語に対するものなので破棄する。
		ResetSubfolderSearch();
		ApplyFilter();

		if (string.IsNullOrEmpty(value))
		{
			subfolderSearchContinues = false;
		}
		else if (subfolderSearchContinues)
		{
			_ = RunSubfolderSearchAsync(SubfolderSearchDelayMilliseconds);
		}
	}




	/// <summary>
	/// サブフォルダーの検索を取り消し、一致した項目を破棄して、検索を開始していない状態へ戻す。<see cref="VisibleEntries"/> は変更しないため、絞り込み中に呼び出した後は <see cref="ApplyFilter"/> で作成し直すこと。
	/// </summary>
	private void ResetSubfolderSearch()
	{
		subfolderSearchCancellation?.Cancel();
		subfolderSearchCancellation = null;
		subfolderHits.Clear();
		SubfolderHitCount = 0;
		SubfolderSearch = SubfolderSearchState.Idle;
	}




	/// <summary>
	/// 検索の範囲を現在地のサブフォルダーへ広げ、現在の検索語で検索する。以降は検索語が空になるまで、検索語が変更されるたびにサブフォルダーも検索し直す。絞り込み中でないとき、現在地がごみ箱のとき、既にサブフォルダーを検索しているときは何もしない。
	/// </summary>
	public async Task SearchSubfoldersAsync()
	{
		if (!IsSubfolderSearchOffered || !CanSearchSubfolders)
		{
			return;
		}

		subfolderSearchContinues = true;
		await RunSubfolderSearchAsync(0);
	}




	/// <summary>
	/// 現在の検索語で、現在地のサブフォルダーの中を検索し、一致した項目を一覧の末尾へ加えていく。列挙はバックグラウンドスレッドで行い、一致した項目をまとまりごとに一覧へ加える。一致した項目の数が <see cref="SubfolderSearchLimit"/> に達したら検索を打ち切る。絞り込み中でないとき、現在地がごみ箱のときは何もしない。<see cref="ResetSubfolderSearch"/> で取り消されたときは、その時点で終える。
	/// </summary>
	/// <param name="delayMilliseconds">フォルダーの走査を開始するまで待つ時間(ミリ秒)。待っている間も、状態は検索中になる。</param>
	private async Task RunSubfolderSearchAsync(int delayMilliseconds)
	{
		if (!IsSubfolderSearchOffered || string.IsNullOrEmpty(CurrentPath))
		{
			return;
		}

		var cancellation = new CancellationTokenSource();
		subfolderSearchCancellation = cancellation;
		var token = cancellation.Token;
		SubfolderSearch = SubfolderSearchState.Searching;

		var root = CurrentPath;
		var query = FileSearchQuery;

		if (delayMilliseconds > 0)
		{
			try
			{
				await Task.Delay(delayMilliseconds, token);
			}
			catch (OperationCanceledException)
			{
				return;
			}
		}

		// 列挙子はバックグラウンドスレッドで進めるが、進めるのは常に 1 つのスレッドからで、次に進めるのは前の結果を受け取った後に限る。await の継続は UI スレッドへ戻るため、一覧の更新は UI スレッド上で行われる。
		using var matches = fileSystem.EnumerateSubfolderMatches(root, query, token).GetEnumerator();
		while (true)
		{
			var room = SubfolderSearchLimit - subfolderHits.Count;
			if (room <= 0)
			{
				// 上限に達した。一致する項目がまだ残っているかを確認し、残っているときだけ打ち切りとして示す。
				var hasMore = await Task.Run(matches.MoveNext);
				if (token.IsCancellationRequested)
				{
					return;
				}

				SubfolderSearch = hasMore ? SubfolderSearchState.Truncated : SubfolderSearchState.Completed;
				return;
			}

			var (batch, exhausted) = await Task.Run(() => TakeSubfolderMatches(matches, Math.Min(room, SubfolderSearchBatchSize)));
			if (token.IsCancellationRequested)
			{
				return;
			}

			foreach (var entry in batch)
			{
				subfolderHits.Add(entry);
				VisibleEntries.Add(entry);
			}

			SubfolderHitCount = subfolderHits.Count;

			if (exhausted)
			{
				SubfolderSearch = SubfolderSearchState.Completed;
				return;
			}
		}
	}




	/// <summary>
	/// サブフォルダーの検索の列挙子から、一致した項目をまとまりとして取り出す。項目の数が上限に達するか、最初の項目を取り出してから <see cref="SubfolderSearchBatchMilliseconds"/> が経過したら、そこまでを返す。
	/// </summary>
	/// <param name="matches">一致した項目の列挙子。</param>
	/// <param name="maxCount">取り出す項目の数の上限。</param>
	/// <returns>取り出した項目と、列挙が終わりに達したかどうか。</returns>
	private static (List<FileSystemEntry> Batch, bool Exhausted) TakeSubfolderMatches(IEnumerator<FileSystemEntry> matches, int maxCount)
	{
		var batch = new List<FileSystemEntry>();
		long startedAt = 0;
		while (batch.Count < maxCount)
		{
			if (!matches.MoveNext())
			{
				return (batch, true);
			}

			if (batch.Count == 0)
			{
				startedAt = Environment.TickCount64;
			}

			batch.Add(matches.Current);

			if (Environment.TickCount64 - startedAt >= SubfolderSearchBatchMilliseconds)
			{
				break;
			}
		}

		return (batch, false);
	}




	/// <summary>
	/// 現在の検索語でファイル一覧を絞り込む。検索語が空のときは絞り込みを解いて全項目表示へ戻し、そうでないときはヒットした項目だけを <see cref="VisibleEntries"/> へ写して <see cref="IsFiltering"/> を立てる。写しを先に整えてから <see cref="IsFiltering"/> を変えることで、ビューが供給元を切り替えた時点で中身が揃っているようにする。
	/// </summary>
	private void ApplyFilter()
	{
		var query = FileSearchQuery ?? string.Empty;
		if (query.Length == 0)
		{
			VisibleEntries.Clear();
			IsFiltering = false;
			return;
		}

		RebuildVisibleEntries(query);
		IsFiltering = true;
	}




	/// <summary>
	/// <see cref="VisibleEntries"/> を、原本の <see cref="Entries"/> のうち検索語にヒットする項目だけで作り直す。原本の並び順をそのまま辿るため、絞り込んでも表示順は現在の並び基準を保つ。サブフォルダーの検索で一致した項目があれば、その後ろへ加える。
	/// </summary>
	/// <param name="query">絞り込みに用いる検索語。空でないことを前提とする。</param>
	private void RebuildVisibleEntries(string query)
	{
		VisibleEntries.Clear();
		foreach (var entry in Entries)
		{
			if (FileNameFilter.Matches(entry.Name, query))
			{
				VisibleEntries.Add(entry);
			}
		}

		foreach (var entry in subfolderHits)
		{
			VisibleEntries.Add(entry);
		}
	}




	/// <summary>
	/// 現在の並び基準で 2 項目の順序を比べる。<see cref="SortFoldersFirst"/> が有効ならフォルダーをファイルより前に置き、その中で並び基準の列の値を比べる。無効ならフォルダーとファイルを区別せず列の値だけで比べる。昇順・降順は列の比較にのみ効かせ、フォルダーを先に置く扱いは反転させない。値が等しいときは名前の昇順で安定させる。並び基準の列が項目の種類に備わらないときは、名前の比較へ落として順序を保つ。
	/// </summary>
	/// <param name="a">比べる項目。</param>
	/// <param name="b">比べる項目。</param>
	/// <returns>a が先なら負、b が先なら正、同順なら 0。</returns>
	private int CompareEntries(FileSystemEntryBase a, FileSystemEntryBase b)
	{
		if (SortFoldersFirst && a.IsDirectory != b.IsDirectory)
		{
			return a.IsDirectory ? -1 : 1;
		}

		int comparison = SortColumn switch
		{
			FileSortColumn.Modified when a is FileSystemEntry x && b is FileSystemEntry y => DateTime.Compare(x.Modified, y.Modified),
			FileSortColumn.Created when a is FileSystemEntry x && b is FileSystemEntry y => DateTime.Compare(x.Created, y.Created),
			FileSortColumn.Accessed when a is FileSystemEntry x && b is FileSystemEntry y => DateTime.Compare(x.Accessed, y.Accessed),
			FileSortColumn.OriginalLocation when a is RecycleBinEntry x && b is RecycleBinEntry y => NaturalNameComparer.Compare(x.OriginalLocation, y.OriginalLocation),
			FileSortColumn.DeletedAt when a is RecycleBinEntry x && b is RecycleBinEntry y => DateTime.Compare(x.DeletedAt, y.DeletedAt),
			FileSortColumn.Type when a is FileSystemEntry x && b is FileSystemEntry y => NaturalNameComparer.Compare(x.TypeText, y.TypeText),
			FileSortColumn.Size => a.Size.CompareTo(b.Size),
			_ => NaturalNameComparer.Compare(a.Name, b.Name),
		};

		if (!SortAscending)
		{
			comparison = -comparison;
		}

		if (comparison != 0)
		{
			return comparison;
		}

		return NaturalNameComparer.Compare(a.Name, b.Name);
	}




	/// <summary>
	/// ディレクトリツリーで選択されたフォルダーを現在地として扱う。選択されたパスを現在地に設定し、git 管理下なら属するリポジトリのコミットログを読み込んで表示する。
	/// </summary>
	/// <param name="node">選択されたフォルダーのノード。</param>
	public Task SelectDirectoryAsync(DirectoryNodeViewModel node)
	{
		return SetCurrentPathAsync(node.FullPath);
	}










	/// <summary>
	/// 指定されたパスへ移動する。実在するフォルダーであればそこを現在地として読み込む。ファイルが指定された場合はその親フォルダーへ移動する。いずれにも当てはまらなければ移動せず false を返し、見つからなかった旨の提示は呼び出し側に委ねる。
	/// </summary>
	/// <param name="path">移動先として入力されたパス。</param>
	/// <returns>移動できたら true。移動先が見つからなければ false。空のパスは移動先の指定そのものが無いため、報せる失敗ではないものとして true を返す。</returns>
	public async Task<bool> NavigateToPathAsync(string path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return true;
		}

		var trimmed = path.Trim();

		string target;
		if (recycleBinFolder.IsRecycleBinPath(trimmed))
		{
			// ごみ箱を指す言い回しは一つに限らないため、以降の比較と記憶が揺れないよう正規のパスへ揃えてから移る。
			target = recycleBinFolder.Path;
		}
		else if (Directory.Exists(trimmed))
		{
			target = trimmed;
		}
		else if (File.Exists(trimmed))
		{
			target = Path.GetDirectoryName(trimmed) ?? trimmed;
		}
		else
		{
			return false;
		}

		await SetCurrentPathAsync(target);
		return true;
	}










	/// <summary>
	/// 「戻る」で辿れる足取りを、直前にいたフォルダーから古い順に並べて返す。戻るボタンのドロップダウンに並べる項目として用いる。並びの添字に 1 を足した値が、そのまま <see cref="GoBackAsync"/> に渡す段数になる。
	/// </summary>
	/// <returns>戻れるフォルダーの一覧。直前にいたフォルダーが先頭。</returns>
	public IReadOnlyList<HistoryItem> GetBackEntries()
	{
		return BuildTrailEntries(backStack);
	}










	/// <summary>
	/// 「進む」で辿れる足取りを、直近の進む先から順に並べて返す。進むボタンのドロップダウンに並べる項目として用いる。並びの添字に 1 を足した値が、そのまま <see cref="GoForwardAsync"/> に渡す段数になる。
	/// </summary>
	/// <returns>進めるフォルダーの一覧。直近の進む先が先頭。</returns>
	public IReadOnlyList<HistoryItem> GetForwardEntries()
	{
		return BuildTrailEntries(forwardStack);
	}










	/// <summary>
	/// 現在地の上位フォルダーを、親からルート(ドライブ)まで順に並べて返す。上へボタンのドロップダウンに並べる項目として用いる。並びの添字に 1 を足した値が、そのまま <see cref="GoUpAsync"/> に渡す段数になる。
	/// </summary>
	/// <returns>上位フォルダーの一覧。直近の親が先頭。現在地がルートなら空。</returns>
	public IReadOnlyList<HistoryItem> GetAncestorEntries()
	{
		var entries = new List<HistoryItem>();

		// ごみ箱はフォルダーの階層に属さないため、遡る先を持たない。
		if (IsRecycleBin)
		{
			return entries;
		}

		for (var current = GetParentDirectory(CurrentPath); current is not null; current = current.Parent)
		{
			entries.Add(new HistoryItem(DisplayNameForPath(current.FullName), current.FullName));
		}

		return entries;
	}










	/// <summary>
	/// 指定フォルダーがそれ自身 git リポジトリの根かどうかと、根であるときのその種類を返す。戻る・進む・上へのドロップダウンの項目にリポジトリの印を付けるために用いる。
	/// </summary>
	/// <param name="path">調べるフォルダーのフルパス。</param>
	/// <returns>根の種類。根でなければ <see cref="RepositoryRootKind.None"/>。</returns>
	public RepositoryRootKind GetRepositoryRootKind(string path)
	{
		return gitService.GetRootKind(path);
	}










	/// <summary>
	/// 足取りのスタックを、現在地に近い側から順に並べた一覧へ組み替える。スタックは末尾ほど現在地に近いため、末尾から先頭へ向かって並べ直す。
	/// </summary>
	/// <param name="trail">組み替える足取りのスタック。</param>
	/// <returns>現在地に近い順に並べたフォルダーの一覧。</returns>
	private IReadOnlyList<HistoryItem> BuildTrailEntries(List<string> trail)
	{
		var entries = new List<HistoryItem>(trail.Count);
		for (int i = trail.Count - 1; i >= 0; i--)
		{
			entries.Add(new HistoryItem(DisplayNameFor(trail[i]), trail[i]));
		}

		return entries;
	}










	/// <summary>
	/// 「戻る」で辿れる足取りを指定した段数だけ遡ったフォルダーへ移る。飛び越した足取りと今の現在地は、そのまま「進む」で辿り直せるよう積み替える。戻る先がもう実在しない場合はそこへは移らず、その足取りだけを捨てて、見つからなかったパスを返して提示を呼び出し側に委ねる。段数が辿れる範囲を超えていれば何もしない。
	/// </summary>
	/// <param name="steps">遡る段数。1 が直前にいたフォルダー。</param>
	/// <returns>戻る先がもう実在しなかったときはそのパス。移動できたとき、および何もしなかったときは null。</returns>
	public async Task<string?> GoBackAsync(int steps = 1)
	{
		if (steps < 1 || steps > backStack.Count)
		{
			return null;
		}

		int index = backStack.Count - steps;
		var target = backStack[index];

		if (!Directory.Exists(target))
		{
			backStack.RemoveAt(index);
			UpdateHistoryNavigation();
			return target;
		}

		// 進む側は末尾ほど現在地に近い。今の現在地が最も遠い進む先となり、飛び越した足取りを現在地から遠い順に積むことで、進むと来た道を逆に辿り直せる。
		forwardStack.Add(CurrentPath);
		for (int i = backStack.Count - 1; i > index; i--)
		{
			forwardStack.Add(backStack[i]);
		}

		backStack.RemoveRange(index, backStack.Count - index);
		await NavigateThroughHistoryAsync(target);
		return null;
	}










	/// <summary>
	/// 「進む」で辿れる足取りを指定した段数だけ進んだフォルダーへ移る。飛び越した足取りと今の現在地は、そのまま「戻る」で辿り直せるよう積み替える。進む先がもう実在しない場合はそこへは移らず、その足取りだけを捨てて、見つからなかったパスを返して提示を呼び出し側に委ねる。段数が辿れる範囲を超えていれば何もしない。
	/// </summary>
	/// <param name="steps">進む段数。1 が直近の進む先。</param>
	/// <returns>進む先がもう実在しなかったときはそのパス。移動できたとき、および何もしなかったときは null。</returns>
	public async Task<string?> GoForwardAsync(int steps = 1)
	{
		if (steps < 1 || steps > forwardStack.Count)
		{
			return null;
		}

		int index = forwardStack.Count - steps;
		var target = forwardStack[index];

		if (!Directory.Exists(target))
		{
			forwardStack.RemoveAt(index);
			UpdateHistoryNavigation();
			return target;
		}

		// 戻る側も末尾ほど現在地に近い。今の現在地が最も遠い戻り先となり、飛び越した足取りは現在地から遠い順に積む。
		backStack.Add(CurrentPath);
		for (int i = forwardStack.Count - 1; i > index; i--)
		{
			backStack.Add(forwardStack[i]);
		}

		forwardStack.RemoveRange(index, forwardStack.Count - index);
		await NavigateThroughHistoryAsync(target);
		return null;
	}










	/// <summary>
	/// 現在地から指定した段数だけ上位のフォルダーへ移る。履歴を辿る移動ではなく通常の移動として扱うため、移動前の現在地は「戻る」で辿り直せるよう積まれる。上位フォルダーがもう実在しない場合はそこへは移らず、見つからなかったパスを返して提示を呼び出し側に委ねる。段数が遡れる範囲を超えていれば何もしない。
	/// </summary>
	/// <param name="levels">遡る段数。1 が親フォルダー。</param>
	/// <returns>上位フォルダーがもう実在しなかったときはそのパス。移動できたとき、および何もしなかったときは null。</returns>
	public async Task<string?> GoUpAsync(int levels = 1)
	{
		// ごみ箱はフォルダーの階層に属さないため、遡る先を持たない。
		if (levels < 1 || IsRecycleBin)
		{
			return null;
		}

		var current = GetParentDirectory(CurrentPath);
		for (int i = 1; i < levels && current is not null; i++)
		{
			current = current.Parent;
		}

		if (current is null)
		{
			return null;
		}

		if (!Directory.Exists(current.FullName))
		{
			return current.FullName;
		}

		await SetCurrentPathAsync(current.FullName);
		return null;
	}










	/// <summary>
	/// 指定パスの親フォルダーを返す。ルート(ドライブ)などこれ以上遡れない場合や、パスを解釈できない場合は null を返す。
	/// </summary>
	/// <param name="path">親を求めるフォルダーのフルパス。</param>
	/// <returns>親フォルダー。無ければ null。</returns>
	private static DirectoryInfo? GetParentDirectory(string path)
	{
		try
		{
			return new DirectoryInfo(path).Parent;
		}
		catch (Exception ex) when (ex is ArgumentException or PathTooLongException)
		{
			return null;
		}
	}










	/// <summary>
	/// 戻る・進むの足取りを辿って指定フォルダーへ移る。履歴を辿る移動である旗を立てて移ることで、移動前の現在地が戻る側へ重ねて積まれるのを防ぐ。移り終えたらボタンの可否を辿れる先の有無へ揃える。
	/// </summary>
	/// <param name="target">移動先のフォルダーのフルパス。</param>
	private async Task NavigateThroughHistoryAsync(string target)
	{
		navigatingThroughHistory = true;
		try
		{
			await SetCurrentPathAsync(target);
		}
		finally
		{
			navigatingThroughHistory = false;
		}

		UpdateHistoryNavigation();
	}










	/// <summary>
	/// 戻る・進むで辿れる先の有無をボタンの可否へ反映する。足取りを積み替えたあとに呼ぶ。
	/// </summary>
	private void UpdateHistoryNavigation()
	{
		CanGoBack = backStack.Count > 0;
		CanGoForward = forwardStack.Count > 0;
	}










	/// <summary>
	/// 現在地が変わったとき、親フォルダーの有無を上へボタンの可否へ反映する。ごみ箱はフォルダーの階層に属さないため、遡る先を持たないものとして扱う。
	/// </summary>
	partial void OnCurrentPathChanged(string value)
	{
		CanGoUp = !recycleBinFolder.IsRecycleBinPath(value) && GetParentDirectory(value) is not null;
	}










	/// <summary>
	/// 入力途中のパスに対し、移動先候補となる実在フォルダーのフルパス一覧を返す。区切り文字で終わる場合はそのフォルダー直下を、そうでない場合は入力中の名前に前方一致するフォルダーを候補にする。
	/// </summary>
	/// <param name="text">アドレスバーへ入力途中のテキスト。</param>
	/// <returns>候補となるフォルダーのフルパス一覧。候補が無い場合は空。</returns>
	public IReadOnlyList<string> GetPathCompletions(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return [];
		}

		var trimmed = text.Trim();

		string parent;
		string prefix;
		if (trimmed.EndsWith(Path.DirectorySeparatorChar) || trimmed.EndsWith(Path.AltDirectorySeparatorChar))
		{
			parent = trimmed;
			prefix = string.Empty;
		}
		else
		{
			parent = Path.GetDirectoryName(trimmed) ?? string.Empty;
			prefix = Path.GetFileName(trimmed);
		}

		if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent))
		{
			return [];
		}

		var result = new List<string>();
		foreach (var entry in fileSystem.GetSubDirectories(parent))
		{
			if (prefix.Length == 0 || entry.Name.StartsWith(prefix, StringComparison.CurrentCultureIgnoreCase))
			{
				result.Add(entry.FullPath);
			}
		}

		return result;
	}










	/// <summary>
	/// 指定フォルダー直下のサブフォルダーを、表示名とフルパスを持つ各片として返す。アドレスバーのシェブロンからその階層の子フォルダーを一覧する際に用いる。
	/// </summary>
	/// <param name="path">列挙対象のフォルダーのフルパス。</param>
	/// <returns>サブフォルダーの一覧。フォルダーが存在しない場合は空。</returns>
	public IReadOnlyList<PathSegment> GetChildFolders(string path)
	{
		if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
		{
			return [];
		}

		var result = new List<PathSegment>();
		foreach (var entry in fileSystem.GetSubDirectories(path))
		{
			result.Add(new PathSegment(entry.Name, entry.FullPath));
		}

		return result;
	}










	/// <summary>
	/// 指定フォルダーを現在地として設定する。現在パスとパンくずを更新し、そのフォルダーが git 管理下なら属するリポジトリのコミットログを読み込んで表示する。リポジトリの検出とコミット取得はバックグラウンドスレッドで行い、UI を固めない。現在地がごみ箱のときは git 管理下の判定そのものを行わず、シェルから読んだごみ箱の中身だけを一覧へ注ぐ。
	/// </summary>
	/// <param name="path">現在地とするフォルダーのフルパス。ごみ箱を指すパスも受け付ける。</param>
	private async Task SetCurrentPathAsync(string path)
	{
		var generation = ++loadGeneration;

		// 戻る・進むで辿るための足取りを積む。履歴を辿る移動そのものでは積まず、同じ場所への設定し直しでも積まない。通常の移動で足取りが分岐したら、元の進む先はもう辿れないため捨てる。
		if (!navigatingThroughHistory && !string.IsNullOrEmpty(CurrentPath) && !PathsEqual(CurrentPath, path))
		{
			backStack.Add(CurrentPath);
			while (backStack.Count > MaxHistory)
			{
				backStack.RemoveAt(0);
			}

			forwardStack.Clear();
			UpdateHistoryNavigation();
		}

		CurrentPath = path;

		// 次回起動時にこのフォルダーへ復帰できるよう、移動のたびに現在地を自分のスロットへ保存する。これにより終了時に表示していたフォルダーが常に最新の状態で残る。
		sessionStore.SaveWindowLastPath(windowSession.WindowId, path);

		// 移動のたびに訪問先を履歴の先頭へ積む。現在地の保存と同じ契機で行うため、履歴の先頭は常に現在地と一致する。
		RecordHistory(path);

		UpdateSegments(path);
		SyncTreeSelection(path);

		// このフォルダーに適用する並び順を、読み込みより先に確定させる。以降の整列(SortEntries)と列見出しのシェブロンをこの並びに合わせる。
		ApplyFolderSort(path);

		// このフォルダーに適用する表示モードも、読み込みより先に確定させる。項目を注ぎ込む前にビュー側がパネルとテンプレートを差し替えられるようにする。
		ApplyFolderFileView(path);

		// 検索の絞り込みは前のフォルダー限りのものとして解く。移動先のファイル一覧は絞り込み無しの全項目で始める。
		FileSearchQuery = string.Empty;

		Commits.Clear();
		CommitGroups.Clear();
		Entries.Clear();

		// 掲げる列も行える操作もここで決まる。ビュー側はこの値の変化で行のテンプレートを差し替えるため、前の現在地の項目をすべて退けた後に切り替え、差し替えたテンプレートが前の種類の項目に当たらないようにする。
		IsRecycleBin = recycleBinFolder.IsRecycleBinPath(path);

		// コミットログの読み込み範囲は移動先のリポジトリで数え直す。前のリポジトリで追加読み込みをして広げた上限は持ち越さず、1 ページ分から始める。
		commitLimit = CommitPageSize;
		hasMoreCommits = false;

		// 前のリポジトリのWIP行を新しい読み込みが済むまで残さないよう、変更の集計も空へ戻す。
		workingTree = WorkingTreeStatus.Empty;

		// 参照ピッカーと関連リポジトリピッカーの内容も前のリポジトリ限りのもの。控えを空へ戻し、次に開いたときに現在地のものを読み直させる。HEAD の表示名も新しい読み込みが定めるまで空にする。
		allRefs = [];
		refsLoaded = false;
		refQuery = string.Empty;
		RefGroups.Clear();
		RefListEmpty = false;
		RelatedGroups.Clear();
		RelatedListEmpty = false;
		HeadName = string.Empty;
		Upstream = null;

		// タブ行のサブモジュール表示も前のリポジトリ限りのもの。新しい読み込みが定めるまで消しておく。
		ApplySubmoduleBanner(null);

		// 移動に伴い選択は解けるため、右の変更ファイル一覧も畳んでおく。
		ClearSelectedChanges();

		// リポジトリを移るため、前のリポジトリで入力しかけたコミットメッセージと amend の指定は持ち越さない。身元表示も前のリポジトリのものを残さず、移動先の読み込みが定めるまで空へ戻す。
		CommitMessage = string.Empty;
		IsAmend = false;
		ApplyCommitIdentity(null, null);

		// ごみ箱は git 管理下になりえないため、リポジトリの検出もコミットの取得も行わず、中身の読み込みだけで済ませる。
		if (IsRecycleBin)
		{
			currentRepositoryWorkingDirectory = null;
			currentGitPath = null;
			IsRepository = false;
			ActiveView = ClientView.Files;
			StatusText = CoreLoc.Get("StatusLoadingRecycleBin");

			// シェルへの問い合わせは項目数に応じて待たされるため、フォルダーの列挙と同じくバックグラウンドスレッドへ逃がす。
			var items = await Task.Run(recycleBinFolder.GetEntries);
			if (generation != loadGeneration)
			{
				return;
			}

			foreach (var entry in SortEntries(items))
			{
				Entries.Add(entry);
			}

			UpdateRecycleBinStatusText();
			UpdateWatch(null, null);
			return;
		}

		StatusText = CoreLoc.Get("StatusLoadingCommitLog");

		// LibGit2Sharp の呼び出しとファイルシステムの列挙は同期かつ I/O を伴うため、バックグラウンドスレッドへ逃がす。await の継続は呼び出し元の UI スレッドへ戻るため、以降の Commits/Entries 更新は UI スレッド上で行われる。この性質に依存するので ConfigureAwait(false) は付けない。
		var result = await Task.Run(() => LoadFolder(path));

		// この読み込みの完了までに別の読み込みが始まっていれば、結果は古いものとして破棄する。
		if (generation != loadGeneration)
		{
			return;
		}

		foreach (var entry in SortEntries(result.Entries))
		{
			Entries.Add(entry);
		}

		// 読み直しで項目が作り直されると切り取り中の印も失われるため、クリップボードの現状から付け直す。
		ApplyCutMarks();

		if (result.Probe.Location is not RepositoryLocation location)
		{
			// 現在地はリポジトリの根ではない。ファイル一覧ビューへ切り替え、リポジトリ関連の操作は開く対象が無いため無効になる。ただし判定保留(根らしいが一時的に開けなかった)のときは、リポジトリ無しと決めつけず、掴めた .git を監視して次の変化で読み直せるようにする。
			currentRepositoryWorkingDirectory = null;
			currentGitPath = null;
			IsRepository = false;
			ActiveView = ClientView.Files;
			ApplyCommitIdentity(null, null);

			if (result.Probe.Detection == RepositoryDetection.Unavailable)
			{
				StatusText = CoreLoc.Format("StatusRepoLoadFailed", path);
				UpdateWatch(path, result.Probe.GitPath);
			}
			else
			{
				StatusText = BuildNonRepositoryStatusText(path);
				SyncNonRepositoryNotice();
				UpdateWatch(path, null);
			}

			return;
		}

		currentRepositoryWorkingDirectory = location.WorkingDirectory;
		currentGitPath = location.GitPath;
		IsRepository = true;
		workingTree = result.Status;
		hasMoreCommits = result.Page.HasMore;
		HeadName = result.HeadName ?? string.Empty;
		Upstream = result.Upstream;
		ApplySubmoduleBanner(result.Submodule);
		ApplyCommitIdentity(result.Identity, result.HeadAuthor);

		// このリポジトリで前回選んでいたビューを復元する。初めて訪れるリポジトリでは既定でコミットログを見せる。
		ActiveView = viewByRepository.TryGetValue(NormalizeKey(location.WorkingDirectory), out var remembered) ? remembered : ClientView.Log;

		foreach (var commit in result.Page.Commits)
		{
			Commits.Add(commit);
		}

		RebuildCommitGroups();
		UpdateRepositoryStatusText(location);
		UpdateWatch(path, location.GitPath);
	}










	/// <summary>
	/// 現在地フォルダーとリポジトリの .git を監視対象にする。前回と同じ対象なら張り替えず、変わったときだけ監視をやり直す。読み直しは監視自身の通知でも起こるため、そのたびに監視を作り直す無駄を避ける。ごみ箱は実体のあるフォルダーを持たずファイルシステムの監視が効かないため、ごみ箱を見ている間だけシェルの通知の購読へ切り替える。
	/// </summary>
	/// <param name="folderPath">監視する現在地フォルダー。ごみ箱を見ているときは null。</param>
	/// <param name="gitPath">監視するリポジトリの .git ディレクトリ。git 管理下でなければ null。</param>
	private void UpdateWatch(string? folderPath, string? gitPath)
	{
		recycleBinFolder.Watch(IsRecycleBin);

		if (string.Equals(folderPath, watchedFolder, StringComparison.OrdinalIgnoreCase) && string.Equals(gitPath, watchedGitPath, StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		watchedFolder = folderPath;
		watchedGitPath = gitPath;
		folderWatcher.Watch(folderPath, gitPath);
	}




	/// <summary>
	/// 監視サービスが現在地の変化を検知したときの受け口。通知はスレッドプール上で届くため、UI スレッドへ戻したうえで現在地を読み直す。
	/// </summary>
	private void OnWatchedChanged()
	{
		uiDispatcher.Post(() => _ = RefreshAsync());
	}




	/// <summary>
	/// 現在地の内容を、表示状態を保ったまま読み直す。ファイル一覧の項目とコミットログを最新のディスク内容へ差分反映し、選択・スクロール位置・表示中のビューを保つ。名前を編集中の項目があるときは、その編集を巻き込まないよう更新を見送る。編集が済めばその操作自身が一覧を整え、次の更新契機で最新化される。現在地が未設定・不在のときは何もしない。
	/// </summary>
	public async Task RefreshAsync()
	{
		var path = CurrentPath;

		if (IsRecycleBin)
		{
			await RefreshRecycleBinAsync();
			return;
		}

		if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
		{
			return;
		}

		foreach (var entry in Entries)
		{
			if (entry.IsEditing)
			{
				return;
			}
		}

		var generation = ++loadGeneration;

		var result = await Task.Run(() => LoadFolder(path));

		// この読み込みの完了までに別の読み込みが始まっていれば、結果は古いものとして破棄する。
		if (generation != loadGeneration)
		{
			return;
		}

		ReconcileEntries(result.Entries);

		// この場で git init されたり .git が消えたりすれば、根の在り処は移動せずとも変わる。パンくずの印を引き直して現状に合わせる。
		UpdateSegments(path);

		if (result.Probe.Detection == RepositoryDetection.Unavailable)
		{
			// .git を一時的に開けなかっただけかもしれない。git 操作の最中は .git がロックされることがあり、その瞬間の読み直しがここへ来る。非管理と即断すると、直前まで見ていたコミットログを失い、監視まで畳んで自力で回復できなくなる。そこで表示中のリポジトリ状態はそのまま保ち、次の変化での読み直しに回復を委ねる。掴めた .git を監視し、掴めなければ現在の監視を保つことで、続く git 操作の変化を確実に拾えるようにする。
			UpdateWatch(path, result.Probe.GitPath ?? currentGitPath);
			return;
		}

		if (result.Probe.Location is not RepositoryLocation location)
		{
			// 現在地の .git が無くなった(例: .git を削除した)ことが確定した場合は、ファイル一覧ビューへ切り替え、コミットログにはコミットが無い理由の案内だけを残す。監視はフォルダー側に残すため、後で .git が作り直されれば読み直して回復できる。
			currentRepositoryWorkingDirectory = null;
			currentGitPath = null;
			IsRepository = false;
			ActiveView = ClientView.Files;
			Commits.Clear();
			SyncNonRepositoryNotice();
			workingTree = WorkingTreeStatus.Empty;
			hasMoreCommits = false;

			// リポジトリで無くなった以上、参照ピッカーと関連リポジトリピッカーの控えも HEAD の表示名も残しておけない。
			allRefs = [];
			refsLoaded = false;
			refQuery = string.Empty;
			RefGroups.Clear();
			RefListEmpty = false;
			RelatedGroups.Clear();
			RelatedListEmpty = false;
			HeadName = string.Empty;
			Upstream = null;
			ApplySubmoduleBanner(null);
			ApplyCommitIdentity(null, null);

			ClearSelectedChanges();
			StatusText = BuildNonRepositoryStatusText(path);
			UpdateWatch(path, null);
			return;
		}

		// 表示中のビューは保つ。読み直しのたびにビューが記憶へ引き戻されると、ファイル一覧を見ている最中にコミットログへ飛ぶなど利用者の操作を奪ってしまうため。
		currentRepositoryWorkingDirectory = location.WorkingDirectory;
		currentGitPath = location.GitPath;
		IsRepository = true;
		workingTree = result.Status;
		HeadName = result.HeadName ?? string.Empty;
		Upstream = result.Upstream;
		ApplySubmoduleBanner(result.Submodule);
		ApplyCommitIdentity(result.Identity, result.HeadAuthor);

		// 末尾の行の意味は読み込み済みの範囲で決まるため、コミットの反映より先に最新の値へ更新しておく。
		hasMoreCommits = result.Page.HasMore;
		ReconcileCommits(result.Page.Commits);
		SyncWorkingTreeGroup();
		UpdateRepositoryStatusText(location);
		UpdateWatch(path, location.GitPath);

		// 作業ツリーを表示中なら、変更ファイル一覧も最新の内容へ読み直す。コミットを表示中のときは、そのコミットの差分は変わらないため触らない。
		if (selectedLogItem is WorkingTreeEntry)
		{
			await ShowChangesForAsync(selectedLogItem);
		}
	}




	/// <summary>
	/// ごみ箱の中身を、表示状態を保ったまま読み直す。名前を編集できない項目ばかりのため編集中の見送りは要らず、読み直した内容をそのまま一覧へ差分反映する。
	/// </summary>
	private async Task RefreshRecycleBinAsync()
	{
		var generation = ++loadGeneration;

		var items = await Task.Run(recycleBinFolder.GetEntries);

		// この読み込みの完了までに別の読み込みが始まっていれば、結果は古いものとして破棄する。
		if (generation != loadGeneration)
		{
			return;
		}

		ReconcileEntries(items);
		UpdateRecycleBinStatusText();
	}




	/// <summary>
	/// ファイル一覧の項目を、読み直した内容へ差分反映する。消えた項目を取り除き、残った項目には更新日時とサイズの変化を写し取り、新しく現れた項目を並び順の正しい位置へ挿入する。最後に並び順を整え直し、更新日時やサイズの変化で位置が変わる場合にも表示順を保つ。既にある項目はそのまま残すため、選択やスクロール位置、参照の同一性が保たれる。同一性は項目ごとの鍵(<see cref="FileSystemEntryBase.IdentityKey"/>)で判定する。
	/// </summary>
	/// <param name="loaded">読み直した現在地直下の項目。</param>
	private void ReconcileEntries(IReadOnlyList<FileSystemEntryBase> loaded)
	{
		var loadedByKey = new Dictionary<string, FileSystemEntryBase>(StringComparer.OrdinalIgnoreCase);
		foreach (var entry in loaded)
		{
			loadedByKey[entry.IdentityKey] = entry;
		}

		for (int i = Entries.Count - 1; i >= 0; i--)
		{
			if (!loadedByKey.ContainsKey(Entries[i].IdentityKey))
			{
				Entries.RemoveAt(i);
			}
		}

		var existingKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var entry in Entries)
		{
			existingKeys.Add(entry.IdentityKey);

			if (!loadedByKey.TryGetValue(entry.IdentityKey, out var fresh))
			{
				continue;
			}

			// 残った項目はディスク上で更新日時やサイズが変わっていることがあるため、最新の値を写し取る。ごみ箱の項目は捨てられた後に中身が変わらないため、写すのはサイズだけで足りる。
			entry.Size = fresh.Size;
			if (entry is FileSystemEntry current && fresh is FileSystemEntry latest)
			{
				current.Modified = latest.Modified;
				current.Created = latest.Created;
				current.Accessed = latest.Accessed;
			}
		}

		foreach (var entry in loaded)
		{
			if (existingKeys.Add(entry.IdentityKey))
			{
				Entries.Insert(SortedIndexOf(entry), entry);
			}
		}

		// 残った項目の更新日時やサイズが変わっていれば、更新日時順・サイズ順での位置も変わりうる。並び順を整え直して表示順を保つ。
		ResortEntries();
	}




	/// <summary>
	/// コミットログを、読み直した内容へ差し替える。並びが変わっていないときは一覧を組み直さず、ブランチとタグの札だけを最新の内容へ写し替えて余計な再描画を避ける。末尾に古いコミットが増えただけのとき(追加読み込み)は、一覧を組み直さず増えた分だけを継ぎ足し、表示中のコミットの実体をそのまま残して選択とスクロール位置を保つ。
	/// </summary>
	/// <param name="loaded">読み直したコミット一覧。</param>
	private void ReconcileCommits(IReadOnlyList<CommitInfo> loaded)
	{
		// コミットは内容がハッシュで一意に定まるため、同じハッシュが同じ順で並ぶなら中身は同一とみなせる。グラフ描画データは読み込み後に割り当てるものであり同一性の判断材料にはしないため、ハッシュの並びだけで並びの変化を判じる。
		if (SameCommitOrder(loaded))
		{
			// ブランチやタグの付け外しは、指す先のコミットを変えないため並びには現れない。並びが同じでも札は変わりうるので、表示中のコミットの実体を残したまま札だけを写し替える。
			SyncCommitRefs(loaded);

			// コミットの並びが同じでも、読み込みの上限を広げて末尾まで届いていれば、末尾の行は追加読み込みの誘いから終わりの案内へ変わる。
			SyncFooterGroup();
			return;
		}

		if (ExtendsCommits(loaded))
		{
			AppendCommits(loaded);
			return;
		}

		Commits.Clear();
		foreach (var commit in loaded)
		{
			Commits.Add(commit);
		}

		RebuildCommitGroups();
	}




	/// <summary>
	/// 表示中のコミットと読み直したコミットが、同じハッシュを同じ順で並べているかを判じる。件数か、いずれかの位置のハッシュが食い違えば異なるとみなす。
	/// </summary>
	/// <param name="loaded">読み直したコミット一覧。</param>
	/// <returns>件数も各位置のハッシュも一致するなら true。</returns>
	private bool SameCommitOrder(IReadOnlyList<CommitInfo> loaded)
	{
		if (Commits.Count != loaded.Count)
		{
			return false;
		}

		for (int i = 0; i < loaded.Count; i++)
		{
			if (!string.Equals(Commits[i].Sha, loaded[i].Sha, StringComparison.Ordinal))
			{
				return false;
			}
		}

		return true;
	}




	/// <summary>
	/// 表示中のコミットのブランチとタグの札、そして現在地(HEAD)の印を、読み直した内容へ写し替える。コミットの実体はそのまま残すため、選択もスクロール位置も保たれる。タグの付け外しもブランチの操作もチェックアウトも、指す先のコミットを変えるだけで並びは変えないため、並びが同じ読み直しでもこの経路で最新化する必要がある。変わったものだけを差し替え、変わっていないものには触れずに余計な再描画を避ける。
	/// </summary>
	/// <param name="loaded">読み直したコミット一覧。表示中のコミットと同じ並びで始まることを前提とする。</param>
	private void SyncCommitRefs(IReadOnlyList<CommitInfo> loaded)
	{
		bool headMoved = false;

		for (int i = 0; i < Commits.Count && i < loaded.Count; i++)
		{
			var current = Commits[i];

			if (!SameBranches(current.Branches, loaded[i].Branches))
			{
				current.Branches = loaded[i].Branches;

				// 読み込んだばかりの札はまだ色番号を持たない。グラフの割り当ては据え置いたままなので、写し替えた札にだけ節点の色を配り直す。
				AssignBranchColors(current);
			}

			if (!current.Tags.SequenceEqual(loaded[i].Tags))
			{
				current.Tags = loaded[i].Tags;
			}

			if (current.IsHead != loaded[i].IsHead)
			{
				current.IsHead = loaded[i].IsHead;
				headMoved = true;
			}
		}

		if (!headMoved)
		{
			return;
		}

		// 現在地の節点は二重丸で描き分けるため、HEAD が移ったらグラフを組み直して印をその行へ移す。WIP 行から下ろすレーンも HEAD を追って繋ぎ直すため、桁の割り当てごと既存の行へ配り直す。
		RefreshGraphLanes();

		// 選択中のコミットが HEAD でなくなった(あるいは HEAD になった)なら、修正(amend)の入口の要否も変わる。amend が差し替えるのは常に現在の HEAD であり、入口を出したままにすると選んでいるコミットとは別のコミットを書き換えてしまう。
		IsHeadCommitSelected = selectedLogItem is CommitInfo { IsHead: true, IsStash: false };
	}









	/// <summary>
	/// 表示中のブランチの札と、読み直したブランチの札が同じ内容かどうかを判じる。色番号はグラフのレイアウトが済んで初めて定まるもので、読み直した直後の札は必ず既定値を持つ。札の同一性とは無関係なため、名前と区分だけで比べる。
	/// </summary>
	/// <param name="current">表示中の札。</param>
	/// <param name="loaded">読み直した札。</param>
	/// <returns>件数も各位置の名前と区分も一致するなら true。</returns>
	private static bool SameBranches(IReadOnlyList<BranchRef> current, IReadOnlyList<BranchRef> loaded)
	{
		if (current.Count != loaded.Count)
		{
			return false;
		}

		for (int i = 0; i < current.Count; i++)
		{
			if (current[i].Name != loaded[i].Name || current[i].IsRemote != loaded[i].IsRemote || current[i].IsHead != loaded[i].IsHead)
			{
				return false;
			}
		}

		return true;
	}









	/// <summary>
	/// 読み直したコミットが、表示中のコミットの末尾へ古いものを継ぎ足しただけの並びかどうかを判じる。表示中の全件が同じハッシュで同じ順に並び、その後ろへ 1 件以上増えているときに true。追加読み込みの結果はこの形になるため、一覧を組み直さず末尾へ継ぎ足すだけで済ませられる。
	/// </summary>
	/// <param name="loaded">読み直したコミット一覧。</param>
	/// <returns>表示中のコミットの末尾へ継ぎ足しただけの並びなら true。</returns>
	private bool ExtendsCommits(IReadOnlyList<CommitInfo> loaded)
	{
		if (Commits.Count == 0 || loaded.Count <= Commits.Count)
		{
			return false;
		}

		for (int i = 0; i < Commits.Count; i++)
		{
			if (!string.Equals(Commits[i].Sha, loaded[i].Sha, StringComparison.Ordinal))
			{
				return false;
			}
		}

		return true;
	}




	/// <summary>
	/// 読み直したコミットのうち、末尾に増えた分だけを一覧へ継ぎ足す。既に表示しているコミットの実体はそのまま残すため、選択もスクロール位置も保たれる。継ぎ足した分は期間ごとのグループへ振り分け、末尾の行も新しい読み込み状況へ合わせ直す。
	/// </summary>
	/// <param name="loaded">読み直したコミット一覧。先頭は表示中のコミットと同じ並びで、その後ろへ古いコミットが続くことを前提とする。</param>
	private void AppendCommits(IReadOnlyList<CommitInfo> loaded)
	{
		var added = new List<CommitInfo>(loaded.Count - Commits.Count);
		for (int i = Commits.Count; i < loaded.Count; i++)
		{
			added.Add(loaded[i]);
			Commits.Add(loaded[i]);
		}

		// レーンは上の行から順に決まるため、末尾へ足しても既存の行の割り当てはおおむね変わらないが、これまで範囲の外だった HEAD が読み込まれて WIP のレーンが新たに起きると、桁の割り当てが全体で変わりうる。グラフを計算し直し、既存の見出しや WIP 行へも確定後のレーンを配り直す。
		RefreshGraphLanes();

		AppendCommitGroups(added);

		// 表示範囲が広がり、これまで飛べなかった古い親へ飛べるようになることがある。選択中のコミットの親リンクを組み直して反映する。
		BuildParentLinks(SelectedCommitDetail);
	}




	/// <summary>
	/// <see cref="CommitGroups"/> を <see cref="Commits"/> と作業ツリーの現在の内容から作り直す。未コミットの変更があれば先頭に WIP グループを置き、続けて各コミットを現在時刻からの経過で期間ごとに振り分け、空でない期間だけを規定の順で並べる。最後に、読み込み済みの範囲の終わりを示す行を末尾へ置く。
	/// </summary>
	private void RebuildCommitGroups()
	{
		CommitGroups.Clear();

		// グラフのレーンは、グループへ振り分ける前に計算して各コミット行へ割り当てる。見出しの通過レーンと末尾の行の縦線が、確定したレーンを参照できるようにするため。
		ApplyGraph();

		if (workingTree.HasChanges)
		{
			CommitGroups.Add(CreateWorkingTreeGroup(workingTree));
		}

		foreach (var group in BuildCommitGroups(Commits, DateTimeOffset.Now))
		{
			AssignHeaderLanes(group);
			CommitGroups.Add(group);
		}

		SyncFooterGroup();
	}




	/// <summary>
	/// コミット全体の並びからグラフのレーンを計算し、各コミット行へ割り当てる。作業ツリーに未コミットの変更があるときは、WIP 行から HEAD へ下ろすレーンも参加させて計算する。あわせて、桁幅の決め手となる最大レーン数と、末尾の行から下へ続くレーン、WIP のレーンが起きたかどうかも確定させる。
	/// </summary>
	private void ApplyGraph()
	{
		string? wipParentSha = workingTree.HasChanges ? Commits.FirstOrDefault(c => c.IsHead)?.Sha : null;
		var graph = CommitGraphBuilder.Build(Commits, wipParentSha);
		for (int i = 0; i < Commits.Count; i++)
		{
			Commits[i].Graph = graph.Rows[i];

			// ブランチの札の色を、そのコミットの節点の色に合わせる。札の色付けをレイアウトと同じ契機で確定させる。
			AssignBranchColors(Commits[i]);
		}

		GraphLaneCount = graph.LaneCount;
		trailingLanes = graph.TrailingLanes;
		hasWorkingTreeLane = graph.HasWorkingTreeLane;
	}




	/// <summary>
	/// グループの組み直しを伴わずにレーンの配置が変わりうる契機(WIP レーンの起き伏し・HEAD の移動・末尾への継ぎ足し)で、グラフを計算し直し、確定後のレーンを既存の行へ配り直す。見出しの通過レーンと WIP 行の点線の印、末尾の行の縦線を最新のグラフに合わせる。
	/// </summary>
	private void RefreshGraphLanes()
	{
		ApplyGraph();

		foreach (var group in CommitGroups)
		{
			if (group.Kind == CommitGroupKind.Period)
			{
				AssignHeaderLanes(group);
			}
		}

		SyncWorkingTreeEntryMarks();
		SyncFooterGroup();
	}




	/// <summary>
	/// グループの見出しを貫く通過レーンを、そのグループの先頭コミットの上端に生きているレーンから定める。境目の直前の行から下りてくる軌道を、見出しへそのまま縦に通すために用いる。グラフの割り当てが済んだ後に呼ぶ。
	/// </summary>
	/// <param name="group">通過レーンを定める対象の期間グループ。</param>
	private static void AssignHeaderLanes(CommitGroup group)
	{
		if (group.Count > 0 && group[0] is CommitInfo first && first.Graph is not null)
		{
			group.GraphLanes = first.Graph.IncomingLanes;
		}
	}




	/// <summary>
	/// コミットログ末尾の行を、現在の読み込み状況に合わせる。コミットが 1 件でもあれば末尾に 1 行を置き、まだ古いコミットが残っていれば追加読み込みの誘いを、すべて読み終えていればこれより前にコミットが無い旨を示す。コミットの無いリポジトリでは置かない。既にある行が今の状況と食い違わないなら、置き直さずそのまま残す。
	/// </summary>
	private void SyncFooterGroup()
	{
		var existing = CommitGroups.Count > 0 && CommitGroups[^1].IsFooter ? CommitGroups[^1] : null;

		if (Commits.Count == 0)
		{
			if (existing is not null)
			{
				CommitGroups.Remove(existing);
			}

			return;
		}

		// レーンの実体は、グラフを組み直したときにだけ別のものへ差し替わる。同じ実体を指したままで先の有無も変わっていなければ、行の内容は今の状況と食い違わない。
		if (existing?.Count > 0 && existing[0] is CommitLogFooter current && current.HasMore == hasMoreCommits && ReferenceEquals(current.GraphLanes, trailingLanes))
		{
			return;
		}

		var footer = new CommitLogFooter { HasMore = hasMoreCommits, GraphLanes = trailingLanes };
		if (existing is null)
		{
			CommitGroups.Add(CommitGroup.ForFooter());
			CommitGroups[^1].Add(footer);
		}
		else
		{
			existing[0] = footer;
		}
	}




	/// <summary>
	/// 非リポジトリのフォルダーで、コミットログが無い理由の案内を末尾の行の位置へ置く。既にある案内が今の内容と同じなら、置き直さずそのまま残す。案内文が上位の根の有無を参照するため、パンくずを更新した後に呼ぶ。
	/// </summary>
	private void SyncNonRepositoryNotice()
	{
		var caption = BuildNonRepositoryNoticeText();

		if (CommitGroups.Count == 1 && CommitGroups[0].IsFooter && CommitGroups[0].Count > 0 && CommitGroups[0][0] is CommitLogFooter current && current.Caption == caption)
		{
			return;
		}

		CommitGroups.Clear();
		var group = CommitGroup.ForFooter();
		group.Add(new CommitLogFooter { Caption = caption });
		CommitGroups.Add(group);
	}




	/// <summary>
	/// コミットログ末尾の行の項目を返す。追加読み込みの最中であることを、その行へ示させるために用いる。コミットの無いリポジトリなど、末尾の行を置いていないときは null。
	/// </summary>
	/// <returns>末尾の行の項目。置いていなければ null。</returns>
	private CommitLogFooter? FooterItem()
	{
		if (CommitGroups.Count > 0 && CommitGroups[^1] is CommitGroup group && group.IsFooter && group.Count > 0)
		{
			return group[0] as CommitLogFooter;
		}

		return null;
	}




	/// <summary>
	/// コミットのブランチの札の色を、そのコミットの節点の色に合わせる。グラフのレーンと札の色をひも付けて、どの色の線がどのブランチかを目で辿れるようにする。グラフの割り当てが済んだ後に呼ぶ。指すコミットにグラフの割り当てがまだ無いときは何もしない。
	/// </summary>
	/// <param name="commit">札の色を合わせる対象のコミット。</param>
	private static void AssignBranchColors(CommitInfo commit)
	{
		if (commit.Graph is not CommitGraphRow row)
		{
			return;
		}

		foreach (var branch in commit.Branches)
		{
			branch.ColorIndex = row.NodeColorIndex;
		}
	}




	/// <summary>
	/// コミットを読み直さない更新でも、先頭の WIP グループだけを作業ツリーの現在の状態に合わせる。変更があって先頭に WIP グループが無ければ挿入し、集計が変わっていれば項目を差し替え、変更が無くなっていれば取り除く。コミットの並びが変わらない読み直しでは <see cref="RebuildCommitGroups"/> が呼ばれないため、この経路で WIP 行を最新化する。
	/// </summary>
	private void SyncWorkingTreeGroup()
	{
		bool hasGroup = CommitGroups.Count > 0 && CommitGroups[0].IsWorkingTree;

		if (workingTree.HasChanges)
		{
			if (!hasGroup)
			{
				// WIP グループが新たに現れた。WIP のレーンが加わって桁の割り当てが変わりうるため、グラフを組み直してから先頭へ挿す。
				RefreshGraphLanes();
				CommitGroups.Insert(0, CreateWorkingTreeGroup(workingTree));
				return;
			}

			// 既にある WIP 項目は、集計が変わったときだけ差し替える。同じ内容なら余計な更新を避け、選択やスクロールを乱さない。点線の印は WIP のレーンの有無で決まり、集計だけの差し替えでは変わらないため据え置く。
			if (CommitGroups[0][0] is WorkingTreeEntry entry && entry.Status == workingTree)
			{
				return;
			}

			CommitGroups[0][0] = CreateWorkingTreeEntry(workingTree);
		}
		else if (hasGroup)
		{
			// WIP グループが消えた。先頭から外し、WIP のレーンが抜けて桁の割り当てが変わりうるため、グラフも組み直す。
			CommitGroups.RemoveAt(0);
			RefreshGraphLanes();
		}
	}




	/// <summary>
	/// 作業ツリーの WIP 行 1 件だけを収めた、コミットログ先頭に置くグループを作る。
	/// </summary>
	/// <param name="status">WIP 行が示す作業ツリーの変更の集計。</param>
	/// <returns>WIP 行 1 件を収めたグループ。</returns>
	private CommitGroup CreateWorkingTreeGroup(WorkingTreeStatus status)
	{
		var group = CommitGroup.ForWorkingTree();
		group.Add(CreateWorkingTreeEntry(status));
		return group;
	}




	/// <summary>
	/// WIP 行の項目を、直近のグラフ計算に合わせた点線の印を付けて作る。HEAD へのレーンが起きていれば下の行へ連ねる点線を、コミットは在るのに HEAD が読み込み済みの範囲に無ければ行き先が未読込であることを示す切れ端を選ぶ。
	/// </summary>
	/// <param name="status">WIP 行が示す作業ツリーの変更の集計。</param>
	/// <returns>点線の印を付けた WIP 行の項目。</returns>
	private WorkingTreeEntry CreateWorkingTreeEntry(WorkingTreeStatus status)
	{
		return new WorkingTreeEntry(status)
		{
			ConnectsToHead = hasWorkingTreeLane,
			HasSeveredHead = !hasWorkingTreeLane && Commits.Count > 0,
		};
	}




	/// <summary>
	/// 先頭の WIP 行の点線の印を、直近のグラフ計算に合わせる。印が既に合っていれば差し替えず、選択やスクロールを乱さない。WIP グループが無ければ何もしない。
	/// </summary>
	private void SyncWorkingTreeEntryMarks()
	{
		if (CommitGroups.Count > 0 && CommitGroups[0].IsWorkingTree && CommitGroups[0][0] is WorkingTreeEntry entry)
		{
			var fresh = CreateWorkingTreeEntry(entry.Status);
			if (entry.ConnectsToHead != fresh.ConnectsToHead || entry.HasSeveredHead != fresh.HasSeveredHead)
			{
				CommitGroups[0][0] = fresh;
			}
		}
	}




	/// <summary>
	/// コミットログで選択した項目の変更ファイルを読み込み、右の変更ファイル一覧へ表示する。コミットではそのコミットと親との差分を見出し無しの 1 グループで示し、併せてコミットの詳細も読んで見出しに掲げる。WIP 行では作業ツリーの変更を「未ステージ」「ステージ済み」の 2 グループで示す。選択が解けた(null)ときやリポジトリ外では一覧を畳む。git の読み取りはバックグラウンドスレッドで行い、UI を固めない。項目を素早く選び替えたときは、後から始まった読み込みだけを反映する。
	/// </summary>
	/// <param name="item">変更ファイルを表示する対象の項目。選択が解けたときは null。</param>
	public async Task ShowChangesForAsync(ICommitLogItem? item)
	{
		selectedLogItem = item;

		if (item is null || currentGitPath is null)
		{
			ClearSelectedChanges();
			return;
		}

		var gitPath = currentGitPath;
		var generation = ++changesGeneration;

		IReadOnlyList<DiffFileGroup> groups;
		CommitDetail? detail = null;
		bool isWorkingTree = item is WorkingTreeEntry;
		if (isWorkingTree)
		{
			groups = await Task.Run(() => gitService.GetWorkingTreeFileChanges(gitPath));
		}
		else if (item is CommitInfo commit)
		{
			// 変更ファイルと詳細は同じコミットについての読み取りのため、1 度のバックグラウンド処理でまとめて読み、見出しと一覧が別々の間合いで入れ替わらないようにする。
			var sha = commit.Sha;
			var loaded = await Task.Run(() => (Changes: gitService.GetCommitFileChanges(gitPath, sha), Detail: gitService.GetCommitDetail(gitPath, sha)));
			groups = loaded.Changes;
			detail = loaded.Detail;
		}
		else
		{
			ClearSelectedChanges();
			return;
		}

		// この読み込みの完了までに別の項目が選ばれていれば、結果は古いものとして破棄する。
		if (generation != changesGeneration)
		{
			return;
		}

		// コミット欄の表示可否と、通常コミットの可否に用いるステージ済みの有無を、選択中の対象に合わせて更新する。作業ツリーを選んでいるときだけコミット欄を出し、ステージ済みのグループがあればコミットできる。ステージ済みのグループは該当ファイルが 1 件以上あるときにのみ作られるため、その有無をそのままステージ済みの有無とみなす。
		IsWorkingTreeSelected = isWorkingTree;
		HasStagedChanges = isWorkingTree && groups.Any(group => group.Side == WorkingTreeSide.Staged);
		IsHeadCommitSelected = item is CommitInfo { IsHead: true, IsStash: false };
		SelectedCommitDetail = detail;
		BuildParentLinks(detail);

		// 読み直した内容が今の一覧と同じなら、組み直さない。ステージ・ステージ解除の直後は、自分の即時反映と、索引の変化を捉えた監視からの読み直しとが同じ内容を続けて届ける。そのまま二度組み直すと一覧が二度書き換わってちらついて見えるため、内容が変わらないときは件数だけ整えて一覧はそのまま残す。
		if (SelectedChangeGroupsMatch(groups))
		{
			SelectedChangesEmpty = SelectedChangeGroups.Count == 0;
			HasSelectedChanges = true;
			return;
		}

		SelectedChangeGroups.Clear();
		foreach (var group in groups)
		{
			SelectedChangeGroups.Add(group);
		}

		SelectedChangesEmpty = SelectedChangeGroups.Count == 0;
		HasSelectedChanges = true;
	}




	/// <summary>
	/// 変更ファイル 1 件を外部の比較アプリへ渡せる形に整える。表示中の対象(コミットの差分か作業ツリーの変更か)に応じて比べる両側を定め、ファイルとして存在しない側は一時ファイルへ書き出す。書き出しは git の読み取りを伴うためバックグラウンドスレッドで行い、UI を固めない。整えられなかったときは状態文へ理由を示して null を返す。
	/// </summary>
	/// <param name="entry">対象の変更ファイル。表示中の変更ファイル一覧の項目を渡す。</param>
	/// <returns>比較アプリへ渡す左右の指定。整えられなかったときは null。</returns>
	public async Task<DiffToolRequest?> PrepareDiffAsync(DiffFileEntry entry)
	{
		if (currentGitPath is null)
		{
			return null;
		}

		var gitPath = currentGitPath;
		DiffToolRequest? request;
		if (selectedLogItem is WorkingTreeEntry)
		{
			request = await Task.Run(() => gitService.PrepareWorkingTreeDiff(gitPath, entry));
		}
		else if (selectedLogItem is CommitInfo commit)
		{
			var sha = commit.Sha;
			request = await Task.Run(() => gitService.PrepareCommitDiff(gitPath, sha, entry));
		}
		else
		{
			return null;
		}

		if (request is null)
		{
			StatusText = CoreLoc.Format("StatusDiffPrepareFailed", entry.Path);
		}

		return request;
	}




	/// <summary>
	/// 変更ファイルの作業ツリー上のフルパスを返す。改名では改名後のパスを指す。削除済みなどでディスクに実体が無い場合もパス自体は組み立てて返すため、実在の確認は呼び出し側で行う。
	/// </summary>
	/// <param name="entry">対象の変更ファイル。</param>
	/// <returns>作業ツリー上のフルパス。現在地が git 管理下でなければ null。</returns>
	public string? GetWorkingTreeFullPath(DiffFileEntry entry)
	{
		if (currentRepositoryWorkingDirectory is null)
		{
			return null;
		}

		return Path.Combine(currentRepositoryWorkingDirectory, entry.Path.Replace('/', Path.DirectorySeparatorChar));
	}




	/// <summary>
	/// 選択中のコミットの親を、詳細に並べるリンクとして組み直す。飛び先はコミットログの表示範囲から引き当てるため、そこに居ない親(まだ読み込んでいない古い親)は飛べない印を付け、リンクを押せなくする。追加読み込みで表示範囲が広がれば飛べるようになるため、範囲が変わるたびに組み直す。コミット以外を選んでいるときは空にする。
	/// </summary>
	/// <param name="detail">選択中のコミットの詳細。コミット以外を選んでいるときは null。</param>
	private void BuildParentLinks(CommitDetail? detail)
	{
		SelectedCommitParents.Clear();

		if (detail is null)
		{
			return;
		}

		foreach (var sha in detail.ParentShas)
		{
			SelectedCommitParents.Add(new CommitParentLink(sha, GitSha.Shorten(sha), FindCommit(sha) is not null));
		}
	}




	/// <summary>
	/// コミットログに表示中のコミットから、指定のハッシュのものを探す。親コミットへのジャンプで飛び先を引き当てるのに用いる。
	/// </summary>
	/// <param name="sha">探すコミットの完全なハッシュ。</param>
	/// <returns>見つかったコミット。読み込み済みの範囲に無ければ null。</returns>
	public CommitInfo? FindCommit(string sha)
	{
		foreach (var commit in Commits)
		{
			if (string.Equals(commit.Sha, sha, StringComparison.Ordinal))
			{
				return commit;
			}
		}

		return null;
	}




	/// <summary>
	/// 現在地リポジトリのブランチとタグを読み、参照ピッカーのグループを組み直す。git の読み取りはバックグラウンドスレッドで行い、UI を固めない。読み込みを待つ間に別のリポジトリへ移っていれば、その結果は古いものとして捨てる。リポジトリ外では何もしない。
	/// </summary>
	public async Task LoadRefsAsync()
	{
		if (currentGitPath is null)
		{
			return;
		}

		var gitPath = currentGitPath;
		var refs = await Task.Run(() => gitService.GetRefs(gitPath));

		// 読み込みの間に別のリポジトリへ移っていたら、この結果は現在地のものではない。
		if (!string.Equals(gitPath, currentGitPath, StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		allRefs = refs;
		refsLoaded = true;
		RebuildRefGroups();
	}




	/// <summary>
	/// 参照ピッカーの一覧を、名前に検索語を含む参照だけへ絞り込む。空の検索語ですべてへ戻す。照合は大文字と小文字を区別しない。
	/// </summary>
	/// <param name="query">絞り込みの検索語。前後の空白は落として扱う。</param>
	public void FilterRefs(string query)
	{
		refQuery = query.Trim();
		RebuildRefGroups();
	}




	/// <summary>
	/// 参照ピッカーのグループを、読み込んだ参照の控えと現在の検索語から組み直す。種別ごとに「ブランチ」「リモート」「タグ」のグループへ分け、該当の無いグループは作らない。読み込みが済んでいて 1 件も残らないときだけ、該当なしの案内を出すよう印を立てる。
	/// </summary>
	private void RebuildRefGroups()
	{
		RefGroups.Clear();

		AddRefGroup(CoreLoc.Get("RefGroupBranches"), RepoRefKind.LocalBranch);
		AddRefGroup(CoreLoc.Get("RefGroupRemotes"), RepoRefKind.RemoteBranch);
		AddRefGroup(CoreLoc.Get("RefGroupTags"), RepoRefKind.Tag);

		RefListEmpty = refsLoaded && RefGroups.Count == 0;
	}




	/// <summary>
	/// 指定の種別の参照を検索語で絞り込み、1 件でも残れば見出し付きのグループとして参照ピッカーへ加える。
	/// </summary>
	/// <param name="title">グループ見出しに表示する文言。</param>
	/// <param name="kind">このグループに収める参照の種別。</param>
	private void AddRefGroup(string title, RepoRefKind kind)
	{
		var items = allRefs.Where(item => item.Kind == kind && (refQuery.Length == 0 || item.Name.Contains(refQuery, StringComparison.OrdinalIgnoreCase))).ToList();
		if (items.Count > 0)
		{
			RefGroups.Add(new RefGroup(title, items));
		}
	}




	/// <summary>
	/// 指定のハッシュのコミットをコミットログで見せられるようにする。読み込み済みの範囲にあればそれを返し、まだ読み込んでいない古いコミットなら、そこへ届くまで読み込み範囲を広げてから返す。ブランチから辿れないコミットや、探索の上限より深いコミットは諦め、その旨を状態文へ示して null を返す。
	/// </summary>
	/// <param name="sha">見せたいコミットの完全なハッシュ。</param>
	/// <returns>コミットログ上のコミット。見つけられなかったときは null。</returns>
	public async Task<CommitInfo?> JumpToCommitAsync(string sha)
	{
		if (FindCommit(sha) is CommitInfo alreadyLoaded)
		{
			return alreadyLoaded;
		}

		if (currentGitPath is null)
		{
			return null;
		}

		// すべて読み込み済みなのに無いなら、そのコミットはコミットログの対象(ブランチと HEAD から辿れる範囲)の外にある。読み足しても現れない。
		if (!hasMoreCommits)
		{
			StatusText = CoreLoc.Get("StatusCommitNotReachable");
			return null;
		}

		var gitPath = currentGitPath;
		StatusText = CoreLoc.Get("StatusSearchingCommit");
		var position = await Task.Run(() => gitService.FindCommitPosition(gitPath, sha, JumpSearchLimit));

		// 探索の間に別のリポジトリへ移っていたら、結果は現在地のものではない。
		if (!string.Equals(gitPath, currentGitPath, StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}

		if (position < 0)
		{
			StatusText = CoreLoc.Format("StatusCommitNotInRecent", JumpSearchLimit);
			return null;
		}

		// 見つけた位置が収まるまで読み込み上限をページ単位で広げ、読み直してから改めて引き当てる。
		commitLimit = Math.Max(commitLimit, (position + CommitPageSize - 1) / CommitPageSize * CommitPageSize);
		await RefreshAsync();

		var found = FindCommit(sha);
		if (found is null)
		{
			StatusText = CoreLoc.Get("StatusJumpToCommitFailed");
		}

		return found;
	}




	/// <summary>
	/// 現在地リポジトリのサブモジュールとリモートを読み、関連リポジトリピッカーのグループを組み直す。git の読み取りはバックグラウンドスレッドで行い、UI を固めない。読み込みを待つ間に別のリポジトリへ移っていれば、その結果は古いものとして捨てる。リポジトリ外では何もしない。
	/// </summary>
	public async Task LoadRelatedReposAsync()
	{
		if (currentGitPath is null)
		{
			return;
		}

		var gitPath = currentGitPath;
		var items = await Task.Run(() => gitService.GetRelatedRepos(gitPath));

		// 読み込みの間に別のリポジトリへ移っていたら、この結果は現在地のものではない。
		if (!string.Equals(gitPath, currentGitPath, StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		RelatedGroups.Clear();

		var submodules = items.Where(item => item.Kind == RelatedRepoKind.Submodule).ToList();
		if (submodules.Count > 0)
		{
			RelatedGroups.Add(new RelatedRepoGroup(CoreLoc.Get("RelatedGroupSubmodules"), submodules));
		}

		var remotes = items.Where(item => item.Kind == RelatedRepoKind.Remote).ToList();
		if (remotes.Count > 0)
		{
			RelatedGroups.Add(new RelatedRepoGroup(CoreLoc.Get("RelatedGroupRemotes"), remotes));
		}

		RelatedListEmpty = RelatedGroups.Count == 0;
	}




	/// <summary>
	/// 読み直した変更ファイルのグループが、今表示している一覧と過不足なく一致するかどうかを判じる。グループの数・並び・各グループの側と、各グループ内の変更ファイルが値として順に一致するときだけ true。一致するときは一覧を組み直さず、同じ内容での二重の再構築とそれに伴うちらつきを避けるために用いる。
	/// </summary>
	/// <param name="groups">読み直したグループ。</param>
	/// <returns>今の一覧と内容が一致するなら true。</returns>
	private bool SelectedChangeGroupsMatch(IReadOnlyList<DiffFileGroup> groups)
	{
		if (groups.Count != SelectedChangeGroups.Count)
		{
			return false;
		}

		for (int i = 0; i < groups.Count; i++)
		{
			var incoming = groups[i];
			var current = SelectedChangeGroups[i];
			if (incoming.Side != current.Side || incoming.Count != current.Count)
			{
				return false;
			}

			for (int j = 0; j < incoming.Count; j++)
			{
				if (incoming[j] != current[j])
				{
					return false;
				}
			}
		}

		return true;
	}




	/// <summary>
	/// 右の変更ファイル一覧を空にして畳む。選択が解けたときやリポジトリ外へ移ったときに呼ぶ。
	/// </summary>
	private void ClearSelectedChanges()
	{
		selectedLogItem = null;
		SelectedChangeGroups.Clear();
		SelectedCommitDetail = null;
		SelectedCommitParents.Clear();
		SelectedChangesEmpty = false;
		HasSelectedChanges = false;

		// 作業ツリーの選択が解けたため、コミット欄も畳み、ステージ済みの有無もリセットする。入力しかけたメッセージ自体は、同じリポジトリ内でコミットの差分と作業ツリーを行き来する間は残すため、ここでは消さない。
		IsWorkingTreeSelected = false;
		HasStagedChanges = false;
		IsHeadCommitSelected = false;
	}




	/// <summary>
	/// 渡された変更ファイルのうち未ステージのものを索引へ載せる(ステージする)。作業ツリーを表示中のときにだけ働き、選択に未ステージの項目が無いときは何もしない。改名は改名前後の両パスを対象にする。操作後は変更ファイル一覧を読み直し、載せた項目をステージ済み側へ移す。
	/// </summary>
	/// <param name="entries">操作の対象候補となる変更ファイル。ふつうは一覧で選択中の項目を渡す。未ステージ以外は無視する。</param>
	public async Task StageAsync(IEnumerable<DiffFileEntry> entries)
	{
		await ApplyStageChangeAsync(entries, WorkingTreeSide.Unstaged, stage: true);
	}




	/// <summary>
	/// 渡された変更ファイルのうちステージ済みのものを索引から降ろす(ステージ解除する)。作業ツリーを表示中のときにだけ働き、選択にステージ済みの項目が無いときは何もしない。改名は改名前後の両パスを対象にする。操作後は変更ファイル一覧を読み直し、降ろした項目を未ステージ側へ移す。
	/// </summary>
	/// <param name="entries">操作の対象候補となる変更ファイル。ふつうは一覧で選択中の項目を渡す。ステージ済み以外は無視する。</param>
	public async Task UnstageAsync(IEnumerable<DiffFileEntry> entries)
	{
		await ApplyStageChangeAsync(entries, WorkingTreeSide.Staged, stage: false);
	}




	/// <summary>
	/// ステージ・ステージ解除に共通する処理。対象候補のうち指定した側(未ステージ/ステージ済み)の項目だけを集め、その相対パスへ操作を施す。git の書き込みはバックグラウンドスレッドで行い、UI を固めない。書き込みに失敗したときは状態文へ理由を示す。成功したら、監視の通知を待たず現在選んでいる作業ツリーの変更を読み直して、未ステージ・ステージ済みの振り分けを即座に最新化する。
	/// </summary>
	/// <param name="entries">操作の対象候補となる変更ファイル。</param>
	/// <param name="side">対象とする側。この側に属する項目だけを操作する。</param>
	/// <param name="stage">ステージするなら true、ステージ解除するなら false。</param>
	private async Task ApplyStageChangeAsync(IEnumerable<DiffFileEntry> entries, WorkingTreeSide side, bool stage)
	{
		if (selectedLogItem is not WorkingTreeEntry || currentGitPath is null)
		{
			return;
		}

		var paths = CollectPaths(entries, side);
		if (paths.Count == 0)
		{
			return;
		}

		var gitPath = currentGitPath;
		bool ok = await Task.Run(() => stage ? gitService.StagePaths(gitPath, paths) : gitService.UnstagePaths(gitPath, paths));
		if (!ok)
		{
			StatusText = stage ? CoreLoc.Get("StatusStageFailed") : CoreLoc.Get("StatusUnstageFailed");
			return;
		}

		// 索引を書き換えた結果を即座に映す。監視の通知にも同じ読み直しが届くが、それを待たず今の選択(作業ツリー)を読み直して振り分けを最新化する。
		await ShowChangesForAsync(selectedLogItem);
	}




	/// <summary>
	/// 対象候補のうち、指定した側に属する項目の相対パスを重複なく集める。改名の項目は改名前のパスの変更も同じ操作へ含めるため、改名前後の両方を加える。
	/// </summary>
	/// <param name="entries">対象候補となる変更ファイル。</param>
	/// <param name="side">集める対象の側。</param>
	/// <returns>操作対象の相対パス。重複は除く。</returns>
	private static IReadOnlyList<string> CollectPaths(IEnumerable<DiffFileEntry> entries, WorkingTreeSide side)
	{
		var paths = new List<string>();
		var seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (var entry in entries)
		{
			if (entry.Side != side)
			{
				continue;
			}

			if (seen.Add(entry.Path))
			{
				paths.Add(entry.Path);
			}

			// 改名は改名前のパスの削除も同じ操作へ含める。
			if (entry.OldPath is string old && seen.Add(old))
			{
				paths.Add(old);
			}
		}

		return paths;
	}




	/// <summary>
	/// 渡された対象候補に、ステージできる(未ステージの)項目が含まれるかどうか。作業ツリーを表示中で、かつ未ステージの項目が一つでもあるときに true。ステージ操作のメニュー・ボタンの表示可否に用いる。
	/// </summary>
	/// <param name="entries">判定する対象候補。</param>
	/// <returns>ステージできる項目が含まれるなら true。</returns>
	public bool CanStage(IEnumerable<DiffFileEntry> entries)
	{
		return selectedLogItem is WorkingTreeEntry && entries.Any(entry => entry.Side == WorkingTreeSide.Unstaged);
	}




	/// <summary>
	/// 渡された対象候補に、ステージ解除できる(ステージ済みの)項目が含まれるかどうか。作業ツリーを表示中で、かつステージ済みの項目が一つでもあるときに true。ステージ解除操作のメニュー・ボタンの表示可否に用いる。
	/// </summary>
	/// <param name="entries">判定する対象候補。</param>
	/// <returns>ステージ解除できる項目が含まれるなら true。</returns>
	public bool CanUnstage(IEnumerable<DiffFileEntry> entries)
	{
		return selectedLogItem is WorkingTreeEntry && entries.Any(entry => entry.Side == WorkingTreeSide.Staged);
	}




	/// <summary>
	/// 変更ファイル一覧で選択が変わったとき、各グループへ自分の側の選択件数を伝える。見出しの一括操作ボタンは、この件数で対象と文言をグループ全体から選択分へ切り替える。見出し無しのグループ(コミットの差分)は一括操作を持たないため 0 のままにする。
	/// </summary>
	/// <param name="entries">一覧で選択中の変更ファイル。</param>
	public void UpdateChangeSelection(IEnumerable<DiffFileEntry> entries)
	{
		var selected = entries.ToList();
		foreach (var group in SelectedChangeGroups)
		{
			group.SelectedCount = group.Side is WorkingTreeSide side ? selected.Count(entry => entry.Side == side) : 0;
		}
	}










	/// <summary>
	/// コミット欄のメッセージで、索引に載った変更をコミットする。作業ツリーを表示中で、かつコミットできる状態(<see cref="CanCommit"/>)のときにだけ働く。成功したらコミット欄の入力と amend の指定を初期化する。
	/// </summary>
	public async Task CommitAsync()
	{
		if (!CanCommit || currentGitPath is null)
		{
			return;
		}

		await RunCommitAsync(currentGitPath, CommitMessage, IsAmend, resetEditor: true);
	}




	/// <summary>
	/// 選択中の HEAD のコミットを、与えたメッセージで差し替える(amend する)。HEAD のコミットを選んでいるときにだけ働く。コミット欄を経由しないため、作業ツリーに変更が無くメッセージだけを直したいときの入口になる。なお amend は索引の内容を取り込むため、ステージ済みの変更があればそれも HEAD へ混ざる(git commit --amend と同じ挙動)。
	/// </summary>
	/// <param name="message">差し替え後のコミットメッセージ。空白のみのときは何もしない。</param>
	public async Task AmendHeadCommitAsync(string message)
	{
		if (!IsHeadCommitSelected || currentGitPath is null || string.IsNullOrWhiteSpace(message))
		{
			return;
		}

		await RunCommitAsync(currentGitPath, message, amend: true, resetEditor: false);
	}




	/// <summary>
	/// コミットを実行し、結果に応じて表示を整える。git の書き込みはバックグラウンドスレッドで行い、UI を固めない。成功したら現在地を読み直してコミットログと作業ツリーを最新化する。失敗したときは理由を状態文へ示す。
	/// </summary>
	/// <param name="gitPath">コミットするリポジトリの .git ディレクトリのパス。</param>
	/// <param name="message">コミットメッセージ。</param>
	/// <param name="amend">新しいコミットを作らず HEAD を差し替えるなら true。</param>
	/// <param name="resetEditor">成功したときにコミット欄の入力と amend の指定を初期化するなら true。コミット欄から実行したときにだけ true にする。</param>
	private async Task RunCommitAsync(string gitPath, string message, bool amend, bool resetEditor)
	{
		var result = await Task.Run(() => gitService.Commit(gitPath, message, amend));
		switch (result)
		{
			case CommitResult.Success:
				if (resetEditor)
				{
					CommitMessage = string.Empty;
					IsAmend = false;
				}

				// コミットで HEAD が動いたため、コミットログと作業ツリーを読み直して最新化する。状態文は読み直しがリポジトリの状態文で上書きするため、コミット完了の知らせはその後に載せる。
				await RefreshAsync();
				StatusText = amend ? CoreLoc.Get("StatusAmendDone") : CoreLoc.Get("StatusCommitDone");
				break;

			case CommitResult.IdentityMissing:
				StatusText = CoreLoc.Get("StatusCommitIdentityMissing");
				break;

			case CommitResult.NothingToCommit:
				StatusText = CoreLoc.Get("StatusNothingStaged");
				break;

			default:
				StatusText = CoreLoc.Get("StatusCommitFailed");
				break;
		}
	}




	/// <summary>
	/// 現在のブランチへ上流(追跡先のリモート追跡枝)を取り込む。上流が進んでいるときだけ働く。独自のコミットが無ければファストフォワードで済ませ、分岐しているときは衝突しないと確かめられた場合に限りマージコミットを作る。衝突するときはリポジトリへ触れずに退き、状態文で他のツールでの解決を促す。git の書き込みはバックグラウンドスレッドで行い、UI を固めない。成功したら現在地を読み直してコミットログを最新化する。
	/// </summary>
	public async Task MergeUpstreamAsync()
	{
		if (!ShowMergeUpstream || currentGitPath is null)
		{
			return;
		}

		string gitPath = currentGitPath;
		string upstreamName = Upstream?.UpstreamName ?? string.Empty;
		var result = await Task.Run(() => gitService.MergeUpstream(gitPath));
		switch (result)
		{
			case MergeUpstreamResult.FastForwarded:
				await RefreshAsync();
				StatusText = CoreLoc.Format("StatusUpstreamFastForwarded", upstreamName);
				break;

			case MergeUpstreamResult.Merged:
				await RefreshAsync();
				StatusText = CoreLoc.Format("StatusUpstreamMerged", upstreamName);
				break;

			case MergeUpstreamResult.UpToDate:
				// ボタンを出した後に他のツールが先に取り込みを済ませた場合。表示が古いままなので読み直して現状へ合わせる。
				await RefreshAsync();
				StatusText = CoreLoc.Format("StatusUpstreamUpToDate", upstreamName);
				break;

			case MergeUpstreamResult.WouldConflict:
				StatusText = CoreLoc.Format("StatusUpstreamWouldConflict", upstreamName);
				break;

			case MergeUpstreamResult.LocalChangesBlocked:
				StatusText = CoreLoc.Get("StatusUpstreamLocalChangesBlocked");
				break;

			case MergeUpstreamResult.IdentityMissing:
				StatusText = CoreLoc.Get("StatusCommitIdentityMissing");
				break;

			case MergeUpstreamResult.Conflicted:
				// マージ途中の状態が残っているため、読み直して現状を映したうえで知らせる。
				await RefreshAsync();
				StatusText = CoreLoc.Get("StatusUpstreamConflicted");
				break;

			default:
				StatusText = CoreLoc.Get("StatusUpstreamFailed");
				break;
		}
	}




	/// <summary>
	/// HEAD のコミットのメッセージと、今ステージ済みになっている変更の件数を読む。HEAD の修正(amend)を始める前に、直すべき元のメッセージと、amend が巻き込むことになる索引の中身を示すために用いる。git の読み取りはバックグラウンドスレッドで行い、UI を固めない。
	/// </summary>
	/// <returns>HEAD のコミットのメッセージ(読めなければ空)と、ステージ済みの変更の件数。リポジトリ外では空のメッセージと 0 件。</returns>
	public async Task<(string Message, int StagedCount)> LoadAmendSourceAsync()
	{
		if (currentGitPath is null)
		{
			return (string.Empty, 0);
		}

		var gitPath = currentGitPath;
		return await Task.Run(() =>
		{
			var message = gitService.GetHeadCommitMessage(gitPath) ?? string.Empty;
			var staged = gitService.GetWorkingTreeFileChanges(gitPath)
				.Where(group => group.Side == WorkingTreeSide.Staged)
				.Sum(group => group.Count);
			return (message, staged);
		});
	}










	/// <summary>
	/// 渡したコミットへタグやブランチなどの参照を付けられるかどうか。git 管理下のリポジトリを表示中で、かつ通常のコミットのときに true。スタッシュは実体こそコミットだが、退避した作業の一時的な置き場であり、名前を与えて残す対象ではないため除く。参照操作のメニューの表示可否に用いる。
	/// </summary>
	/// <param name="commit">判定するコミット。</param>
	/// <returns>参照を付けられるなら true。</returns>
	public bool CanAddRef(CommitInfo commit)
	{
		return currentGitPath is not null && !commit.IsStash;
	}









	/// <summary>
	/// 現在地リポジトリのタグ名をすべて読む。タグを付けるダイアログで、既に使われている名前を打ち込ませないために用いる。git の読み取りはバックグラウンドスレッドで行い、UI を固めない。リポジトリ外では空。
	/// </summary>
	/// <returns>リポジトリにあるすべてのタグ名。リポジトリ外では空。</returns>
	public async Task<IReadOnlyList<string>> LoadTagNamesAsync()
	{
		if (currentGitPath is null)
		{
			return [];
		}

		var gitPath = currentGitPath;
		return await Task.Run(() => gitService.GetTagNames(gitPath));
	}









	/// <summary>
	/// タグを付けられなかった理由を、利用者へ示す文にする。状態文にも、タグを付ける入口が失敗をその場で示すのにも、同じ文を使えるようにする。
	/// </summary>
	/// <param name="result">タグ作成の結果。<see cref="TagResult.Success"/> を渡してはならない。</param>
	/// <param name="name">付けようとしたタグ名。</param>
	/// <returns>失敗の理由を示す文。</returns>
	public static string DescribeTagCreationFailure(TagResult result, string name)
	{
		return result switch
		{
			TagResult.AlreadyExists => CoreLoc.Format("TagAlreadyExists", name),
			TagResult.InvalidName => CoreLoc.Format("TagInvalidName", name),
			TagResult.IdentityMissing => CoreLoc.Get("TagIdentityMissing"),
			_ => CoreLoc.Format("TagCreateFailed", name),
		};
	}









	/// <summary>
	/// 指定のコミットへタグを付ける。注釈を与えたときは注釈付きタグ、null のときは軽量タグとして作る。git の書き込みはバックグラウンドスレッドで行い、UI を固めない。成功したら現在地を読み直してコミットログの札へ映す。結果は状態文へ示すとともに呼び出し元へも返し、タグを付ける入口が失敗をその場で示せるようにする。
	/// </summary>
	/// <param name="commit">タグを付ける対象のコミット。</param>
	/// <param name="name">タグ名。</param>
	/// <param name="message">注釈付きタグの注釈。null のときは軽量タグとして作る。</param>
	/// <returns>タグ作成の結果の区分。</returns>
	public async Task<TagResult> CreateTagAsync(CommitInfo commit, string name, string? message)
	{
		if (!CanAddRef(commit) || currentGitPath is null)
		{
			return TagResult.Failed;
		}

		var gitPath = currentGitPath;
		var sha = commit.Sha;
		name = name.Trim();

		var result = await Task.Run(() => gitService.CreateTag(gitPath, sha, name, message));
		if (result == TagResult.Success)
		{
			// 付けたタグを札として映すため、コミットログを読み直す。状態文は読み直しがリポジトリの状態文で上書きするため、完了の知らせはその後に載せる。
			await RefreshAsync();
			StatusText = CoreLoc.Format("StatusTagCreated", name);
		}
		else
		{
			StatusText = DescribeTagCreationFailure(result, name);
		}

		return result;
	}









	/// <summary>
	/// 名前を指定してタグを削除する。git の書き込みはバックグラウンドスレッドで行い、UI を固めない。成功したら現在地を読み直して札を消す。失敗したときは理由を状態文へ示す。タグが指していたコミットには手を触れない。
	/// </summary>
	/// <param name="name">削除するタグ名。</param>
	public async Task DeleteTagAsync(string name)
	{
		if (currentGitPath is null)
		{
			return;
		}

		var gitPath = currentGitPath;

		var result = await Task.Run(() => gitService.DeleteTag(gitPath, name));
		switch (result)
		{
			case TagResult.Success:
				// 消したタグを札からも落とすため、コミットログを読み直す。状態文は読み直しがリポジトリの状態文で上書きするため、完了の知らせはその後に載せる。
				await RefreshAsync();
				StatusText = CoreLoc.Format("StatusTagDeleted", name);
				break;

			case TagResult.NotFound:
				StatusText = CoreLoc.Format("StatusTagNotFound", name);
				break;

			default:
				StatusText = CoreLoc.Format("StatusTagDeleteFailed", name);
				break;
		}
	}









	/// <summary>
	/// 現在地リポジトリのローカルブランチ名をすべて読む。ブランチを作るダイアログで、既に使われている名前を打ち込ませないために用いる。git の読み取りはバックグラウンドスレッドで行い、UI を固めない。リポジトリ外では空。
	/// </summary>
	/// <returns>リポジトリにあるすべてのローカルブランチ名。リポジトリ外では空。</returns>
	public async Task<IReadOnlyList<string>> LoadBranchNamesAsync()
	{
		if (currentGitPath is null)
		{
			return [];
		}

		var gitPath = currentGitPath;
		return await Task.Run(() => gitService.GetLocalBranchNames(gitPath));
	}









	/// <summary>
	/// ブランチを作れなかった理由を、利用者へ示す文にする。状態文にも、ブランチを作る入口が失敗をその場で示すのにも、同じ文を使えるようにする。
	/// </summary>
	/// <param name="result">ブランチ作成の結果。<see cref="BranchResult.Success"/> を渡してはならない。</param>
	/// <param name="name">作ろうとしたブランチ名。</param>
	/// <returns>失敗の理由を示す文。</returns>
	public static string DescribeBranchCreationFailure(BranchResult result, string name)
	{
		return result switch
		{
			BranchResult.AlreadyExists => CoreLoc.Format("BranchAlreadyExists", name),
			BranchResult.InvalidName => CoreLoc.Format("BranchInvalidName", name),
			_ => CoreLoc.Format("BranchCreateFailed", name),
		};
	}









	/// <summary>
	/// 指定のコミットを指すブランチを作る。作ったブランチへの切り替え(チェックアウト)は行わない。git の書き込みはバックグラウンドスレッドで行い、UI を固めない。成功したら現在地を読み直してコミットログの札へ映す。結果は状態文へ示すとともに呼び出し元へも返し、ブランチを作る入口が失敗をその場で示せるようにする。
	/// </summary>
	/// <param name="commit">ブランチが指す対象のコミット。</param>
	/// <param name="name">ブランチ名。</param>
	/// <returns>ブランチ作成の結果の区分。</returns>
	public async Task<BranchResult> CreateBranchAsync(CommitInfo commit, string name)
	{
		if (!CanAddRef(commit) || currentGitPath is null)
		{
			return BranchResult.Failed;
		}

		var gitPath = currentGitPath;
		var sha = commit.Sha;
		name = name.Trim();

		var result = await Task.Run(() => gitService.CreateBranch(gitPath, sha, name));
		if (result == BranchResult.Success)
		{
			// 作ったブランチを札として映すため、コミットログを読み直す。状態文は読み直しがリポジトリの状態文で上書きするため、完了の知らせはその後に載せる。
			await RefreshAsync();
			StatusText = CoreLoc.Format("StatusBranchCreated", name);
		}
		else
		{
			StatusText = DescribeBranchCreationFailure(result, name);
		}

		return result;
	}









	/// <summary>
	/// 名前を指定したローカルブランチへ切り替える(チェックアウトする)。未コミットの変更が切り替えで書き換わる位置にあるときは何も書き換えずに退き、その旨を状態文へ示す。git の書き込みはバックグラウンドスレッドで行い、UI を固めない。成功したら現在地を読み直して、HEAD の札や上流との進み遅れを切り替え後の姿へ合わせる。作業ツリーのファイルの変化は、現在地フォルダーの監視が拾って一覧へ映す。
	/// </summary>
	/// <param name="name">切り替え先のローカルブランチ名。</param>
	public async Task SwitchBranchAsync(string name)
	{
		if (currentGitPath is null)
		{
			return;
		}

		var gitPath = currentGitPath;

		var result = await Task.Run(() => gitService.CheckoutBranch(gitPath, name));
		switch (result)
		{
			case CheckoutResult.Success:
				// 切り替え後の HEAD を札へ映すため、コミットログを読み直す。状態文は読み直しがリポジトリの状態文で上書きするため、完了の知らせはその後に載せる。
				await RefreshAsync();
				StatusText = CoreLoc.Format("StatusBranchSwitched", name);
				break;

			case CheckoutResult.LocalChangesBlocked:
				StatusText = CoreLoc.Format("StatusBranchSwitchBlocked", name);
				break;

			case CheckoutResult.NotFound:
				StatusText = CoreLoc.Format("StatusBranchSwitchNotFound", name);
				break;

			default:
				StatusText = CoreLoc.Format("StatusBranchSwitchFailed", name);
				break;
		}
	}









	/// <summary>
	/// amend の切り替えに応じて、コミット欄の初期値と身元表示を整える。amend を入れた時点でまだ何も入力していなければ、直前のコミットのメッセージを引き継いで編集できるようにする。既に入力があるときや amend を外すときは、入力を壊さないため手を触れない。身元表示は amend かどうかで形が変わるため、切り替えのたびに組み立て直す。
	/// </summary>
	/// <param name="value">amend を入れたなら true。</param>
	partial void OnIsAmendChanged(bool value)
	{
		if (value && string.IsNullOrEmpty(CommitMessage) && currentGitPath is not null)
		{
			_ = PrefillAmendMessageAsync(currentGitPath);
		}

		UpdateCommitIdentityDisplay();
	}










	/// <summary>
	/// 直前のコミットのメッセージを読み込み、コミット欄へ引き継ぐ。git の読み取りはバックグラウンドスレッドで行い、UI を固めない。読み込みを待つ間に amend が外れたり文字が入ったりしていれば、その入力を尊重して上書きしない。
	/// </summary>
	/// <param name="gitPath">直前のコミットを読むリポジトリの .git ディレクトリのパス。</param>
	private async Task PrefillAmendMessageAsync(string gitPath)
	{
		var message = await Task.Run(() => gitService.GetHeadCommitMessage(gitPath));

		if (IsAmend && string.IsNullOrEmpty(CommitMessage) && !string.IsNullOrEmpty(message))
		{
			CommitMessage = message;
		}
	}




	/// <summary>
	/// 読み込んだ身元を控えて、コミット欄の身元表示を組み立て直す。リポジトリ外へ出たときは null を渡して控えを空にする。
	/// </summary>
	/// <param name="current">これからのコミットに使われる見込みの身元。未設定やリポジトリ外なら null。</param>
	/// <param name="headAuthor">HEAD のコミットの作者。コミットがまだ無いときやリポジトリ外なら null。</param>
	private void ApplyCommitIdentity(CommitIdentity? current, CommitIdentity? headAuthor)
	{
		commitIdentity = current;
		headAuthorIdentity = headAuthor;
		UpdateCommitIdentityDisplay();
	}




	/// <summary>
	/// コミット欄の身元表示を、控えている身元と amend の指定から組み立てる。通常のコミットでは作者・コミッターとも現在の署名になるため 1 人分だけを示す。amend では作者が元コミットのまま保たれるため、現在の署名と異なるときに限り作者とコミッターを並べて示す。リポジトリに居るのに署名を作れないときは未設定の警告へ切り替える。
	/// </summary>
	private void UpdateCommitIdentityDisplay()
	{
		if (!IsRepository)
		{
			CommitIdentityText = string.Empty;
			CommitIdentityMissing = false;
			return;
		}

		if (commitIdentity is null)
		{
			CommitIdentityText = string.Empty;
			CommitIdentityMissing = true;
			return;
		}

		CommitIdentityMissing = false;

		if (IsAmend && headAuthorIdentity is not null && headAuthorIdentity != commitIdentity)
		{
			CommitIdentityText = CoreLoc.Format("CommitIdentityAmend", headAuthorIdentity.Display, commitIdentity.Display);
		}
		else
		{
			CommitIdentityText = CoreLoc.Format("CommitIdentityAuthor", commitIdentity.Display);
		}
	}




	/// <summary>
	/// コミット群を、基準時刻からの経過に応じた期間グループへ束ねる。各コミットは属する期間へ振り分け、期間内では渡された並び(新しい順)を保つ。空の期間は含めず、グループは新しい期間から順に並べる。作者日時が前後して同じ期間が飛び飛びに現れても、その期間は1つのグループにまとめる。
	/// </summary>
	/// <param name="commits">束ねる対象のコミット。新しい順に並んでいることを前提とする。</param>
	/// <param name="now">経過を測る基準となる現在時刻。</param>
	/// <returns>期間ごとに束ねたグループ。空の期間は含まない。</returns>
	private static IReadOnlyList<CommitGroup> BuildCommitGroups(IReadOnlyList<CommitInfo> commits, DateTimeOffset now)
	{
		// 各期間の下限(この時刻以降ならその期間に入る)とラベルを、新しい方から順に並べる。末尾の「それ以前」は下限を持たない受け皿として、それより古いすべてを拾う。並びの添字はそのまま期間の順序としてグループへ持たせ、後から継ぎ足すコミットの合流先と挿し位置を定めるのに用いる。
		var buckets = new (DateTimeOffset From, string Label)[]
		{
			(now.AddHours(-3), CoreLoc.Get("DateGroupLast3Hours")),
			(now.AddDays(-1), CoreLoc.Get("DateGroupLast24Hours")),
			(now.AddDays(-3), CoreLoc.Get("DateGroupLast3Days")),
			(now.AddDays(-7), CoreLoc.Get("DateGroupLastWeek")),
			(now.AddDays(-14), CoreLoc.Get("DateGroupLast2Weeks")),
			(now.AddMonths(-1), CoreLoc.Get("DateGroupLastMonth")),
			(now.AddMonths(-6), CoreLoc.Get("DateGroupLast6Months")),
			(DateTimeOffset.MinValue, CoreLoc.Get("DateGroupOlder")),
		};

		var byIndex = new Dictionary<int, CommitGroup>();
		foreach (var commit in commits)
		{
			for (int index = 0; index < buckets.Length; index++)
			{
				if (commit.When >= buckets[index].From)
				{
					if (!byIndex.TryGetValue(index, out var group))
					{
						group = CommitGroup.ForPeriod(buckets[index].Label, index);
						byIndex[index] = group;
					}

					group.Add(commit);
					break;
				}
			}
		}

		// 空でない期間だけを、buckets の並び(新しい期間から古い期間へ)で取り出す。
		var result = new List<CommitGroup>();
		for (int index = 0; index < buckets.Length; index++)
		{
			if (byIndex.TryGetValue(index, out var group))
			{
				result.Add(group);
			}
		}

		return result;
	}




	/// <summary>
	/// 追加読み込みで継ぎ足したコミットを、期間ごとのグループへ振り分けて既存のグループへ合流させる。同じ期間のグループが既にあればそこへ加え、無ければ新しいグループを期間の並び(新しい期間から古い期間へ)を保つ位置へ挿す。既存のグループと項目には手を触れないため、表示中の選択とスクロール位置が保たれる。
	/// </summary>
	/// <param name="added">継ぎ足したコミット。新しい順に並んでいることを前提とする。</param>
	private void AppendCommitGroups(IReadOnlyList<CommitInfo> added)
	{
		foreach (var group in BuildCommitGroups(added, DateTimeOffset.Now))
		{
			if (FindPeriodGroup(group.PeriodIndex) is CommitGroup existing)
			{
				foreach (var commit in group)
				{
					existing.Add(commit);
				}

				continue;
			}

			AssignHeaderLanes(group);
			CommitGroups.Insert(PeriodInsertIndex(group.PeriodIndex), group);
		}
	}




	/// <summary>
	/// 表示中のグループから、指定した期間のものを探す。継ぎ足したコミットの合流先を引き当てるのに用いる。
	/// </summary>
	/// <param name="periodIndex">探す期間の並び順。</param>
	/// <returns>見つかった期間グループ。無ければ null。</returns>
	private CommitGroup? FindPeriodGroup(int periodIndex)
	{
		foreach (var group in CommitGroups)
		{
			if (group.Kind == CommitGroupKind.Period && group.PeriodIndex == periodIndex)
			{
				return group;
			}
		}

		return null;
	}




	/// <summary>
	/// 新しい期間グループを挿す位置を返す。期間の並び(新しい期間から古い期間へ)を保つよう、自分より古い期間のグループの直前へ挿し、そのようなグループが無ければ末尾の行より前へ置く。
	/// </summary>
	/// <param name="periodIndex">挿すグループの期間の並び順。</param>
	/// <returns><see cref="CommitGroups"/> の中の挿入位置。</returns>
	private int PeriodInsertIndex(int periodIndex)
	{
		for (int i = 0; i < CommitGroups.Count; i++)
		{
			var group = CommitGroups[i];
			if (group.IsFooter || (group.Kind == CommitGroupKind.Period && group.PeriodIndex > periodIndex))
			{
				return i;
			}
		}

		return CommitGroups.Count;
	}




	/// <summary>
	/// コミットログの末尾から、さらに古いコミットを 1 ページ分読み足す。読み込みの上限を広げたうえで現在地を読み直し、増えた分を一覧の末尾へ継ぎ足す。既に表示しているコミットの実体はそのまま残るため、選択もスクロール位置も保たれる。これより前にコミットが無いときや、読み込みの最中は何もしない。
	/// </summary>
	public async Task LoadMoreCommitsAsync()
	{
		if (!hasMoreCommits || loadingMoreCommits || currentGitPath is null)
		{
			return;
		}

		loadingMoreCommits = true;

		// 読み込みの間、末尾の行に進行中であることを示させる。
		if (FooterItem() is CommitLogFooter footer)
		{
			footer.IsLoading = true;
		}

		commitLimit += CommitPageSize;

		try
		{
			await RefreshAsync();
		}
		finally
		{
			loadingMoreCommits = false;

			// 読み直しが末尾の行を置き直せば、その行は初めから読み込み中ではない。読み直しを見送られて元の行が残っている場合に備え、進行中の印を下ろしておく。
			if (FooterItem() is CommitLogFooter current)
			{
				current.IsLoading = false;
			}
		}
	}




	/// <summary>
	/// リポジトリのフォルダーを表示しているときの状態文を、コミット件数に応じて更新する。まだ古いコミットが残っているときは、表示しているのが全体の一部であることが分かるようにする。
	/// </summary>
	/// <param name="location">表示中のフォルダーが属するリポジトリの位置。</param>
	private void UpdateRepositoryStatusText(RepositoryLocation location)
	{
		if (Commits.Count == 0)
		{
			StatusText = CoreLoc.Format("StatusRepoNoCommits", location.WorkingDirectory);
		}
		else if (hasMoreCommits)
		{
			StatusText = CoreLoc.Format("StatusRepoLatestShown", location.WorkingDirectory, Commits.Count);
		}
		else
		{
			StatusText = CoreLoc.Format("StatusRepoCommitCount", location.WorkingDirectory, Commits.Count);
		}
	}




	/// <summary>
	/// 現在地がリポジトリの根でないときの状態文を組む。上位に根があるなら、その名を添えてリポジトリの内側にいることを示し、なぜコミットログが出ないのかが読み取れるようにする。<see cref="PathSegments"/> の印を参照するため、パンくずを更新した後に呼ぶ。
	/// </summary>
	/// <param name="path">現在地のフォルダーのフルパス。</param>
	/// <returns>状態バーに表示する一文。</returns>
	private string BuildNonRepositoryStatusText(string path)
	{
		if (NearestRepositoryRootName() is string root)
		{
			return CoreLoc.Format("StatusInsideRepoNotRoot", path, root);
		}

		return CoreLoc.Format("StatusNotARepo", path);
	}




	/// <summary>
	/// 現在地がリポジトリの根でないときに、コミットログの末尾の行の位置へ出す案内文を組む。現在地はパンくずと状態バーが示しているため、パスは添えず理由だけを短く示す。<see cref="PathSegments"/> の印を参照するため、パンくずを更新した後に呼ぶ。
	/// </summary>
	/// <returns>末尾の行の位置に出す案内文。</returns>
	private string BuildNonRepositoryNoticeText()
	{
		if (NearestRepositoryRootName() is string root)
		{
			return CoreLoc.Format("FooterInsideRepoNotRoot", root);
		}

		return CoreLoc.Get("FooterNotARepo");
	}




	/// <summary>
	/// 現在地より上の階層で最も近いリポジトリの根の名前を探す。パンくずはルートから現在地までを順に並べ、末尾が現在地そのもののため、その一つ手前から末端側へ遡って探す。<see cref="PathSegments"/> の印を参照するため、パンくずを更新した後に呼ぶ。
	/// </summary>
	/// <returns>最も近い根のフォルダー名。上位に根が無ければ null。</returns>
	private string? NearestRepositoryRootName()
	{
		for (int i = PathSegments.Count - 2; i >= 0; i--)
		{
			if (PathSegments[i].IsRepositoryRoot)
			{
				return PathSegments[i].Name;
			}
		}

		return null;
	}




	/// <summary>
	/// タブ行のサブモジュール表示を、現在地リポジトリのサブモジュール文脈で更新する。文脈が無ければ表示を消す。文言には親リポジトリの名前を、ツールチップには親の所在と親リポジトリ内でのパスを載せ、どのリポジトリに従属しているのかをその場で読み取れるようにする。
	/// </summary>
	/// <param name="context">現在地リポジトリのサブモジュール文脈。サブモジュールでなければ null。</param>
	private void ApplySubmoduleBanner(SubmoduleContext? context)
	{
		if (context is null)
		{
			SubmoduleBannerText = string.Empty;
			SubmoduleBannerTooltip = string.Empty;
			return;
		}

		SubmoduleBannerText = CoreLoc.Format("SubmoduleBanner", context.ParentName);
		SubmoduleBannerTooltip = CoreLoc.Format("SubmoduleBannerTooltip", context.ParentRoot, context.PathInParent);
	}




	/// <summary>
	/// クライアント領域のビューを切り替える。リポジトリのフォルダーでは、選んだビューをそのリポジトリの記憶として覚えて永続化し、次に同じリポジトリへ戻ったとき(再起動後も)復元できるようにする。
	/// </summary>
	/// <param name="view">切り替え先のビュー。</param>
	public void SetActiveView(ClientView view)
	{
		ActiveView = view;

		if (IsRepository && currentRepositoryWorkingDirectory is not null)
		{
			viewByRepository[NormalizeKey(currentRepositoryWorkingDirectory)] = view;
			PersistView();
		}
	}




	/// <summary>
	/// サイドバーに表示するペインを切り替える。すでに表示中のペインが選ばれたときはサイドバーごと畳み、それ以外は選んだペインを出してサイドバーを開く。選んだペインはセッションの記憶として保存し、次に起動したとき同じペインを復元できるようにする。
	/// </summary>
	/// <param name="pane">切り替え先のペイン。</param>
	public void SetActiveSidebarPane(SidebarPane pane)
	{
		if (IsSidebarVisible && ActiveSidebarPane == pane)
		{
			SetSidebarVisible(false);
			return;
		}

		ActiveSidebarPane = pane;
		sessionStore.SaveWindowActivePane(windowSession.WindowId, pane);
		SetSidebarVisible(true);
	}




	/// <summary>
	/// サイドバーの表示・非表示を切り替える。Ctrl+B のショートカットから呼ばれる。
	/// </summary>
	public void ToggleSidebar()
	{
		SetSidebarVisible(!IsSidebarVisible);
	}




	/// <summary>
	/// サイドバーの表示・非表示を設定し、セッションの記憶として保存する。すでに同じ状態のときは何もしない。
	/// </summary>
	/// <param name="visible">表示するなら true、畳むなら false。</param>
	private void SetSidebarVisible(bool visible)
	{
		if (IsSidebarVisible == visible)
		{
			return;
		}

		IsSidebarVisible = visible;
		sessionStore.SaveWindowSidebarVisible(windowSession.WindowId, visible);
	}




	/// <summary>
	/// お気に入りペインの表示をツリーと一覧で切り替え、セッションの記憶として保存する。すでに同じ表示のときは何もしない。
	/// </summary>
	/// <param name="show">ツリー表示にするなら true、一覧表示にするなら false。</param>
	public void SetShowFavoritesTree(bool show)
	{
		if (ShowFavoritesTree == show)
		{
			return;
		}

		ShowFavoritesTree = show;
		sessionStore.SaveFavoritesTree(show);
	}




	/// <summary>
	/// 隠しファイル・隠しフォルダーの表示を切り替える。設定を <see cref="fileSystem"/> のフィルターへ伝え、セッションの記憶として保存したうえで、ディレクトリツリーとファイル一覧を現在の設定で読み直す。ツリーは読み込み済みのノードを整え直して展開状態を保ち、ファイル一覧は現在地を読み直して反映する。すでに同じ状態のときは何もしない。
	/// </summary>
	/// <param name="show">隠しファイルを表示するなら true、隠すなら false。</param>
	public void SetShowHiddenFiles(bool show)
	{
		if (ShowHiddenFiles == show)
		{
			return;
		}

		ShowHiddenFiles = show;
		fileSystem.IncludeHidden = show;
		sessionStore.SaveShowHiddenFiles(show);

		// ツリーは読み込み済みのノードを現在の設定で整え直し、展開状態を保ったまま隠しフォルダーの表示を反映する。
		foreach (var root in RootItems)
		{
			root.ReloadChildren();
		}

		// ノードの実体を組み替えても現在地への追従を保てるよう、選択のノード列を張り直す。現在地が隠しフォルダーを経由していて表示を切った場合は、たどれずに追従が外れる。
		SyncTreeSelection(CurrentPath);

		// サブフォルダーの検索の結果は、切り替える前の設定で列挙したものなので破棄する。サブフォルダーの検索を継続しているときは、新しい設定で検索し直す。
		ResetSubfolderSearch();
		if (IsFiltering)
		{
			ApplyFilter();
			if (subfolderSearchContinues)
			{
				_ = RunSubfolderSearchAsync(0);
			}
		}

		// ファイル一覧は現在地を読み直して隠しファイルの表示を反映する。
		_ = RefreshAsync();
	}




	/// <summary>
	/// サイドバーの幅(DIP)をセッションの記憶として保存し、次に起動したとき同じ幅を復元できるようにする。ドラッグでサイドバーの幅が変わったときにビュー側が呼ぶ。
	/// </summary>
	/// <param name="width">保存するサイドバーの幅(DIP)。</param>
	public void SaveSidebarWidth(double width)
	{
		SidebarWidth = width;
		sessionStore.SaveWindowSidebarWidth(windowSession.WindowId, width);
	}




	/// <summary>
	/// コミットログの変更ファイル一覧ペインの幅(DIP)をセッションの記憶として保存し、次に開いたとき(再起動をまたいでも)同じ幅を復元できるようにする。ドラッグでその幅が変わったときにビュー側が呼ぶ。
	/// </summary>
	/// <param name="width">保存する変更ファイル一覧ペインの幅(DIP)。</param>
	public void SaveChangesPanelWidth(double width)
	{
		ChangesPanelWidth = width;
		sessionStore.SaveWindowChangesPanelWidth(windowSession.WindowId, width);
	}




	/// <summary>
	/// 分割表示でコミットログのペインが占める割合をセッションの記憶として保存し、次に分割表示へ切り替えたとき(再起動をまたいでも)同じ配分を復元できるようにする。ドラッグで上下の配分が変わったときにビュー側が呼ぶ。幅ではなく割合で持つため、ウィンドウの高さが変わっても配分を保てる。
	/// </summary>
	/// <param name="ratio">保存する、上下の合計に対するコミットログのペインの割合(0〜1)。</param>
	public void SaveSplitLogRatio(double ratio)
	{
		SplitLogRatio = ratio;
		sessionStore.SaveWindowSplitLogRatio(windowSession.WindowId, ratio);
	}




	/// <summary>
	/// このウィンドウの現在のセッション状態(現在地とサイドバーまわりの設え)を写しとして組み立てる。新しいウィンドウを開くとき、開き元の設えを引き継がせるために使う。写しは未採番のままで、開かれた側のウィンドウが記録へ加えるときに採番される。
	/// </summary>
	/// <returns>現在のセッション状態の写し。</returns>
	public WindowSessionState CaptureWindowState()
	{
		return new WindowSessionState
		{
			LastPath = CurrentPath,
			ActivePane = ActiveSidebarPane,
			SidebarVisible = IsSidebarVisible,
			SidebarWidth = SidebarWidth,
			ChangesPanelWidth = ChangesPanelWidth,
			SplitLogRatio = SplitLogRatio,
		};
	}




	/// <summary>
	/// リポジトリごとの最後のビューの記憶をストアへ書き出す。
	/// </summary>
	private void PersistView()
	{
		viewStore.Save(viewByRepository);
	}




	/// <summary>
	/// リポジトリごとのビュー記憶に用いるキーへパスを正規化する。末尾の区切り記号の有無を揃える。大文字小文字の違いは辞書の比較子側で吸収する。
	/// </summary>
	/// <param name="path">正規化するフォルダーパス。</param>
	/// <returns>末尾の区切り記号を落としたパス。</returns>
	private static string NormalizeKey(string path)
	{
		return path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
	}




	/// <summary>
	/// 指定パスをルートから順に分解し、<see cref="PathSegments"/> を再構築する。各片にはその階層までのフルパスを持たせ、パンくずのクリックで遡れるようにする。移動時だけでなく読み直しの契機でも呼ばれ、リポジトリの根の印を最新の状態へ保つ。内容が一片も変わらないときは差し替えず、変化の無い読み直しでパンくずが組み直されるのを避ける。
	/// </summary>
	/// <param name="path">分解対象のフォルダーのフルパス。</param>
	private void UpdateSegments(string path)
	{
		var segments = BuildSegments(path);
		if (segments.Count == PathSegments.Count && segments.SequenceEqual(PathSegments))
		{
			return;
		}

		PathSegments.Clear();
		foreach (var segment in segments)
		{
			PathSegments.Add(segment);
		}
	}










	/// <summary>
	/// 指定フォルダーの表示名を返す。複数のウィンドウをタスクバーや Alt+Tab の一覧で見分けられるよう、ウィンドウのタイトルに用いる。ごみ箱ではごみ箱の表示名を、ドライブのルートでは "C:" のように区切り記号を除いた名前を返す。ウィンドウ構築の時点では ViewModel がまだ現在地を持たないため、起動先のパスから直接引けるよう静的メソッドにしている。
	/// </summary>
	/// <param name="path">表示名を求めるフォルダーのフルパス。null または空を渡してもよい。</param>
	/// <param name="recycleBinFolder">ごみ箱のパス判定と表示名の取得に用いるサービス。</param>
	/// <returns>フォルダーの表示名。パスが未指定なら空文字列。</returns>
	public static string GetFolderDisplayName(string? path, IRecycleBinFolder recycleBinFolder)
	{
		if (string.IsNullOrEmpty(path))
		{
			return string.Empty;
		}

		if (recycleBinFolder.IsRecycleBinPath(path))
		{
			return recycleBinFolder.DisplayName;
		}

		// ルート(ドライブ)では末尾の区切り記号を落とすと "C:" が残り、GetFileName はそれに対して空を返すため、残った文字列自体を表示名にする。
		var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		var name = Path.GetFileName(trimmed);
		return name.Length > 0 ? name : trimmed.Length > 0 ? trimmed : path;
	}




	/// <summary>
	/// パスをルート(ドライブ)から末端フォルダーまでの各階層へ分解する。各階層は表示名とその階層までのフルパスを持ち、あわせてそこが git リポジトリの根かどうかを調べて印を付ける。
	/// </summary>
	/// <param name="path">分解対象のフォルダーのフルパス。</param>
	/// <returns>ルートから末端までの順に並んだ各階層。パスを解釈できない場合は空。</returns>
	private IReadOnlyList<PathSegment> BuildSegments(string path)
	{
		var segments = new List<PathSegment>();

		// ごみ箱はフォルダーの階層に属さず、遡れる上位も持たない。パンくずはごみ箱そのものの一片だけにする。
		if (recycleBinFolder.IsRecycleBinPath(path))
		{
			segments.Add(new PathSegment(recycleBinFolder.DisplayName, path));
			return segments;
		}

		DirectoryInfo directory;
		try
		{
			directory = new DirectoryInfo(path);
		}
		catch (Exception ex) when (ex is ArgumentException or PathTooLongException)
		{
			return segments;
		}

		var stack = new Stack<DirectoryInfo>();
		for (DirectoryInfo? current = directory; current is not null; current = current.Parent)
		{
			stack.Push(current);
		}

		foreach (var item in stack)
		{
			// ルート(ドライブ)では Name が "C:\" のように区切り記号付きで返る。末尾の区切りだけ落として表示を整える。
			var display = item.Name.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			if (display.Length == 0)
			{
				display = item.Name;
			}

			segments.Add(new PathSegment(display, item.FullName, gitService.GetRootKind(item.FullName)));
		}

		return segments;
	}




	/// <summary>
	/// 指定パスをルートからたどってノード列を組み、<see cref="SelectedNodePath"/> に設定する。たどれない場合は null を設定する。
	/// </summary>
	/// <param name="path">ツリー上で現在地として展開・選択するフォルダーのフルパス。</param>
	private void SyncTreeSelection(string path)
	{
		SelectedNodePath = BuildNodePath(path);
	}




	/// <summary>
	/// ルート(ドライブ)から指定パスの末端までを順にたどり、各階層のノードを集めて返す。次の階層をたどるために各階層の子フォルダーを実体化するが、展開自体はツリー描画側に委ねるためここでは行わない。いずれかの階層がツリー上に見つからなければ null を返す。
	/// </summary>
	/// <param name="path">たどる対象のフォルダーのフルパス。</param>
	/// <returns>ルートから末端までの順に並んだノード列。たどれない場合は null。</returns>
	private IReadOnlyList<DirectoryNodeViewModel>? BuildNodePath(string path)
	{
		var chain = BuildSegments(path);
		if (chain.Count == 0)
		{
			return null;
		}

		var nodes = new List<DirectoryNodeViewModel>(chain.Count);
		IReadOnlyList<DirectoryNodeViewModel> level = RootItems;

		for (int i = 0; i < chain.Count; i++)
		{
			var node = FindChild(level, chain[i].FullPath);
			if (node is null)
			{
				return null;
			}

			nodes.Add(node);

			// 次の階層をたどれるよう子を実体化する。展開フラグは立てない。
			if (i < chain.Count - 1)
			{
				node.LoadChildren();
				level = node.Children;
			}
		}

		return nodes;
	}




	/// <summary>
	/// ノード群の中から、指定フルパスに一致する実体ノードを返す。展開用のプレースホルダーは対象外とする。見つからなければ null。
	/// </summary>
	/// <param name="nodes">探索対象のノード群。</param>
	/// <param name="fullPath">一致を判定するフルパス。</param>
	/// <returns>一致したノード。無ければ null。</returns>
	private static DirectoryNodeViewModel? FindChild(IReadOnlyList<DirectoryNodeViewModel> nodes, string fullPath)
	{
		foreach (var node in nodes)
		{
			if (!node.IsPlaceholder && PathsEqual(node.FullPath, fullPath))
			{
				return node;
			}
		}

		return null;
	}




	/// <summary>
	/// 2 つのフォルダーパスが同一の場所を指すかを返す。末尾の区切り記号の有無を無視し、大文字小文字も区別しない。
	/// </summary>
	/// <param name="a">比較するパス。</param>
	/// <param name="b">比較するパス。</param>
	/// <returns>同一の場所を指すなら true。</returns>
	private static bool PathsEqual(string a, string b)
	{
		return string.Equals(
			a.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
			b.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
			StringComparison.OrdinalIgnoreCase);
	}




	/// <summary>
	/// フォルダーパスから一覧に表示する名前を導く。末端のフォルダー名を用いるが、ドライブ直下(例: "C:\\")では末端名が空になるため、その場合はフルパスをそのまま表示名にする。
	/// </summary>
	/// <param name="path">表示名を導くフォルダーのフルパス。</param>
	/// <returns>一覧に表示する名前。</returns>
	private static string DisplayNameForPath(string path)
	{
		var name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
		return string.IsNullOrEmpty(name) ? path : name;
	}




	/// <summary>
	/// 現在地を指すパスから、履歴・お気に入り・足取りの一覧に見せる名前を導く。ごみ箱を指すパスはフォルダーの階層を表さず末端名を取り出せないため、シェルが与える表示名を用いる。
	/// </summary>
	/// <param name="path">表示名を導くパス。</param>
	/// <returns>一覧に表示する名前。</returns>
	private string DisplayNameFor(string path)
	{
		return recycleBinFolder.IsRecycleBinPath(path) ? recycleBinFolder.DisplayName : DisplayNameForPath(path);
	}




	/// <summary>
	/// 指定のパスがごみ箱を指すかどうかを返す。場所ペインの項目のように、現在地とは限らない相手へ働きかけるメニューの出し分けに用いる。
	/// </summary>
	/// <param name="path">判定するパス。</param>
	/// <returns>ごみ箱を指すなら true。</returns>
	public bool IsRecycleBinPath(string path)
	{
		return recycleBinFolder.IsRecycleBinPath(path);
	}




	/// <summary>
	/// 指定のパスを現在地として開けるかどうかを返す。実在するフォルダーのほか、ごみ箱を指すパスも開ける。移動そのものだけでなく、そのパスを開き先として渡せるかどうかの判定にも用いる。
	/// </summary>
	/// <param name="path">判定するパス。</param>
	/// <returns>開けるなら true。</returns>
	public bool CanNavigateTo(string path)
	{
		return recycleBinFolder.IsRecycleBinPath(path) || Directory.Exists(path);
	}










	/// <summary>
	/// 指定フォルダー直下の項目を列挙し、あわせてそのフォルダーが属するリポジトリを検出して、見つかればコミットログを取得する。バックグラウンドスレッドでの実行を想定した、UI に触れない純粋なデータ取得処理。
	/// </summary>
	/// <param name="path">現在地となるフォルダーのパス。</param>
	/// <returns>フォルダー直下の項目、リポジトリ検出の結果、現在の上限までのコミット、作業ツリーの変更の集計、HEAD の表示名、上流との進み・遅れ、サブモジュール文脈、これからのコミットに使われる見込みの身元と HEAD のコミットの作者。リポジトリを開けたときだけコミット以降の値を取り、それ以外(非管理・判定保留)ではコミットは空の一区切り、集計は <see cref="WorkingTreeStatus.Empty"/>、表示名以降は null。上流の値は上流を持たないブランチや detached HEAD でも null。文脈はサブモジュールでないリポジトリでも null。身元は user.name / user.email が未設定なら、HEAD の作者はコミットがまだ無ければ、リポジトリ内でも null。</returns>
	private (RepositoryProbe Probe, CommitPage Page, IReadOnlyList<FileSystemEntry> Entries, WorkingTreeStatus Status, string? HeadName, UpstreamStatus? Upstream, SubmoduleContext? Submodule, CommitIdentity? Identity, CommitIdentity? HeadAuthor) LoadFolder(string path)
	{
		var entries = fileSystem.GetEntries(path);

		var probe = gitService.Discover(path);
		if (probe.Location is not RepositoryLocation location)
		{
			// 非管理か、あるいは判定保留。いずれもコミットと集計は取れない。区分と項目一覧だけ返す。
			return (probe, CommitPage.Empty, entries, WorkingTreeStatus.Empty, null, null, null, null, null);
		}

		var identity = gitService.GetCommitIdentity(location.GitPath);
		return (probe, gitService.GetCommits(location.GitPath, commitLimit), entries, gitService.GetWorkingTreeStatus(location.GitPath), gitService.GetHeadName(location.GitPath), gitService.GetUpstreamStatus(location.GitPath), gitService.GetSubmoduleContext(location.WorkingDirectory), identity.Current, identity.HeadAuthor);
	}




	/// <summary>
	/// 監視サービスの購読を解く。ごみ箱の監視はアプリ全体で 1 つを共有するため、解かずに捨てるとこの ViewModel が解放されないまま通知を受け続け、既に無い現在地を読み直しに行く。
	/// </summary>
	public void Dispose()
	{
		folderWatcher.Changed -= OnWatchedChanged;
		recycleBinFolder.Changed -= OnWatchedChanged;
	}
}
