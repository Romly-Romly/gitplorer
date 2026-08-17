// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Collections.Specialized;
using Gitplorer.Core.Models;
using Gitplorer_App.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace Gitplorer_App.Controls;

/// <summary>
/// エクスプローラー風のアドレスバー。現在地をパンくずで表示し、各片の右のシェブロンからその階層の子フォルダーを一覧して飛べる。空き領域のクリックや右クリックメニューの「編集」でパスの手入力欄へ切り替え、パンくず・子フォルダー選択・手入力の確定のいずれでも、移動先を <see cref="NavigationRequested"/> として通知する。右クリックメニューの「新しいウィンドウで開く」は <see cref="NewWindowRequested"/> として通知する。
/// </summary>
public sealed partial class AddressBar : UserControl
{
	/// <summary>
	/// <see cref="Segments"/> の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty SegmentsProperty =
		DependencyProperty.Register(nameof(Segments), typeof(object), typeof(AddressBar), new PropertyMetadata(null, OnSegmentsChanged));

	/// <summary>
	/// パンくずに表示する各階層。<see cref="PathSegment"/> の並びを想定する。<see cref="INotifyCollectionChanged"/> を実装していれば、内容の変化に追従してパンくずを組み直す。
	/// </summary>
	public object? Segments
	{
		get => GetValue(SegmentsProperty);
		set => SetValue(SegmentsProperty, value);
	}

	/// <summary>
	/// <see cref="CurrentPath"/> の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty CurrentPathProperty =
		DependencyProperty.Register(nameof(CurrentPath), typeof(string), typeof(AddressBar), new PropertyMetadata(string.Empty));

	/// <summary>
	/// 現在地のフルパス。編集モードへ入ったとき、手入力欄の初期値として用いる。
	/// </summary>
	public string CurrentPath
	{
		get => (string)GetValue(CurrentPathProperty);
		set => SetValue(CurrentPathProperty, value);
	}

	/// <summary>
	/// 入力途中のテキストから移動先候補を引くための委譲。候補表示を使う場合に外部から差し込む。
	/// </summary>
	public Func<string, IReadOnlyList<string>>? SuggestionsProvider { get; set; }

	/// <summary>
	/// 指定フォルダー直下の子フォルダーを引くための委譲。シェブロンのフライアウトを開くたびに呼ばれる。差し込まれていなければシェブロンは空のまま開く。
	/// </summary>
	public Func<string, IReadOnlyList<PathSegment>>? ChildFoldersProvider { get; set; }

	/// <summary>
	/// パスへの移動が要求されたときに発火する。引数は移動先のフルパス。
	/// </summary>
	public event EventHandler<string>? NavigationRequested;

	/// <summary>
	/// 現在地を新しいウィンドウで開くことが要求されたときに発火する。引数は開き先のフルパス。ウィンドウを開く手立てはこの部品の外にあるため、要求だけを通知して実際の処理は外へ委ねる。
	/// </summary>
	public event EventHandler<string>? NewWindowRequested;

	/// <summary>
	/// 右クリックメニューの「貼り付けて移動」の移動先として控えているパス。メニューを開いた時点のクリップボードから引き当て、パスとして有効でないときは null。
	/// </summary>
	private string? pasteCandidatePath;

	public AddressBar()
	{
		InitializeComponent();
	}










	/// <summary>
	/// <see cref="Segments"/> が差し替えられたとき、旧コレクションの購読を外し、新コレクションを購読してパンくずを組み直す。
	/// </summary>
	private static void OnSegmentsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		var control = (AddressBar)d;

		if (e.OldValue is INotifyCollectionChanged oldCollection)
		{
			oldCollection.CollectionChanged -= control.Segments_CollectionChanged;
		}

		if (e.NewValue is INotifyCollectionChanged newCollection)
		{
			newCollection.CollectionChanged += control.Segments_CollectionChanged;
		}

		control.RebuildBreadcrumb();
	}










	/// <summary>
	/// パンくずコレクションの内容が変化したとき、表示を組み直す。
	/// </summary>
	private void Segments_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		RebuildBreadcrumb();
	}










	/// <summary>
	/// 現在の <see cref="Segments"/> からパンくずの表示を組み立てる。各片に「名前ボタン」と「子フォルダーを一覧するシェブロン」を並べる。
	/// </summary>
	private void RebuildBreadcrumb()
	{
		if (BreadcrumbPanel is null)
		{
			return;
		}

		BreadcrumbPanel.Children.Clear();

		if (Segments is not IEnumerable<PathSegment> segments)
		{
			return;
		}

		var nameStyle = (Style)Resources["CrumbButtonStyle"];
		var chevronStyle = (Style)Resources["CrumbChevronStyle"];

		foreach (var segment in segments)
		{
			var target = segment.FullPath;

			var nameButton = new Button
			{
				Content = BuildCrumbContent(segment),
				Style = nameStyle,
			};

			if (segment.RootKind == RepositoryRootKind.Submodule)
			{
				ToolTipService.SetToolTip(nameButton, Loc.Get("CrumbSubmoduleRootTooltip"));
			}
			else if (segment.IsRepositoryRoot)
			{
				ToolTipService.SetToolTip(nameButton, Loc.Get("CrumbRepositoryRootTooltip"));
			}

			nameButton.Click += (sender, args) => NavigationRequested?.Invoke(this, target);
			BreadcrumbPanel.Children.Add(nameButton);

			var flyout = new MenuFlyout
			{
				Placement = FlyoutPlacementMode.Bottom,
			};
			flyout.Opening += (sender, args) => PopulateChildFolders(flyout, target);

			var chevronButton = new Button
			{
				Style = chevronStyle,
				Content = new FontIcon { FontSize = 12, Glyph = "" },
				Flyout = flyout,
			};
			BreadcrumbPanel.Children.Add(chevronButton);
		}
	}










	/// <summary>
	/// パンくず 1 片の中身を組み立てる。リポジトリの根である階層には枝形の印を名前の前に添え、パスのどこに根があるかを見て取れるようにする。サブモジュールの根には枠で囲んだ別形の印を使い、独立したリポジトリと見分けられるようにする。根でなければ名前だけを置く。
	/// </summary>
	/// <param name="segment">組み立てる対象の階層。</param>
	/// <returns>名前ボタンの中身。</returns>
	private object BuildCrumbContent(PathSegment segment)
	{
		if (!segment.IsRepositoryRoot)
		{
			return segment.Name;
		}

		var markKey = segment.RootKind == RepositoryRootKind.Submodule ? "CrumbSubmoduleMarkTemplate" : "CrumbRepositoryMarkTemplate";
		var panel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Spacing = 5,
		};
		panel.Children.Add((UIElement)((DataTemplate)Resources[markKey]).LoadContent());
		panel.Children.Add(new TextBlock
		{
			Text = segment.Name,
			VerticalAlignment = VerticalAlignment.Center,
		});

		return panel;
	}




	/// <summary>
	/// シェブロンのフライアウトを開く直前に、その階層の子フォルダーで項目を組み直す。子フォルダーが無ければ、その旨を示す無効な項目を1つだけ置く。
	/// </summary>
	/// <param name="flyout">対象のフライアウト。</param>
	/// <param name="path">子フォルダーを列挙する親フォルダーのフルパス。</param>
	private void PopulateChildFolders(MenuFlyout flyout, string path)
	{
		flyout.Items.Clear();

		var children = ChildFoldersProvider?.Invoke(path);
		if (children is null || children.Count == 0)
		{
			flyout.Items.Add(new MenuFlyoutItem { Text = Loc.Get("NoSubfolders"), IsEnabled = false });
			return;
		}

		foreach (var child in children)
		{
			var target = child.FullPath;
			var item = new MenuFlyoutItem { Text = child.Name };
			item.Click += (sender, args) => NavigationRequested?.Invoke(this, target);
			flyout.Items.Add(item);
		}
	}










	/// <summary>
	/// パンくずの空き領域がクリックされたとき、編集モードへ切り替える。名前やシェブロンのボタンがクリックされた場合はそれぞれの処理に委ねるため、ここでは何もしない。
	/// </summary>
	private void BreadcrumbHost_Tapped(object sender, TappedRoutedEventArgs e)
	{
		if (e.OriginalSource is DependencyObject source && FindAncestor<ButtonBase>(source) is not null)
		{
			return;
		}

		EnterEditMode();
	}










	/// <summary>
	/// 右クリックメニューを開く直前に、各項目の可否とラベルを現在の状態へ整える。「新しいウィンドウで開く」と「パスをコピー」は現在地が定まっているときだけ押せる。「貼り付けて移動」はクリップボードの中身がパスとして有効なときだけ押せるようにし、その移動先をラベルに掲げる。クリップボードの読み取りは非同期のため、まず押せない状態で開き、読み取れた時点で整え直す。
	/// </summary>
	private async void AddressBarMenu_Opening(object sender, object e)
	{
		OpenInNewWindowMenuItem.IsEnabled = !string.IsNullOrEmpty(CurrentPath);
		CopyPathMenuItem.IsEnabled = !string.IsNullOrEmpty(CurrentPath);
		CopyNameMenuItem.IsEnabled = !string.IsNullOrEmpty(CurrentPath);

		pasteCandidatePath = null;
		PasteAndGoMenuItem.Text = Loc.Get("PasteAndGo");
		PasteAndGoMenuItem.IsEnabled = false;

		var path = await TryGetClipboardPathAsync();
		if (path is null)
		{
			return;
		}

		pasteCandidatePath = path;
		PasteAndGoMenuItem.Text = string.Format(Loc.Get("PasteAndGoWithPath"), ShortenForMenuLabel(path));
		PasteAndGoMenuItem.IsEnabled = true;
	}










	/// <summary>
	/// 右クリックメニューの「新しいウィンドウで開く」が選ばれたとき、現在地を開き先として通知する。
	/// </summary>
	private void OpenInNewWindowMenuItem_Click(object sender, RoutedEventArgs e)
	{
		if (!string.IsNullOrEmpty(CurrentPath))
		{
			NewWindowRequested?.Invoke(this, CurrentPath);
		}
	}




	/// <summary>
	/// 右クリックメニューの「編集」が選ばれたとき、編集モードへ入る。メニューが閉じる際のフォーカスの戻しに編集開始が巻き込まれて即座に表示モードへ戻されないよう、直ちには入らずディスパッチャーへ積んで閉じ終えた後に入る。
	/// </summary>
	private void EditMenuItem_Click(object sender, RoutedEventArgs e)
	{
		DispatcherQueue.TryEnqueue(EnterEditMode);
	}










	/// <summary>
	/// 右クリックメニューの「パスをコピー」が選ばれたとき、現在地のフルパスをクリップボードへ写す。
	/// </summary>
	private void CopyPathMenuItem_Click(object sender, RoutedEventArgs e)
	{
		var package = new DataPackage();
		package.SetText(CurrentPath);
		Clipboard.SetContent(package);
	}




	/// <summary>
	/// 右クリックメニューの「フォルダー名をコピー」が選ばれたとき、現在地のフォルダー名をクリップボードへ写す。
	/// </summary>
	private void CopyNameMenuItem_Click(object sender, RoutedEventArgs e)
	{
		// ルート(ドライブ)では末尾の区切り記号を落とすと "C:" が残り、GetFileName はそれに対して空を返すため、残った文字列自体を名前として扱う。
		var trimmed = CurrentPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		var name = Path.GetFileName(trimmed);
		var package = new DataPackage();
		package.SetText(name.Length > 0 ? name : trimmed.Length > 0 ? trimmed : CurrentPath);
		Clipboard.SetContent(package);
	}










	/// <summary>
	/// 右クリックメニューの「貼り付けて移動」が選ばれたとき、メニューを開いた時点で控えたクリップボードのパスへの移動を要求する。
	/// </summary>
	private void PasteAndGoMenuItem_Click(object sender, RoutedEventArgs e)
	{
		if (pasteCandidatePath is string path)
		{
			NavigationRequested?.Invoke(this, path);
		}
	}










	/// <summary>
	/// クリップボードのテキストを移動先のパスとして読み取る。エクスプローラーの「パスのコピー」が付ける引用符と前後の空白を剥がしたうえで、実在するフォルダーまたはファイルを指すときだけそのパスを返す。テキストが無いとき、パスとして無効なとき、他プロセスがクリップボードを握っていて読めないときは null を返す。
	/// </summary>
	/// <returns>移動先として有効なパス。無ければ null。</returns>
	private static async Task<string?> TryGetClipboardPathAsync()
	{
		try
		{
			var content = Clipboard.GetContent();
			if (!content.Contains(StandardDataFormats.Text))
			{
				return null;
			}

			var text = await content.GetTextAsync();
			var trimmed = text.Trim().Trim('"');
			if (trimmed.Length == 0)
			{
				return null;
			}

			return Directory.Exists(trimmed) || File.Exists(trimmed) ? trimmed : null;
		}
		catch
		{
			return null;
		}
	}










	/// <summary>
	/// メニューのラベルに収めるため、長いパスの中程を省略記号で縮める。ドライブ側と末尾のフォルダー名側の双方が判別に残るよう、前後を残して中央を省く。
	/// </summary>
	/// <param name="path">縮める対象のパス。</param>
	/// <returns>ラベルに収まる長さのパス。</returns>
	private static string ShortenForMenuLabel(string path)
	{
		const int MaxLength = 60;
		if (path.Length <= MaxLength)
		{
			return path;
		}

		return string.Concat(path.AsSpan(0, 30), "…", path.AsSpan(path.Length - 29));
	}










	/// <summary>
	/// 編集モードへ入る。手入力欄に現在パスを流し込み、フォーカスを移す。
	/// </summary>
	private void EnterEditMode()
	{
		PathBox.Text = CurrentPath;
		BreadcrumbHost.Visibility = Visibility.Collapsed;
		PathBox.Visibility = Visibility.Visible;

		// TextBox のフォーカス時の作法に倣い、下辺だけをアクセント色の下線にする。下辺のみ 2px に厚くした枠へ、下端 2px だけがアクセント色になる縦グラデーションのブラシを敷くことで、四辺一様ではなく下線だけが色付く。
		ContainerBorder.BorderThickness = (Thickness)Application.Current.Resources["TextControlBorderThemeThicknessFocused"];
		ContainerBorder.BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextControlBorderBrushFocused"];

		// 手入力欄は普段 Collapsed のため、初めて表示する時点ではテンプレートが実体化されておらず、内側の TextBox がまだ存在しない。その状態でフォーカスを移そうとすると失敗し、フォーカスが無いままでは LostFocus も発火せず編集モードから戻れなくなる。そこでレイアウトを強制してテンプレートを実体化させてから、内側の TextBox へ直接フォーカスを移す。
		PathBox.UpdateLayout();
		if (FindDescendant<TextBox>(PathBox) is not TextBox innerTextBox)
		{
			return;
		}

		innerTextBox.Focus(FocusState.Programmatic);

		// 編集開始時にパス全体を選択し、そのまま上書き入力できるようにする。パンくずの空き領域のタップから入った場合、この場で選択しても同じ入力処理の続きで解除されてしまうため、即時には行わずディスパッチャーへ積んで一連の処理が済んだ後に行う。
		DispatcherQueue.TryEnqueue(() =>
		{
			innerTextBox.SelectAll();
		});
	}










	/// <summary>
	/// 表示モードへ戻す。手入力欄を隠してパンくずを再表示する。
	/// </summary>
	private void ExitEditMode()
	{
		PathBox.Visibility = Visibility.Collapsed;
		BreadcrumbHost.Visibility = Visibility.Visible;

		// 器の枠を既定(四辺 1px・非フォーカスの枠色)へ戻す。
		ContainerBorder.BorderThickness = (Thickness)Application.Current.Resources["TextControlBorderThemeThickness"];
		ContainerBorder.BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextControlBorderBrush"];
	}










	/// <summary>
	/// 手入力が確定(Enter または候補選択)されたとき、入力されたパスへの移動を要求して表示モードへ戻す。
	/// </summary>
	private void PathBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
	{
		var text = args.ChosenSuggestion as string ?? args.QueryText;
		ExitEditMode();

		if (!string.IsNullOrWhiteSpace(text))
		{
			NavigationRequested?.Invoke(this, text);
		}
	}










	/// <summary>
	/// 利用者の入力に応じて移動先候補を更新する。候補引きの委譲が差し込まれていない場合は何もしない。
	/// </summary>
	private void PathBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
	{
		if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput || SuggestionsProvider is null)
		{
			return;
		}

		sender.ItemsSource = SuggestionsProvider(sender.Text);
	}










	/// <summary>
	/// 手入力欄からフォーカスが外れたとき、移動はせず表示モードへ戻す。
	/// </summary>
	private void PathBox_LostFocus(object sender, RoutedEventArgs e)
	{
		ExitEditMode();
	}










	/// <summary>
	/// 手入力欄で Escape が押されたとき、移動を取り消して表示モードへ戻す。
	/// </summary>
	private void PathBox_KeyDown(object sender, KeyRoutedEventArgs e)
	{
		if (e.Key == VirtualKey.Escape)
		{
			ExitEditMode();
			e.Handled = true;
		}
	}










	/// <summary>
	/// 指定要素から視覚ツリーを遡り、最初に見つかった型 <typeparamref name="T"/> の祖先を返す。見つからなければ null を返す。
	/// </summary>
	/// <typeparam name="T">探す祖先の型。</typeparam>
	/// <param name="start">起点となる要素。</param>
	/// <returns>最初に見つかった祖先。存在しなければ null。</returns>
	private static T? FindAncestor<T>(DependencyObject? start) where T : class
	{
		for (DependencyObject? node = start; node is not null; node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node))
		{
			if (node is T match)
			{
				return match;
			}
		}

		return null;
	}










	/// <summary>
	/// 指定要素の視覚ツリーを深さ優先で辿り、最初に見つかった型 <typeparamref name="T"/> の子孫を返す。見つからなければ null を返す。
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
			if (child is T match)
			{
				return match;
			}

			if (FindDescendant<T>(child) is T descendant)
			{
				return descendant;
			}
		}

		return null;
	}
}
