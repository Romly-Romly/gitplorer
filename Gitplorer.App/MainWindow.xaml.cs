// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Services;
using Gitplorer.Core.ViewModels;
using Gitplorer_App.Helpers;
using Gitplorer_App.Services;
using Gitplorer_App.ViewModels;
using Gitplorer_App.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using Romly.WinUI.Common.Windowing;

namespace Gitplorer_App;

/// <summary>
/// アプリのウィンドウ。本体ページ(MainPage)と、その上に重ねる設定画面を載せる。UI と操作の中身はここではなく MainPage.xaml / MainPage.xaml.cs へ置く。
/// ウィンドウは何枚でも開ける。現在地・履歴・フォルダー監視といったウィンドウごとに独立する物は、ウィンドウ 1 枚につき 1 つ作るサービススコープから解決し、閉じる際にそのスコープごと破棄する。テーマ・お気に入り・各種キャッシュはアプリ全体で 1 つを共有し、どのウィンドウの変更も他のウィンドウへ即座に届く。
/// </summary>
public sealed partial class MainWindow : Window
{
	/// <summary>
	/// 新しいウィンドウを開く位置を、開き元のウィンドウからずらす量(DIP)。真上に重ねると開いたことが判らないため、タイトルバーの高さに近い分だけ右下へ送る。
	/// </summary>
	private const int CascadeOffsetDip = 28;

	/// <summary>
	/// このウィンドウ専用のサービススコープ。ウィンドウごとに独立する ViewModel と監視をここから解決し、ウィンドウを閉じる際にまとめて破棄する。
	/// </summary>
	private readonly IServiceScope scope;

	/// <summary>
	/// ページと共有するルート ViewModel。ウィンドウの前面復帰時に現在地を読み直すために保持する。
	/// </summary>
	private readonly ShellViewModel viewModel;

	/// <summary>
	/// アプリの外観設定(テーマ・表示言語)。設定画面の選択が束縛し、テーマの変更を受けてルート要素へ即時適用する。
	/// </summary>
	private readonly AppearanceViewModel appearance;

	/// <summary>
	/// ウィンドウ位置・サイズの永続化先。閉じる際に現在の配置を自分の番号のスロットへ書き出し、開く際に読み戻す。
	/// </summary>
	private readonly WindowPlacementStore placementStore = new();

	/// <summary>
	/// アプリ全体のセッションストア。個別に閉じるときに自分のスロットを記録から外すために使う。スロットへの通常の読み書きは ViewModel が行う。
	/// </summary>
	private readonly ISessionStore sessionStore;

	/// <summary>
	/// このウィンドウのセッション上の番号。セッションストアのスロットとウィンドウ配置の保存先を指す。
	/// </summary>
	private readonly int windowId;

	/// <summary>
	/// 外部の比較アプリへ渡した一時ファイルの置き場。起動時に過去セッションの残骸を一掃し、終了時に自分の分をベストエフォートで片付ける。
	/// </summary>
	private readonly DiffTempStore diffTempStore;

	/// <summary>
	/// ウィンドウを組み立てる。
	/// </summary>
	/// <param name="options">このウィンドウが最初に表示するフォルダーとビュー、引き継ぐセッション状態の指示。</param>
	/// <param name="openAt">開き位置の指定。既存のウィンドウから開かれた場合はその配置をずらしたものを渡す。null なら自分の番号で保存済みの配置で開く。</param>
	public MainWindow(StartupOptions options, WindowPlacement? openAt)
	{
		InitializeComponent();

		App.RegisterWindow(this);

		scope = App.Services.CreateScope();

		// このウィンドウのセッション上のスロットを確定する。セッション復元では記録済みの状態(採番済み)をそのまま引き継ぎ、新しく開くウィンドウはここで採番して記録へ加わる。スコープ内の ViewModel が自分のスロットを読み書きできるよう、解決より先に番号と状態を届けておく。
		sessionStore = App.Services.GetRequiredService<ISessionStore>();
		WindowSessionState sessionState = options.SessionState ?? new WindowSessionState();
		windowId = sessionState.Id > 0 ? sessionState.Id : sessionStore.AddWindow(sessionState);
		scope.ServiceProvider.GetRequiredService<WindowSessionContext>().Initialize(windowId, sessionState);

		// タスクバーのボタンはウィンドウが表示された時点のタイトルで幅が測られ、Windows 11 ではその後タイトルが長くなっても幅が広がらない。最初のフォルダーへの移動を待たずに、起動先のフォルダー名を含めたタイトルをここで設定し、ボタンの幅を最初から確保する。
		Title = ComposeWindowTitle(ShellViewModel.GetFolderDisplayName(options.TargetPath ?? sessionState.LastPath, App.Services.GetRequiredService<IRecycleBinFolder>()));

		ExtendsContentIntoTitleBar = true;
		SetTitleBar(AppTitleBar);

		// 非パッケージアプリでは ms-appx の資産 URI が解決できないため、出力フォルダ内の .ico を絶対パスで指定する。
		AppWindow.SetIcon(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));

		// ExtendsContentIntoTitleBar 下ではキャプションボタン(最小化・最大化・閉じる)のグリフがルート要素のテーマに追従せず、ライトテーマで白いまま埋もれてしまう。共通ライブラリのヘルパーで実効テーマの変化を購読し、前景色を追従させる。
		TitleBarCaptionColors.FollowContentTheme(this);

		// 保存済み(無ければシステム設定)のテーマをルート要素へ適用し、以後の選択変更も購読して即時反映する。表示前に当てるためちらつかない。
		appearance = App.Services.GetRequiredService<AppearanceViewModel>();
		ApplyTheme();
		appearance.ThemeChanged += OnAppearanceThemeChanged;

		// 表示言語の選択が変わったら再起動を促す。読み込み済みの UI は言語を動的に差し替えられず、反映には起動し直しが要る。
		appearance.LanguageChanged += OnAppearanceLanguageChanged;

		// 開き位置の指定があればそれに従い、無ければ自分の番号で保存済みの配置を使う。いずれも表示前に当ててちらつきを避ける。どちらも無ければ既定サイズのまま開く。
		WindowPlacement? placement = openAt ?? placementStore.Load(windowId);
		if (placement is not null)
		{
			WindowPlacementService.Apply(AppWindow, placement);
		}

		// 閉じる際の後始末は、ウィンドウがまだ生存している Closing で捕捉する。
		AppWindow.Closing += OnAppWindowClosing;

		viewModel = scope.ServiceProvider.GetRequiredService<ShellViewModel>();
		diffTempStore = App.Services.GetRequiredService<DiffTempStore>();

		// 複数のウィンドウをタスクバーや Alt+Tab の一覧で見分けられるよう、表示中のフォルダー名をウィンドウのタイトルへ反映する。本体ページが最初の現在地を設定するより先に購読しておく。
		viewModel.PropertyChanged += OnViewModelPropertyChanged;

		// ファイル監視の取りこぼしに対する保険。ターミナルで git を操作して戻ってきた場合など、前面へ復帰したときに現在地を読み直す。
		Activated += OnActivated;

		// 設定を開く Ctrl+, の登録は読み込み後まで遅らせる。初回レイアウト前に KeyboardAccelerators へ加えると異常終了するため。
		RootGrid.Loaded += OnRootGridLoaded;

		// 本体ページはこのウィンドウのスコープから解決した ViewModel を束ねるため、型を指すナビゲートではなく、スコープと自分自身を渡して直に組み立てる。
		RootHost.Children.Add(new MainPage(scope.ServiceProvider, this, options));

		// 設定オーバーレイ用の Frame を透明な土台ページへ無遷移で移し、閉じる(GoBack)操作の到達先を用意する。土台の間は当たり判定を切って本体へ操作を通す。
		SettingsFrame.Navigate(typeof(BackdropPage));
		SettingsFrame.IsHitTestVisible = false;
	}




	/// <summary>
	/// 読み込みが済んでから、設定を開く Ctrl+, をルートのレイアウトへ登録する。コンマ(VK_OEM_COMMA = 0xBC)には名前付きの <see cref="Windows.System.VirtualKey"/> が無いため値で指定する。
	/// </summary>
	private void OnRootGridLoaded(object sender, RoutedEventArgs e)
	{
		RootGrid.Loaded -= OnRootGridLoaded;

		var accelerator = new KeyboardAccelerator
		{
			Modifiers = Windows.System.VirtualKeyModifiers.Control,
			Key = (Windows.System.VirtualKey)0xBC,
		};
		accelerator.Invoked += OnOpenSettingsAccelerator;
		RootGrid.KeyboardAccelerators.Add(accelerator);
	}




	/// <summary>
	/// Ctrl+, の割り当て。設定画面を開く。テキスト入力中でも開けるよう、フォーカスに依らず受け取る。
	/// </summary>
	private void OnOpenSettingsAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
	{
		args.Handled = true;
		OpenSettings();
	}




	/// <summary>
	/// 現在地の移動に追随して、ウィンドウのタイトル(タスクバーや Alt+Tab の一覧に出る名前)を「フォルダー名 - Gitplorer」へ更新する。ウィンドウ内のタイトルバーの見出し(AppTitleBar)はアプリ名のままにし、こちらは変えない。
	/// </summary>
	private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ShellViewModel.CurrentFolderName))
		{
			Title = ComposeWindowTitle(viewModel.CurrentFolderName);
		}
	}




	/// <summary>
	/// ウィンドウのタイトル(タスクバーや Alt+Tab の一覧に出る名前)を「フォルダー名 - Gitplorer」の形へ組み立てる。フォルダー名が空ならアプリ名だけにする。
	/// </summary>
	/// <param name="folderName">表示中のフォルダーの表示名。未確定なら空文字列。</param>
	/// <returns>ウィンドウのタイトルに用いる文字列。</returns>
	private static string ComposeWindowTitle(string folderName)
	{
		return folderName.Length > 0 ? $"{folderName} - Gitplorer" : "Gitplorer";
	}




	/// <summary>
	/// 本体の上へ設定画面を全般の分類で重ねて表示する。ツールバーの歯車ボタンと Ctrl+, から呼ばれる。
	/// </summary>
	public void OpenSettings()
	{
		OpenSettings(SettingsView.GeneralPage);
	}




	/// <summary>
	/// 本体の上へ設定画面を重ねて表示し、指定した分類を開く。タイトルバーの見出しを「設定」へ差し替え、左に戻るボタンを出す。設定面は透明でウィンドウの Mica を透かすため、本体(RootHost)は畳んで背後に出ないようにする。
	/// </summary>
	/// <param name="pageTag">開く分類の識別子。<see cref="SettingsView.GeneralPage"/> または <see cref="SettingsView.AboutPage"/>。</param>
	public void OpenSettings(string pageTag)
	{
		// 既に設定を表示中なら開き直さず、分類の切り替えだけを行う。土台から設定への一回ぶんだけ進め、戻り先を一段に保つ。
		if (SettingsFrame.CanGoBack)
		{
			if ((SettingsFrame.Content as SettingsHostPage)?.Content is SettingsView current)
			{
				current.SelectPage(pageTag);
			}

			return;
		}

		// XAML 要素はナビゲーションの引数で WinRT 境界を越えられないため、引数では渡さずナビゲート後に宿主ページへ差し込む。設定 UI は閉じる際に破棄されるため、開くたびに作る。
		var settings = new SettingsView(appearance, pageTag);

		SettingsFrame.IsHitTestVisible = true;
		SettingsFrame.Navigate(typeof(SettingsHostPage), null, new EntranceNavigationTransitionInfo());
		(SettingsFrame.Content as SettingsHostPage)?.SetContent(settings);

		RootHost.Visibility = Visibility.Collapsed;

		AppTitleBar.Title = Loc.Get("SettingsTitle");
		AppTitleBar.IsBackButtonVisible = true;
	}




	/// <summary>
	/// 設定画面を閉じ、本体表示へ戻す。GoBack で設定面が遷移の逆再生で退き、背後の本体が現れる。既に本体表示なら何もしない。
	/// </summary>
	public void CloseSettings()
	{
		if (!SettingsFrame.CanGoBack)
		{
			return;
		}

		// 本体を先に表示へ戻し、設定面が退場アニメーションで退く間に背後から現れるようにする。
		RootHost.Visibility = Visibility.Visible;

		SettingsFrame.GoBack();

		// 設定面が退く間も本体を操作できるよう、当たり判定を本体側へ戻す。
		SettingsFrame.IsHitTestVisible = false;

		AppTitleBar.Title = "Gitplorer";
		AppTitleBar.IsBackButtonVisible = false;
	}




	/// <summary>
	/// タイトルバー左の戻るボタンで本体表示へ戻す。
	/// </summary>
	private void OnTitleBarBackRequested(TitleBar sender, object args)
	{
		CloseSettings();
	}




	/// <summary>
	/// タイトルバー左端のハンバーガーボタンで、タイトルバーに取り付けたアプリメニューを開く。
	/// </summary>
	private void OnTitleBarPaneToggleRequested(TitleBar sender, object args)
	{
		Microsoft.UI.Xaml.Controls.Primitives.FlyoutBase.ShowAttachedFlyout(AppTitleBar);
	}




	/// <summary>
	/// アプリメニューの「このアプリについて」。設定画面をこのアプリについての分類で開く。
	/// </summary>
	private void OnAppMenuAboutClick(object sender, RoutedEventArgs e)
	{
		OpenSettings(SettingsView.AboutPage);
	}




	/// <summary>
	/// アプリメニューの「アプリを終了」。開いているすべてのウィンドウを閉じてアプリを終える。
	/// </summary>
	private void OnAppMenuExitClick(object sender, RoutedEventArgs e)
	{
		App.ExitApplication();
	}




	/// <summary>
	/// 外観設定のテーマをウィンドウのルート要素へ適用する。ルートへ当てると、配下の本体・設定を含む UI 全体が一斉に再テーマ化される。<see cref="ElementTheme.Default"/> はシステム設定に従う。
	/// </summary>
	private void ApplyTheme()
	{
		if (Content is FrameworkElement root)
		{
			root.RequestedTheme = appearance.Theme;
		}
	}




	/// <summary>
	/// テーマの選択が変わったら、ルート要素へ即時適用する。
	/// </summary>
	private void OnAppearanceThemeChanged(object? sender, EventArgs e)
	{
		ApplyTheme();
	}




	/// <summary>
	/// 表示言語の選択が変わったら、再起動して反映するかを尋ねる。外観設定は全ウィンドウで 1 つを共有するためこの通知はすべてのウィンドウへ届くが、尋ねるのは選択を行った前面のウィンドウだけにして、同じ問いが枚数分並ばないようにする。
	/// </summary>
	private async void OnAppearanceLanguageChanged(object? sender, EventArgs e)
	{
		if (App.ActiveWindow != this)
		{
			return;
		}

		var dialog = new ContentDialog
		{
			XamlRoot = Content.XamlRoot,
			Title = Loc.Get("RestartPromptTitle"),
			Content = Loc.Get("RestartPromptBody"),
			PrimaryButtonText = Loc.Get("RestartNow"),
			CloseButtonText = Loc.Get("RestartLater"),
			DefaultButton = ContentDialogButton.Primary,
		};

		ContentDialogResult result;

		try
		{
			result = await dialog.ShowAsync();
		}
		catch
		{
			// 別のダイアログを表示中などで出せなくても、選択自体は保存済みのため次回起動で反映される。
			return;
		}

		if (result == ContentDialogResult.Primary)
		{
			RestartApplication();
		}
	}




	/// <summary>
	/// アプリを起動し直す。表示言語の変更を読み込み済みの UI へ反映するには、いったん終了して起動し直す必要がある。後始末を済ませてから、同じ実行ファイルを起動して現在のプロセスを終える。<see cref="Environment.Exit"/> は他のウィンドウの閉じる処理を経ないため、全ウィンドウの配置の保存とプロセス全体の後始末もここで済ませる。セッションの記録は開いているウィンドウのスロットがそのまま残るため、起動し直した後は今の顔ぶれがすべて開き直される。
	/// </summary>
	private void RestartApplication()
	{
		App.SaveAllWindowPlacements();
		CleanupProcess();

		string? path = Environment.ProcessPath;

		if (path is not null)
		{
			System.Diagnostics.Process.Start(path);
		}

		Environment.Exit(0);
	}




	/// <summary>
	/// 新しいウィンドウを開く。サイドバーまわりの設えはこのウィンドウの現在の状態の写しを引き継がせ、フォルダーだけ指定の場所で開く。
	/// </summary>
	/// <param name="folderPath">新しいウィンドウが表示するフォルダーのフルパス。</param>
	public void OpenNewWindow(string folderPath)
	{
		WindowSessionState seed = viewModel.CaptureWindowState();
		seed.LastPath = folderPath;
		new MainWindow(new StartupOptions { TargetPath = folderPath, SessionState = seed }, CascadedPlacement()).Activate();
	}




	/// <summary>
	/// このウィンドウの配置を右下へ少しずらしたものを、新しいウィンドウの開き位置として組み立てる。ずらした先が画面の外へ出る場合は復元側がワークエリア内へ収めるため、ここでは境界を気にせず送り出す。最大化中に開いた場合、そのまま最大化で開くと開き元をぴたりと覆って開いたことが判らないため、最大化は引き継がず通常時の矩形をずらした位置で開く。
	/// </summary>
	/// <returns>新しいウィンドウへ渡す開き位置。</returns>
	private WindowPlacement CascadedPlacement()
	{
		WindowPlacement placement = WindowPlacementService.Capture(AppWindow);

		// 配置の座標は物理ピクセルのため、ずらす量もこのウィンドウが載っているモニタの拡大率で物理化する。
		double scale = Content.XamlRoot?.RasterizationScale ?? 1.0;
		int offset = (int)Math.Round(CascadeOffsetDip * scale);

		placement.X += offset;
		placement.Y += offset;
		placement.IsMaximized = false;
		return placement;
	}




	/// <summary>
	/// ウィンドウが閉じられる直前に後始末を行う。このウィンドウだけに関わる始末をまず済ませ、これが最後の 1 枚だったときに限りプロセス全体の始末を続けて行う。
	/// セッションの記録は閉じ方で扱いを分ける。アプリの終了(全ウィンドウを閉じる)と、最後の 1 枚を閉じてセッションが終わるときは、次回起動時に開き直せるよう自分のスロットを残して配置も保存する。他のウィンドウが残る個別の閉じ方は、そのウィンドウがセッションから抜けたものとして記録から外す。
	/// </summary>
	private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
	{
		var isLastWindow = App.UnregisterWindow(this);

		if (App.IsExiting || isLastWindow)
		{
			SaveWindowPlacement();
		}
		else
		{
			sessionStore.RemoveWindow(windowId);
			placementStore.Remove(windowId);
		}

		// 共有している外観設定は、閉じたウィンドウへ通知を送り続けないようここで購読を解く。
		appearance.ThemeChanged -= OnAppearanceThemeChanged;
		appearance.LanguageChanged -= OnAppearanceLanguageChanged;

		// このウィンドウ専用の ViewModel と監視を破棄する。スコープを畳むと配下のフォルダー監視も閉じられる。
		scope.Dispose();

		if (isLastWindow)
		{
			CleanupProcess();
		}
	}




	/// <summary>
	/// このウィンドウの現在の位置・サイズ・最大化状態を、自分の番号のスロットへ保存する。
	/// </summary>
	internal void SaveWindowPlacement()
	{
		placementStore.Save(windowId, WindowPlacementService.Capture(AppWindow));
	}




	/// <summary>
	/// プロセス全体に関わる後始末を行う。差分用の一時ファイルの置き場はプロセスごとに 1 つのため、まだ開いているウィンドウがある間に消してはならず、最後のウィンドウが閉じるときだけここへ来る。片付けはベストエフォートで、比較アプリが開いたままで消せないファイルは次回起動時の一掃に任せる。
	/// </summary>
	private void CleanupProcess()
	{
		diffTempStore.CleanupSession();
	}




	/// <summary>
	/// ウィンドウが前面へ復帰したとき、操作の主体をこのウィンドウへ移し、現在地を読み直す。非アクティブ化のときは何もしない。表示状態を保つ読み直しのため、頻繁に呼ばれても実害はない。
	/// </summary>
	private void OnActivated(object sender, WindowActivatedEventArgs args)
	{
		if (args.WindowActivationState != WindowActivationState.Deactivated)
		{
			App.SetActiveWindow(this);
			_ = viewModel.RefreshAsync();
		}
	}
}
