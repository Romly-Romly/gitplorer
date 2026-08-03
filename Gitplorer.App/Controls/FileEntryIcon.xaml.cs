// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.ComponentModel;
using Gitplorer.Core.Models;
using Gitplorer_App.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App.Controls;

/// <summary>
/// ファイル一覧の項目アイコン。OS が割り当てた関連付けアイコンを表示し、それが届くまでの間と引けなかったときは Segoe Fluent Icons のグリフで場を持たせる。解決は <see cref="FileIconCache"/> に委ねる。一覧の行は仮想化で使い回されるため、解決を待つ間に別の項目へ差し替わったら、遅れて届いたアイコンは捨てる。
/// </summary>
public sealed partial class FileEntryIcon : UserControl
{
	/// <summary>
	/// フォルダーの置き石に使うグリフ。
	/// </summary>
	private const string FolderGlyph = "";

	/// <summary>
	/// ファイルの置き石に使うグリフ。
	/// </summary>
	private const string FileGlyph = "";

	/// <summary>
	/// <see cref="Entry"/> の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty EntryProperty =
		DependencyProperty.Register(nameof(Entry), typeof(FileSystemEntryBase), typeof(FileEntryIcon), new PropertyMetadata(null, OnEntryChanged));

	/// <summary>
	/// アイコンを表示する対象の項目。
	/// </summary>
	public FileSystemEntryBase? Entry
	{
		get => (FileSystemEntryBase?)GetValue(EntryProperty);
		set => SetValue(EntryProperty, value);
	}

	/// <summary>
	/// アイコンの解決と貯蔵を担う、アプリ全体で共有するキャッシュ。
	/// </summary>
	private static FileIconCache Cache => App.Services.GetRequiredService<FileIconCache>();

	public FileEntryIcon()
	{
		InitializeComponent();
	}




	/// <summary>
	/// 対象の項目が差し替わったとき、改名に追随するための監視を張り替え、アイコンを引き直す。
	/// </summary>
	private static void OnEntryChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		var icon = (FileEntryIcon)d;
		if (e.OldValue is FileSystemEntryBase previous)
		{
			previous.PropertyChanged -= icon.OnEntryPropertyChanged;
		}

		if (e.NewValue is FileSystemEntryBase current)
		{
			current.PropertyChanged += icon.OnEntryPropertyChanged;
		}

		icon.Update();
	}




	/// <summary>
	/// 改名でパスが変われば拡張子ごとアイコンが変わりうるため、引き直す。
	/// </summary>
	private void OnEntryPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(FileSystemEntryBase.FullPath))
		{
			Update();
		}
	}




	/// <summary>
	/// 置き石のグリフへ一旦戻したうえで、対象のアイコンを引き直す。解決を待つ間に行が別の項目へ使い回されていたら、届いたアイコンは捨てる。
	/// </summary>
	private async void Update()
	{
		var entry = Entry;

		IconImage.Source = null;
		IconImage.Visibility = Visibility.Collapsed;
		FallbackIcon.Glyph = entry is { IsDirectory: true } ? FolderGlyph : FileGlyph;
		FallbackIcon.Visibility = Visibility.Visible;

		if (entry is null)
		{
			return;
		}

		var source = await Cache.GetAsync(entry);
		if (source is null || !ReferenceEquals(Entry, entry))
		{
			return;
		}

		IconImage.Source = source;
		IconImage.Visibility = Visibility.Visible;
		FallbackIcon.Visibility = Visibility.Collapsed;
	}
}
