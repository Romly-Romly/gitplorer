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
	/// The main application window. Use <c>App.Window</c> from any class that needs
	/// the window reference (for dialogs, pickers, interop, etc.).
	/// </summary>
	public static Window Window { get; private set; } = null!;

	/// <summary>
	/// The UI thread dispatcher. Use <c>App.DispatcherQueue</c> to marshal calls
	/// to the UI thread. Fully qualified to avoid CS0104 ambiguity with
	/// <see cref="Windows.System.DispatcherQueue"/>.
	/// </summary>
	public static Microsoft.UI.Dispatching.DispatcherQueue DispatcherQueue { get; private set; } = null!;

	/// <summary>
	/// The native window handle (HWND). Use for file pickers,
	/// <c>DataTransferManager</c>, and any WinRT interop that requires
	/// <c>InitializeWithWindow</c>.
	/// </summary>
	public static nint WindowHandle =>
		WinRT.Interop.WindowNative.GetWindowHandle(Window);

	/// <summary>
	/// アプリケーション全体で共有する DI コンテナ。Core 層のサービスと ViewModel を解決する。
	/// </summary>
	public static IServiceProvider Services { get; private set; } = null!;

	/// <summary>
	/// コマンドライン引数から読み取った起動時の指示。<see cref="OnLaunched"/> で読み取り、ページの初期化が最初に表示するフォルダーとビューを決めるときに参照する。
	/// </summary>
	public static StartupOptions StartupOptions { get; private set; } = new();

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
		// WinUI 3 のデスクトップアプリでは OnLaunched の引数からコマンドライン引数を取り出せないため、プロセスの引数を直接読む。先頭の要素は実行ファイル自身のパスのため除いて渡す。
		StartupOptions = StartupOptions.Parse(Environment.GetCommandLineArgs().Skip(1).ToArray());

		// 保存済みの表示言語を、ウィンドウの生成より前に適用する。x:Uid は UI の読み込み時に解決されるため、ここで当てないと初回表示が目的の言語にならない。
		ApplyLanguageOverride(Services.GetRequiredService<AppearanceViewModel>().Language);

		Window = new MainWindow();
		DispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
		Window.Activate();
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
