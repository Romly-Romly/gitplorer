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
/// The application window. This hosts a Frame that displays pages. Add your
/// UI and logic to MainPage.xaml / MainPage.xaml.cs instead of here so you
/// can use Page features such as navigation events and the Loaded lifecycle.
/// </summary>
public sealed partial class MainWindow : Window
{
	/// <summary>
	/// ページと共有するルート ViewModel。ウィンドウの前面復帰時に現在地を読み直すために保持する。
	/// </summary>
	private readonly ShellViewModel viewModel;

	/// <summary>
	/// アプリの外観設定(テーマ・表示言語)。設定画面の選択が束縛し、テーマの変更を受けてルート要素へ即時適用する。
	/// </summary>
	private readonly AppearanceViewModel appearance;

	/// <summary>
	/// ウィンドウ位置・サイズの永続化先。終了時に現在の配置を書き出し、起動時に読み戻す。
	/// </summary>
	private readonly WindowPlacementStore placementStore = new();

	/// <summary>
	/// 外部の比較アプリへ渡した一時ファイルの置き場。起動時に過去セッションの残骸を一掃し、終了時に自分の分をベストエフォートで片付ける。
	/// </summary>
	private readonly DiffTempStore diffTempStore;

	public MainWindow()
	{
		InitializeComponent();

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

		// 保存済みの配置があれば、表示前に復元してちらつきを避ける。無ければ既定サイズのまま開く。
		WindowPlacement? placement = placementStore.Load();
		if (placement is not null)
		{
			WindowPlacementService.Apply(AppWindow, placement);
		}

		// 終了時に現在の配置を保存する。ウィンドウがまだ生存している Closing で捕捉する。
		AppWindow.Closing += OnAppWindowClosing;

		viewModel = App.Services.GetRequiredService<ShellViewModel>();

		// 過去のセッションが消し損ねた差分用の一時ファイルを一掃する。比較アプリに掴まれている可能性が最も低いのが起動時のため、この時点で行う。UI の立ち上がりを待たせないようバックグラウンドで走らせる。
		diffTempStore = App.Services.GetRequiredService<DiffTempStore>();
		_ = Task.Run(diffTempStore.SweepStale);

		// ファイル監視の取りこぼしに対する保険。ターミナルで git を操作して戻ってきた場合など、前面へ復帰したときに現在地を読み直す。
		Activated += OnActivated;

		// 設定を開く Ctrl+, の登録は読み込み後まで遅らせる。初回レイアウト前に KeyboardAccelerators へ加えると異常終了するため。
		RootGrid.Loaded += OnRootGridLoaded;

		RootFrame.Navigate(typeof(MainPage));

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
	/// 本体の上へ設定画面を重ねて表示する。タイトルバーの見出しを「設定」へ差し替え、左に戻るボタンを出す。設定面は透明でウィンドウの Mica を透かすため、本体(RootFrame)は畳んで背後に出ないようにする。ツールバーの歯車ボタンと Ctrl+, から呼ばれる。
	/// </summary>
	public void OpenSettings()
	{
		// 既に設定を表示中なら何もしない。土台から設定への一回ぶんだけ進め、戻り先を一段に保つ。
		if (SettingsFrame.CanGoBack)
		{
			return;
		}

		// XAML 要素はナビゲーションの引数で WinRT 境界を越えられないため、引数では渡さずナビゲート後に宿主ページへ差し込む。設定 UI は閉じる際に破棄されるため、開くたびに作る。
		var settings = new SettingsView(appearance);

		SettingsFrame.IsHitTestVisible = true;
		SettingsFrame.Navigate(typeof(SettingsHostPage), null, new EntranceNavigationTransitionInfo());
		(SettingsFrame.Content as SettingsHostPage)?.SetContent(settings);

		RootFrame.Visibility = Visibility.Collapsed;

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
		RootFrame.Visibility = Visibility.Visible;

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
	/// 表示言語の選択が変わったら、再起動して反映するかを尋ねる。
	/// </summary>
	private async void OnAppearanceLanguageChanged(object? sender, EventArgs e)
	{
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
	/// アプリを起動し直す。表示言語の変更を読み込み済みの UI へ反映するには、いったん終了して起動し直す必要がある。終了時と同じ後始末を済ませてから、同じ実行ファイルを起動して現在のプロセスを終える。
	/// </summary>
	private void RestartApplication()
	{
		PersistAndCleanup();

		string? path = Environment.ProcessPath;

		if (path is not null)
		{
			System.Diagnostics.Process.Start(path);
		}

		Environment.Exit(0);
	}




	/// <summary>
	/// ウィンドウが閉じられる直前に、終了時の後始末を行う。
	/// </summary>
	private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
	{
		PersistAndCleanup();
	}




	/// <summary>
	/// 現在の位置・サイズ・最大化状態を保存し、差分用の一時ファイルを片付ける。片付けはベストエフォートで、比較アプリが開いたままで消せないファイルは次回起動時の一掃に任せる。終了時と再起動時の双方から呼ぶ。
	/// </summary>
	private void PersistAndCleanup()
	{
		placementStore.Save(WindowPlacementService.Capture(AppWindow));
		diffTempStore.CleanupSession();
	}




	/// <summary>
	/// ウィンドウが前面へ復帰したときに現在地を読み直す。非アクティブ化のときは何もしない。表示状態を保つ読み直しのため、頻繁に呼ばれても実害はない。
	/// </summary>
	private void OnActivated(object sender, WindowActivatedEventArgs args)
	{
		if (args.WindowActivationState != WindowActivationState.Deactivated)
		{
			_ = viewModel.RefreshAsync();
		}
	}
}
