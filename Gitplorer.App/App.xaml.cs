// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Globalization;
using Gitplorer.Core.DependencyInjection;
using Gitplorer.Core.Services;
using Gitplorer.Core.ViewModels;
using Gitplorer_App.Services;
using Gitplorer_App.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace Gitplorer_App;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
	/// <summary>
	/// 現在開いているウィンドウ。開いた順に並ぶ。ウィンドウは自らの生成時と閉じる時にここへ出入りし、プロセスの終わり(最後のウィンドウが閉じるとき)の見極めと、前面のウィンドウが閉じたときの引き継ぎ先の選定に用いる。
	/// </summary>
	private static readonly List<MainWindow> windows = new();

	/// <summary>
	/// 最後に前面へ来たウィンドウ。ユーザーの操作は前面のウィンドウから始まるため、操作の主体となるウィンドウを要する処理(シェルが出すダイアログの親、設定画面の開き先)はここを参照する。まだウィンドウが無い、またはすべて閉じた後は null。
	/// </summary>
	public static MainWindow? ActiveWindow { get; private set; }

	/// <summary>
	/// アプリの終了(全ウィンドウを閉じる)が進行中かどうか。各ウィンドウは閉じる際にこれを見て、自分のセッションの記録を残すか外すかを決める。
	/// </summary>
	internal static bool IsExiting { get; private set; }

	/// <summary>
	/// The UI thread dispatcher. Use <c>App.DispatcherQueue</c> to marshal calls
	/// to the UI thread. Fully qualified to avoid CS0104 ambiguity with
	/// <see cref="Windows.System.DispatcherQueue"/>.
	/// 全ウィンドウは同一の UI スレッド上で動くため、ウィンドウが増えてもこの 1 つで足りる。
	/// </summary>
	public static Microsoft.UI.Dispatching.DispatcherQueue DispatcherQueue { get; private set; } = null!;

	/// <summary>
	/// 操作の主体となるウィンドウのネイティブハンドル(HWND)。ファイルピッカーやシェルが出すダイアログを、操作を始めたウィンドウへ結び付けるために用いる。ウィンドウが無いときは所有者なしを表す 0 を返す。
	/// </summary>
	public static nint WindowHandle =>
		ActiveWindow is MainWindow window ? WinRT.Interop.WindowNative.GetWindowHandle(window) : 0;

	/// <summary>
	/// アプリケーション全体で共有する DI コンテナ。Core 層のサービスと ViewModel を解決する。
	/// </summary>
	public static IServiceProvider Services { get; private set; } = null!;

	/// <summary>
	/// Initializes the singleton application object.
	/// </summary>
	public App()
	{
		InitializeComponent();
		Services = ConfigureServices();
	}










	/// <summary>
	/// DI コンテナを構築し、Core 層のサービスと ViewModel を登録する。
	/// </summary>
	private static IServiceProvider ConfigureServices()
	{
		ServiceCollection services = new();

		// お気に入りストアは OS 依存の保存先を扱うためガワ側で実装し、Core のインターフェースへ紐付ける。
		services.AddSingleton<IFavoritesStore, FavoritesStore>();

		// セッションストアも OS 依存の保存先を扱うためガワ側で実装し、Core のインターフェースへ紐付ける。
		services.AddSingleton<ISessionStore, SessionStore>();

		// 履歴ストアも OS 依存の保存先を扱うためガワ側で実装し、Core のインターフェースへ紐付ける。
		services.AddSingleton<IHistoryStore, HistoryStore>();

		// 並び順ストアも OS 依存の保存先を扱うためガワ側で実装し、Core のインターフェースへ紐付ける。
		services.AddSingleton<ISortStore, SortStore>();

		// ファイル一覧の表示モードストアも OS 依存の保存先を扱うためガワ側で実装し、Core のインターフェースへ紐付ける。
		services.AddSingleton<IFileViewStore, FileViewStore>();

		// ビュー(コミットログ/ファイル)ストアも OS 依存の保存先を扱うためガワ側で実装し、Core のインターフェースへ紐付ける。
		services.AddSingleton<IClientViewStore, ClientViewStore>();

		// UI スレッドへのマーシャリングは UI 框架依存のためガワ側で実装し、Core のインターフェースへ紐付ける。
		services.AddSingleton<IUiDispatcher, UiDispatcher>();

		// ファイルアイコンは OS のシェルから引くためガワ側で実装し、Core のインターフェースへ紐付ける。
		services.AddSingleton<IFileIconProvider, ShellFileIconProvider>();

		// ファイルの種類の表示名も OS のシェルから引くためガワ側で実装し、Core のインターフェースへ紐付ける。
		services.AddSingleton<IFileTypeNameProvider, ShellFileTypeNameProvider>();

		// ごみ箱は OS の仕組みのためガワ側で実装し、Core のインターフェースへ紐付ける。項目を送り込む側と、ごみ箱そのものを開いて中身を扱う側で分ける。
		services.AddSingleton<IRecycleBin, ShellRecycleBin>();
		services.AddSingleton<IRecycleBinFolder, ShellRecycleBinFolder>();

		services.AddSingleton<IClipboardService, ShellClipboard>();

		// 外部アプリの探索と起動はシェル依存のためガワ側で実装し、Core のインターフェースへ紐付ける。
		services.AddSingleton<IExternalAppLauncher, WindowsExternalAppLauncher>();

		// OS があらかじめ用意しているフォルダーの顔ぶれと在り処も OS 依存のためガワ側で実装し、Core のインターフェースへ紐付ける。
		services.AddSingleton<IPlacesProvider, WindowsPlacesProvider>();

		// 引いたアイコンを UI 框架のビットマップとして貯める場。ガワ側だけの都合のため Core には出さない。
		services.AddSingleton<FileIconCache>();

		// 引いた縮小画像を UI 框架のビットマップとして貯める場。こちらもガワ側だけの都合のため Core には出さない。
		services.AddSingleton<FileThumbnailCache>();

		// ファイルを開く既定のアプリを引く場。シェルの関連付けを辿るためガワ側だけに置く。
		services.AddSingleton<DefaultAppCache>();

		// 外観設定(テーマ・表示言語)の保存先と、それを束ねる ViewModel。テーマは UI 框架依存の型を扱うためガワ側だけに置く。設定画面とウィンドウが同じ実体を見るよう単一に保つ。
		services.AddSingleton<AppearanceStore>();
		services.AddSingleton<AppearanceViewModel>();

		// 一覧の列の表示・非表示の保存先。列の表示は View だけの都合のためガワ側だけに置き、Core には出さない。
		services.AddSingleton<ColumnVisibilityStore>();

		services.AddGitplorerCore();
		return services.BuildServiceProvider();
	}










	/// <summary>
	/// Invoked when the application is launched.
	/// </summary>
	/// <param name="args">Details about the launch request and process.</param>
	protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
	{
		// WinUI 3 のデスクトップアプリでは OnLaunched の引数からコマンドライン引数を取り出せないため、プロセスの引数を直接読む。先頭の要素は実行ファイル自身のパスのため除いて渡す。この指示を受け取るのは最初のウィンドウだけで、以降に開くウィンドウはそれぞれ自分の指示を持つ。
		StartupOptions startupOptions = StartupOptions.Parse(Environment.GetCommandLineArgs().Skip(1).ToArray());

		// 保存済みの表示言語を、ウィンドウの生成より前に適用する。x:Uid は UI の読み込み時に解決されるため、ここで当てないと初回表示が目的の言語にならない。
		ApplyLanguageOverride(Services.GetRequiredService<AppearanceViewModel>().Language);

		DispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

		// 過去のセッションが消し損ねた差分用の一時ファイルを一掃する。比較アプリに掴まれている可能性が最も低いのが起動時のため、この時点で行う。置き場はプロセスごとに 1 つでウィンドウの枚数とは関わらないため、ウィンドウを作る前にプロセスの支度として一度だけ走らせる。UI の立ち上がりを待たせないようバックグラウンドで行う。
		var diffTempStore = Services.GetRequiredService<DiffTempStore>();
		_ = Task.Run(diffTempStore.SweepStale);

		var sessionStore = Services.GetRequiredService<ISessionStore>();
		IReadOnlyList<WindowSessionState> recorded = sessionStore.LoadWindows();

		// フォルダーを指されて起動したときは、そのフォルダーの 1 枚だけを開く。前回のセッションの記録は引き継がずに作り直すが、サイドバーまわりの設えだけは記録の先頭のウィンドウから引き継ぎ、素の起動と設えが食い違わないようにする。
		if (startupOptions.TargetPath is not null)
		{
			WindowSessionState? seed = recorded.Count > 0 ? recorded[0] : null;

			if (seed is not null)
			{
				seed.Id = 0;
				seed.LastPath = startupOptions.TargetPath;
			}

			sessionStore.ClearWindows();
			new MainWindow(new StartupOptions { TargetPath = startupOptions.TargetPath, View = startupOptions.View, SidebarVisible = startupOptions.SidebarVisible, SessionState = seed }, null).Activate();
			return;
		}

		// 記録がまだ無ければ、既定の設えの 1 枚で開く。
		if (recorded.Count == 0)
		{
			new MainWindow(startupOptions, null).Activate();
			return;
		}

		// 記録されているウィンドウをすべて開き直す。各ウィンドウは自分のスロットを引き継ぎ、配置も自分の番号のぶんを読み戻す。コマンドラインのビュー・サイドバーの一度きりの指定は、どのウィンドウにも同じに適用する。
		foreach (WindowSessionState state in recorded)
		{
			new MainWindow(new StartupOptions { TargetPath = state.LastPath, View = startupOptions.View, SidebarVisible = startupOptions.SidebarVisible, SessionState = state }, null).Activate();
		}
	}




	/// <summary>
	/// 生成されたウィンドウを一覧へ加える。ウィンドウ自身がコンストラクターから呼ぶ。
	/// </summary>
	/// <param name="window">加えるウィンドウ。</param>
	internal static void RegisterWindow(MainWindow window)
	{
		windows.Add(window);
	}




	/// <summary>
	/// 閉じられたウィンドウを一覧から外す。ウィンドウ自身が閉じる際に呼ぶ。前面だったウィンドウが閉じた場合、操作の主体は残るウィンドウのうち最後に加わったものへ移す。
	/// </summary>
	/// <param name="window">外すウィンドウ。</param>
	/// <returns>これが最後のウィンドウで、外した結果ひとつも残らなくなったなら true。</returns>
	internal static bool UnregisterWindow(MainWindow window)
	{
		windows.Remove(window);

		if (ActiveWindow == window)
		{
			ActiveWindow = windows.Count > 0 ? windows[^1] : null;
		}

		return windows.Count == 0;
	}




	/// <summary>
	/// 前面へ来たウィンドウを操作の主体として控える。ウィンドウ自身が前面化を受けて呼ぶ。
	/// </summary>
	/// <param name="window">前面へ来たウィンドウ。</param>
	internal static void SetActiveWindow(MainWindow window)
	{
		ActiveWindow = window;
	}




	/// <summary>
	/// 開いているすべてのウィンドウを閉じてアプリを終了する。ウィンドウごとの後始末(配置の保存・スコープの破棄)は各ウィンドウ自身の閉じる処理が行い、最後の 1 枚が閉じるところでプロセス全体の後始末も済む。この経路を通った終了は全ウィンドウのセッションの記録が残り、次回起動時にすべて開き直される。
	/// </summary>
	internal static void ExitApplication()
	{
		IsExiting = true;

		// 閉じるたびにウィンドウ自身が一覧から抜けていくため、複製の上を回る。
		foreach (MainWindow window in windows.ToArray())
		{
			window.Close();
		}
	}




	/// <summary>
	/// 開いているすべてのウィンドウの配置を、それぞれの番号のスロットへ保存する。ウィンドウの閉じる処理を経ずにプロセスを終える再起動の経路で、閉じる処理が担うはずだった配置の保存をまとめて行う。
	/// </summary>
	internal static void SaveAllWindowPlacements()
	{
		foreach (MainWindow window in windows)
		{
			window.SaveWindowPlacement();
		}
	}




	/// <summary>
	/// 保存済みの表示言語をアプリへ適用する。非パッケージアプリでは WinRT 版ではなく WinAppSDK 版の <c>ApplicationLanguages</c> を使う。XAML の resw(MRT) に加え、Core 層の resx が引く <see cref="CultureInfo.CurrentUICulture"/> も同じ言語へ合わせ、画面の中で言語が食い違わないようにする。
	/// </summary>
	/// <param name="language">表示言語。"ja" / "en" はその言語へ固定し、"system" は空文字を渡して OS の表示言語に従う。</param>
	private static void ApplyLanguageOverride(string language)
	{
		string primaryLanguage = language switch
		{
			"ja" => "ja",
			"en" => "en",
			_ => "",
		};

		try
		{
			Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = primaryLanguage;
		}
		catch
		{
			// 言語の上書きに失敗しても、OS の既定言語のまま起動を続ける。
		}

		// OS の表示言語に従うときは UI カルチャも OS 既定のままでよいため、固定する言語があるときだけ上書きする。
		if (primaryLanguage.Length > 0)
		{
			try
			{
				var culture = new CultureInfo(primaryLanguage);
				CultureInfo.DefaultThreadCurrentUICulture = culture;
				CultureInfo.CurrentUICulture = culture;
			}
			catch (CultureNotFoundException)
			{
				// カルチャ名が解決できなくても、OS の既定言語のまま起動を続ける。
			}
		}
	}
}
