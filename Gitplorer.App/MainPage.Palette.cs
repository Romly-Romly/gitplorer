// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Helpers;
using Gitplorer.Core.Models;
using Gitplorer.Core.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Gitplorer_App;

/// <summary>
/// 本体ページのうち、コマンドパレットを受け持つ部分。
/// </summary>
/// <remarks>
/// パレットに載せるコマンドは、エクスプローラーやターミナルを開く処理、クリップボードへの書き込み、新しいウィンドウを開く処理など、このページの private メンバーとウィンドウへの参照を直に用いる。別のクラスへ出すとそれらの可視性を広げるか委譲を書くことになるため、ページの一部のまま、パレットに関わるものだけをこのファイルへ寄せる。
/// </remarks>
public sealed partial class MainPage
{
	/// <summary>
	/// パレットの幅。XAML でパレットの中身の Grid に与えた幅と揃える。左右中央へ出すための左端の算出に用いる。
	/// </summary>
	private const double PaletteWidth = 600;

	/// <summary>
	/// パレットとアドレスバー行の間に空ける隙間。
	/// </summary>
	private const double PaletteTopGap = 4;

	/// <summary>
	/// コマンドパレットの ViewModel。ページの ViewModel とは別に持ち、依存はパレットからシェルへの一方向に保つ。
	/// </summary>
	public CommandPaletteViewModel Palette { get; }

	/// <summary>
	/// パレットを開く直前に焦点のあった要素。閉じたときにここへ戻す。
	/// </summary>
	private Control? paletteReturnFocus;

	/// <summary>
	/// パレットを畳み終えてから実行するコマンド。選ばれた時点では控えるだけにする。
	/// </summary>
	private PaletteCommand? pendingPaletteCommand;

	/// <summary>
	/// パレットの一覧で選ばれている項目。上下キーでの移動の起点と、Enter の行き先に用いる。
	/// </summary>
	private PaletteCommand? paletteSelection;










	/// <summary>
	/// パレットに載せる項目の供給元を登録する。供給元はパレットを開くたびに呼ばれるため、そのときどきの現在地・お気に入り・導入済みの外部アプリに応じた顔ぶれが並ぶ。
	/// </summary>
	private void RegisterPaletteCommands()
	{
		Palette.Register(BuildActionCommands);
		Palette.Register(BuildFavoriteCommands);
		Palette.Register(BuildOpenWithCommands);
	}










	/// <summary>
	/// アイコンフォントのコードポイントを、行に掲げるグリフの文字列にする。
	/// </summary>
	/// <param name="codePoint">アイコンフォント上のコードポイント。</param>
	/// <returns>グリフ 1 文字からなる文字列。</returns>
	private static string Glyph(int codePoint)
	{
		return ((char)codePoint).ToString();
	}










	/// <summary>
	/// パレットのコマンドを、表示名のリソースキーから組む。表示言語の名前と併記する英語の名前を同じキーから引くことで、両者の食い違いを防ぐ。名前を Core のリソースから引くのは、ガワ側のリソースがアプリの定めた表示言語しか返せず、英語を併せて引けないため。
	/// </summary>
	/// <param name="key">表示名を引く Core のリソースのキー。</param>
	/// <param name="kind">グループ分けに用いる種別。</param>
	/// <param name="glyph">行に掲げるアイコンのグリフ。掲げないなら空文字列。</param>
	/// <param name="run">選ばれたときに行う処理。</param>
	/// <param name="canExecute">実行できる状態かを判じる処理。常に実行できるなら null。</param>
	/// <returns>組み上がったコマンド。</returns>
	/// <remarks>
	/// 補足(<see cref="PaletteCommand.Detail"/>)は受け取らない。ここで組むコマンドはいずれも現在地を対象に取り、対象が項目ごとに違わないため、載せる補足を持たない。
	/// </remarks>
	private static PaletteCommand Command(string key, PaletteCommandKind kind, string glyph, Func<Task> run, Func<bool>? canExecute = null)
	{
		return new PaletteCommand
		{
			Title = CoreLoc.Get(key),
			TitleEn = CoreLoc.GetEnglish(key),
			Kind = kind,
			IconGlyph = glyph,
			CanExecute = canExecute,
			ExecuteAsync = run,
		};
	}










	/// <summary>
	/// 同期の処理を持つパレットのコマンドを、表示名のリソースキーから組む。実行の口を <see cref="Task"/> を返す形へ一本化するため、完了済みのタスクへ包む雑務をここへ集める。引数の意味は <see cref="Command"/> と同じ。
	/// </summary>
	/// <param name="key">表示名を引く Core のリソースのキー。</param>
	/// <param name="kind">グループ分けに用いる種別。</param>
	/// <param name="glyph">行に掲げるアイコンのグリフ。掲げないなら空文字列。</param>
	/// <param name="run">選ばれたときに行う処理。</param>
	/// <param name="canExecute">実行できる状態かを判じる処理。常に実行できるなら null。</param>
	/// <returns>組み上がったコマンド。</returns>
	private static PaletteCommand Sync(string key, PaletteCommandKind kind, string glyph, Action run, Func<bool>? canExecute = null)
	{
		return Command(key, kind, glyph, () =>
		{
			run();
			return Task.CompletedTask;
		}, canExecute);
	}










	/// <summary>
	/// パレットに載せる、アプリの機能を呼ぶコマンドを組む。対象を選ぶ場を持たないパレットが相手にできるのは現在地フォルダーだけのため、対象を採る操作はいずれも現在地に対して働く。掲げるアイコンは、同じ操作を持つ既存のメニューやツールバーと揃える。
	/// </summary>
	/// <returns>コマンドの並び。パレットにはこの順で並ぶ。</returns>
	private IEnumerable<PaletteCommand> BuildActionCommands()
	{
		// 現在地は組み立てた時点のものを捉える。パレットを開いている間は変わらないため、実行の時点で読み直す必要はない。
		var here = ViewModel.CurrentPath;

		yield return Sync("PaletteShowLog", PaletteCommandKind.Command, string.Empty,
			() => ViewModel.SetActiveView(ClientView.Log), () => ViewModel.IsRepository);
		yield return Sync("PaletteShowFiles", PaletteCommandKind.Command, string.Empty,
			() => ViewModel.SetActiveView(ClientView.Files));
		yield return Sync("PaletteShowSplit", PaletteCommandKind.Command, string.Empty,
			() => ViewModel.SetActiveView(ClientView.Split), () => ViewModel.IsRepository);

		yield return Sync("PaletteViewDetails", PaletteCommandKind.Command, Glyph(0xE8FD),
			() => ViewModel.SetFilesViewMode(FileViewMode.Details));
		yield return Sync("PaletteViewThumbnails", PaletteCommandKind.Command, Glyph(0xE8A9),
			() => ViewModel.SetFilesViewMode(FileViewMode.Thumbnails));

		yield return Sync("PaletteToggleSidebar", PaletteCommandKind.Command, string.Empty,
			ViewModel.ToggleSidebar);
		yield return Sync("PaletteSidebarTree", PaletteCommandKind.Command, Glyph(0xE8B7),
			() => ShowSidebarPane(SidebarPane.Tree));
		yield return Sync("PaletteSidebarFavorites", PaletteCommandKind.Command, Glyph(0xE734),
			() => ShowSidebarPane(SidebarPane.Favorites));
		yield return Sync("PaletteSidebarHistory", PaletteCommandKind.Command, Glyph(0xE81C),
			() => ShowSidebarPane(SidebarPane.History));
		yield return Sync("PaletteSidebarPlaces", PaletteCommandKind.Command, Glyph(0xE80F),
			() => ShowSidebarPane(SidebarPane.Places));

		yield return Sync("PaletteToggleHiddenFiles", PaletteCommandKind.Command, string.Empty,
			() => ViewModel.SetShowHiddenFiles(!ViewModel.ShowHiddenFiles));

		yield return Command("PaletteGoBack", PaletteCommandKind.Command, Glyph(0xE72B),
			() => GoBackWithFeedbackAsync(), () => ViewModel.CanGoBack);
		yield return Command("PaletteGoForward", PaletteCommandKind.Command, Glyph(0xE72A),
			() => GoForwardWithFeedbackAsync(), () => ViewModel.CanGoForward);
		yield return Command("PaletteGoUp", PaletteCommandKind.Command, Glyph(0xE74A),
			() => GoUpWithFeedbackAsync(), () => ViewModel.CanGoUp);
		yield return Command("PaletteRefresh", PaletteCommandKind.Command, string.Empty,
			ViewModel.RefreshAsync);

		yield return Sync("PaletteCopyCurrentPath", PaletteCommandKind.Command, Glyph(0xE8C8),
			() => CopyPath(here), () => here.Length > 0);
		yield return Sync("PaletteCopyCurrentFolderName", PaletteCommandKind.Command, Glyph(0xE8C8),
			() => CopyName(here), () => here.Length > 0);

		yield return Sync("PaletteAddFavorite", PaletteCommandKind.Command, Glyph(0xE734),
			ViewModel.AddCurrentPathToFavorites,
			() => !ViewModel.IsCurrentPathFavorite && ViewModel.CanNavigateTo(here));

		// 取り除く操作は取り消しが利かないため、右クリックメニューから取り除くときと同じ確認を挟む。
		yield return Command("PaletteRemoveFavorite", PaletteCommandKind.Command, Glyph(0xE74D),
			async () =>
			{
				if (await ConfirmRemoveFavoriteAsync(here))
				{
					ViewModel.RemovePathFromFavorites(here);
				}
			},
			() => ViewModel.IsCurrentPathFavorite);

		yield return Sync("PaletteOpenInNewWindow", PaletteCommandKind.Command, Glyph(0xE8A7),
			() => OpenInNewWindow(here), () => ViewModel.CanNavigateTo(here));
		yield return Sync("PaletteOpenSettings", PaletteCommandKind.Command, Glyph(0xE713),
			owner.OpenSettings);
	}










	/// <summary>
	/// パレットに載せる、お気に入りへの移動のコマンドを組む。行き先が実在するかはここでは確かめず、移動できなかったときは移動の入り口が報せる。お気に入りペイン自身も実在を確かめずに並べており、開くたびに全件を調べる費用に見合わないため。
	/// </summary>
	/// <returns>コマンドの並び。お気に入りの登録順に並ぶ。</returns>
	private IEnumerable<PaletteCommand> BuildFavoriteCommands()
	{
		foreach (var favorite in ViewModel.Favorites)
		{
			var target = favorite;
			yield return new PaletteCommand
			{
				Title = target.Name,
				Detail = target.FullPath,
				Kind = PaletteCommandKind.Favorite,
				IconGlyph = Glyph(0xE8B7),
				ExecuteAsync = () => NavigateWithFeedbackAsync(target.FullPath),
			};
		}
	}










	/// <summary>
	/// パレットに載せる、現在地を外部のアプリで開くコマンドを組む。これらも呼べば何かが起きる操作であることに変わりはないため、他の機能と同じ「コマンド」の群へ並べる。外部アプリの顔ぶれと並びは、右クリックメニューの「アプリで開く」と同じくカタログの順に固定し、この環境に見つからないアプリも実行できない項目として同じ位置に並べる。
	/// </summary>
	/// <returns>コマンドの並び。</returns>
	private IEnumerable<PaletteCommand> BuildOpenWithCommands()
	{
		var here = ViewModel.CurrentPath;

		yield return Sync("PaletteOpenInExplorer", PaletteCommandKind.Command, Glyph(0xE838),
			() => OpenInExplorer(here), ViewModel.CanCreateFolderHere);
		yield return Sync("PaletteOpenInTerminal", PaletteCommandKind.Command, Glyph(0xE756),
			() => OpenInTerminal(here), ViewModel.CanCreateFolderHere);

		foreach (var app in externalApps.Apps)
		{
			var target = app;
			yield return new PaletteCommand
			{
				Title = ComposeOpenWithTitle(CoreLoc.Get("PaletteOpenInApp"), CoreLoc.Get("PaletteAppNotInstalled"), target),
				TitleEn = ComposeOpenWithTitle(CoreLoc.GetEnglish("PaletteOpenInApp"), CoreLoc.GetEnglish("PaletteAppNotInstalled"), target),
				Kind = PaletteCommandKind.Command,
				IconGlyph = Glyph(0xE7AC),
				CanExecute = () => target.IsInstalled && ViewModel.CanCreateFolderHere(),
				ExecuteAsync = () =>
				{
					OpenInExternalApp(target, here);
					return Task.CompletedTask;
				},
			};
		}
	}










	/// <summary>
	/// 外部アプリで開くコマンドの名前を組む。名前にはアプリ名だけでなく開く操作であることまで含める。右クリックメニューでは親の「アプリで開く」が何をするかを示すが、パレットの項目にはその親が無く、アプリ名だけでは何が起きるか読み取れないため。この環境に見つからないアプリには、その旨の断りを添える。
	/// </summary>
	/// <param name="openFormat">開く操作を表す書式。アプリ名を差し込む。</param>
	/// <param name="notInstalledFormat">見つからないアプリに添える断りの書式。組み上げた名前を差し込む。</param>
	/// <param name="app">名前を組む相手のアプリ。</param>
	/// <returns>パレットに掲げる名前。</returns>
	private static string ComposeOpenWithTitle(string openFormat, string notInstalledFormat, ExternalApp app)
	{
		var title = string.Format(openFormat, app.DisplayName);
		return app.IsInstalled ? title : string.Format(notInstalledFormat, title);
	}










	/// <summary>
	/// サイドバーへ指定のペインを出す。ペインの切り替えは、表示中の同じペインを選ぶとサイドバーごと畳む操作を兼ねているため、その場合は何もせずに出したままにする。パレットの「〜を表示」は必ず出す操作として読まれるため、畳んでしまわないようにする。
	/// </summary>
	/// <param name="pane">出すペイン。</param>
	private void ShowSidebarPane(SidebarPane pane)
	{
		if (ViewModel.IsSidebarVisible && ViewModel.ActiveSidebarPane == pane)
		{
			return;
		}

		ViewModel.SetActiveSidebarPane(pane);
	}










	/// <summary>
	/// パレットの行の不透明度を返す。実行できない項目は薄く見せて、選んでも何も起きないことを示す。
	/// </summary>
	/// <param name="isEnabled">実行できる項目なら true。</param>
	/// <returns>実行できるなら 1.0、できないなら 0.5。</returns>
	public static double PaletteRowOpacity(bool isEnabled)
	{
		return isEnabled ? 1.0 : 0.5;
	}










	/// <summary>
	/// Ctrl+Shift+P が押されたとき、コマンドパレットを開く。テキストの入力中でも開けるよう、焦点の在り処は問わない。閉じたときに戻せるよう、開く前の焦点の在り処を控える。
	/// </summary>
	private void CommandPaletteAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
	{
		args.Handled = true;
		paletteReturnFocus = FocusManager.GetFocusedElement(XamlRoot) as Control;
		ShowCommandPalette();
	}










	/// <summary>
	/// コマンドパレットを、アドレスバー行のすぐ下の左右中央へ出す。押して開くボタンを持たないため、ページのルートを相手に座標を指定して出す。アドレスバー行を覆わない位置にするのは、開いている間も現在地が読めるようにするため。これによりパレットの各項目は現在地を繰り返し掲げずに済む。行の高さは掲げるボタンの取捨や文字の大きさで変わるため、実際の高さを見て決める。
	/// </summary>
	/// <remarks>
	/// 渡す座標はパレットの左端そのものではなく配置の基準となる点で、点に対してどう置くかは <see cref="FlyoutShowOptions.Placement"/> が決める。<see cref="FlyoutPlacementMode.BottomEdgeAlignedLeft"/> は点の下へ、点に左端を合わせて出す。左端を合わせる指定にしておけば、基準の点をそのまま左上として扱う配置に倒れても結果が変わらない。
	/// </remarks>
	private void ShowCommandPalette()
	{
		var options = new FlyoutShowOptions
		{
			Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft,
			Position = new Windows.Foundation.Point(
				Math.Max(0, (PageRoot.ActualWidth - PaletteWidth) / 2),
				AddressBarRow.ActualHeight + PaletteTopGap),
		};
		CommandPaletteFlyout.ShowAt(PageRoot, options);
	}










	/// <summary>
	/// コマンドパレットが開こうとするとき、項目を集め直して検索語の無い一覧から始める。前回の絞り込みも、前回選んだ項目も持ち越さない。項目を集めてから検索語を消すのは、消去が絞り込みを走らせるため、集め直す前に消すと古い顔ぶれに対して絞り込むことになるから。
	/// </summary>
	private void CommandPaletteFlyout_Opening(object sender, object e)
	{
		pendingPaletteCommand = null;
		Palette.Open();
		CommandPaletteBox.Text = string.Empty;
	}










	/// <summary>
	/// コマンドパレットが開き終えたとき、入力欄へ焦点を移し、先頭の項目を選んでおく。選択を開き終えてから当てるのは、一覧の中身がこの時点で組み上がっており、選んだ行を確かに強調できるため。
	/// </summary>
	private void CommandPaletteFlyout_Opened(object sender, object e)
	{
		CommandPaletteBox.Focus(FocusState.Programmatic);
		SelectPaletteCommand(Palette.FirstEnabled());
	}










	/// <summary>
	/// コマンドパレットが閉じたとき、開く前の焦点の在り処へ戻し、選ばれていたコマンドを実行する。実行を閉じた後へ回すのは、コマンドがダイアログを開くとき、一度に一枚しか出せないダイアログをパレット自身が塞がないようにするため。ライトディスミスや Esc で閉じたときは控えたコマンドが無いため、何も走らない。
	/// </summary>
	private void CommandPaletteFlyout_Closed(object sender, object e)
	{
		paletteReturnFocus?.Focus(FocusState.Programmatic);
		paletteReturnFocus = null;

		if (pendingPaletteCommand is not PaletteCommand command)
		{
			return;
		}

		pendingPaletteCommand = null;
		DispatcherQueue.TryEnqueue(async () => await command.ExecuteAsync());
	}










	/// <summary>
	/// パレットの入力欄の入力に応じて一覧を絞り込み、選択を絞り込みの先頭へ戻す。開く際の消去も同じ経路を通るが、消去は絞り込みの解除にあたるため区別せずに扱ってよい。
	/// </summary>
	private void CommandPaletteBox_TextChanged(object sender, TextChangedEventArgs e)
	{
		Palette.Filter(CommandPaletteBox.Text);
		SelectPaletteCommand(Palette.FirstEnabled());
	}










	/// <summary>
	/// パレットの入力欄のキー操作。焦点を入力欄へ置いたまま、上下で一覧の選択を動かし、Enter で選択中のコマンドを実行し、Esc で閉じる。上下を処理済みにしないと、フライアウトの中では方向キーが焦点の移動として働き、一覧側へ焦点を奪われる。
	/// </summary>
	private void CommandPaletteBox_KeyDown(object sender, KeyRoutedEventArgs e)
	{
		switch (e.Key)
		{
			case VirtualKey.Down:
				e.Handled = true;
				MovePaletteSelection(1);
				break;

			case VirtualKey.Up:
				e.Handled = true;
				MovePaletteSelection(-1);
				break;

			case VirtualKey.Enter:
				e.Handled = true;
				InvokePaletteCommand(paletteSelection);
				break;

			case VirtualKey.Escape:
				e.Handled = true;
				CommandPaletteFlyout.Hide();
				break;
		}
	}










	/// <summary>
	/// パレットの項目がクリックされたとき、その項目を実行する。Enter と同じ入り口へ流す。
	/// </summary>
	private void CommandPaletteView_ItemClick(object sender, ItemClickEventArgs e)
	{
		if (e.ClickedItem is PaletteCommand command)
		{
			InvokePaletteCommand(command);
		}
	}










	/// <summary>
	/// 一覧の選択を指定の向きへ動かす。実行できない項目は飛ばし、端では止まる。動かせる先が無ければ選択を保つ。
	/// </summary>
	/// <param name="delta">進む向き。1 で次の項目へ、-1 で前の項目へ。</param>
	private void MovePaletteSelection(int delta)
	{
		if (Palette.Step(paletteSelection, delta) is PaletteCommand next)
		{
			SelectPaletteCommand(next);
		}
	}










	/// <summary>
	/// 一覧の選択を指定の項目へ移し、その行が見えるところまでスクロールする。グループ表示の一覧では位置を索引で辿れないため、項目そのものを指して選ぶ。
	/// </summary>
	/// <param name="command">選ぶ項目。選択を外すなら null。</param>
	private void SelectPaletteCommand(PaletteCommand? command)
	{
		paletteSelection = command;
		CommandPaletteView.SelectedItem = command;

		if (command is not null)
		{
			CommandPaletteView.ScrollIntoView(command);
		}
	}










	/// <summary>
	/// パレットで選ばれたコマンドを、パレットを畳んでから実行できるよう控える。実行そのものは閉じ終えた <see cref="CommandPaletteFlyout_Closed"/> で行う。実行できない項目は控えずに何もしない。
	/// </summary>
	/// <param name="command">実行するコマンド。</param>
	private void InvokePaletteCommand(PaletteCommand? command)
	{
		if (command is null || !command.IsEnabled)
		{
			return;
		}

		pendingPaletteCommand = command;
		CommandPaletteFlyout.Hide();
	}
}
