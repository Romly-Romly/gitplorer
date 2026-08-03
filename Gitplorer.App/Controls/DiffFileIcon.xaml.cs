// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;
using Gitplorer_App.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App.Controls;

/// <summary>
/// 変更ファイル一覧の項目に添える、拡張子ごとの型アイコン。パスから拡張子を取り、その種類の代表アイコンを OS から引いて表示する。実体へは触れないため、削除された項目や、今の作業ツリーに残っていない過去のコミットの項目でもアイコンが出る。届くまでの間と引けなかったときは Segoe Fluent Icons のグリフで場を持たせる。解決は <see cref="FileIconCache"/> に委ね、ファイル一覧が拡張子ごとに貯めたアイコンをそのまま使い回す。一覧の行は仮想化で使い回されるため、解決を待つ間に別の項目へ差し替わったら、遅れて届いたアイコンは捨てる。
/// </summary>
public sealed partial class DiffFileIcon : UserControl
{
	/// <summary>
	/// <see cref="Entry"/> の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty EntryProperty =
		DependencyProperty.Register(nameof(Entry), typeof(DiffFileEntry), typeof(DiffFileIcon), new PropertyMetadata(null, OnEntryChanged));

	/// <summary>
	/// アイコンを表示する対象の差分ファイル。
	/// </summary>
	public DiffFileEntry? Entry
	{
		get => (DiffFileEntry?)GetValue(EntryProperty);
		set => SetValue(EntryProperty, value);
	}

	/// <summary>
	/// アイコンの解決と貯蔵を担う、アプリ全体で共有するキャッシュ。
	/// </summary>
	private static FileIconCache Cache => App.Services.GetRequiredService<FileIconCache>();

	public DiffFileIcon()
	{
		InitializeComponent();
	}




	/// <summary>
	/// 対象の差分ファイルが差し替わったとき、アイコンを引き直す。
	/// </summary>
	private static void OnEntryChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		((DiffFileIcon)d).Update();
	}




	/// <summary>
	/// 置き石のグリフへ一旦戻したうえで、対象の拡張子のアイコンを引き直す。改名では改名後のパスの拡張子を用いる。解決を待つ間に行が別の項目へ使い回されていたら、届いたアイコンは捨てる。
	/// </summary>
	private async void Update()
	{
		var entry = Entry;

		IconImage.Source = null;
		IconImage.Visibility = Visibility.Collapsed;
		FallbackIcon.Visibility = Visibility.Visible;

		if (entry is null)
		{
			return;
		}

		var source = await Cache.GetByExtensionAsync(entry.Path);
		if (source is null || !ReferenceEquals(Entry, entry))
		{
			return;
		}

		IconImage.Source = source;
		IconImage.Visibility = Visibility.Visible;
		FallbackIcon.Visibility = Visibility.Collapsed;
	}
}
