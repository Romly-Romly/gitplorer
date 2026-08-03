// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.ComponentModel;
using Gitplorer.Core.Models;
using Gitplorer_App.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Gitplorer_App.Controls;

/// <summary>
/// サムネイル表示のタイルに出す縮小画像。シェルの縮小画像(作れない種類では関連付けアイコン)を表示し、それが届くまでの間と引けなかったときは Segoe Fluent Icons のグリフで場を持たせる。解決は <see cref="FileThumbnailCache"/> に委ねる。一覧のタイルは仮想化で使い回されるため、解決を待つ間に別の項目へ差し替わったり、同じ項目でも改名・読み直しで引き直しが始まっていたら、遅れて届いた縮小画像は捨てる。
/// </summary>
public sealed partial class FileThumbnail : UserControl
{
	/// <summary>
	/// 縮小画像を表示する領域の一辺の論理寸法(DIP)。実際に引く画素寸法はこれに表示先の拡大率を掛けて決める。
	/// </summary>
	private const double LogicalSize = 96;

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
		DependencyProperty.Register(nameof(Entry), typeof(FileSystemEntryBase), typeof(FileThumbnail), new PropertyMetadata(null, OnEntryChanged));

	/// <summary>
	/// 縮小画像を表示する対象の項目。
	/// </summary>
	public FileSystemEntryBase? Entry
	{
		get => (FileSystemEntryBase?)GetValue(EntryProperty);
		set => SetValue(EntryProperty, value);
	}

	/// <summary>
	/// 引き直しの世代番号。引き直しを始めるたびに進め、解決を待つ間にさらに新しい引き直しが始まっていたら、遅れて届いた結果を捨てるために用いる。
	/// </summary>
	private int updateVersion;

	/// <summary>
	/// 縮小画像の解決と貯蔵を担う、アプリ全体で共有するキャッシュ。
	/// </summary>
	private static FileThumbnailCache Cache => App.Services.GetRequiredService<FileThumbnailCache>();

	public FileThumbnail()
	{
		InitializeComponent();

		// 実体化の直後は表示先の拡大率(XamlRoot)がまだ得られないことがあるため、ツリーへ載った時点で引き直し、正しい画素寸法の縮小画像に揃える。
		Loaded += (_, _) => Update();
	}




	/// <summary>
	/// 対象の項目が差し替わったとき、改名・読み直しに追随するための監視を張り替え、縮小画像を引き直す。
	/// </summary>
	private static void OnEntryChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		var thumbnail = (FileThumbnail)d;
		if (e.OldValue is FileSystemEntryBase previous)
		{
			previous.PropertyChanged -= thumbnail.OnEntryPropertyChanged;
		}

		if (e.NewValue is FileSystemEntryBase current)
		{
			current.PropertyChanged += thumbnail.OnEntryPropertyChanged;
		}

		thumbnail.Update();
	}




	/// <summary>
	/// 改名でパスが変われば別物の縮小画像になり、読み直しで更新日時が変わればファイルの中身とともに縮小画像も変わりうるため、いずれも引き直す。
	/// </summary>
	private void OnEntryPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is nameof(FileSystemEntryBase.FullPath) or nameof(FileSystemEntry.Modified))
		{
			Update();
		}
	}




	/// <summary>
	/// 置き石のグリフへ一旦戻したうえで、対象の縮小画像を引き直す。解決を待つ間にタイルが別の項目へ使い回されたり、より新しい引き直しが始まっていたら、届いた縮小画像は捨てる。
	/// </summary>
	private async void Update()
	{
		var version = ++updateVersion;
		var entry = Entry;

		ThumbnailImage.Source = null;
		ThumbnailImage.Visibility = Visibility.Collapsed;
		FallbackIcon.Glyph = entry is { IsDirectory: true } ? FolderGlyph : FileGlyph;
		FallbackIcon.Visibility = Visibility.Visible;

		if (entry is null)
		{
			return;
		}

		var scale = XamlRoot?.RasterizationScale ?? 1.0;
		var pixelSize = (int)Math.Round(LogicalSize * scale);
		var source = await Cache.GetAsync(entry, pixelSize);
		if (source is null || version != updateVersion || !ReferenceEquals(Entry, entry))
		{
			return;
		}

		// 要求より小さい画素寸法で返ったもの(原寸が小さい画像など)は、枠まで拡大するとぼやけるため、物理画素を論理寸法へ換算した原寸で表示する。枠いっぱいの寸法で返ったものは枠に収める縮尺合わせに任せる。
		if (source is BitmapSource bitmap && bitmap.PixelWidth < pixelSize && bitmap.PixelHeight < pixelSize)
		{
			ThumbnailImage.Width = bitmap.PixelWidth / scale;
			ThumbnailImage.Height = bitmap.PixelHeight / scale;
		}
		else
		{
			ThumbnailImage.Width = double.NaN;
			ThumbnailImage.Height = double.NaN;
		}

		ThumbnailImage.Source = source;
		ThumbnailImage.Visibility = Visibility.Visible;
		FallbackIcon.Visibility = Visibility.Collapsed;
	}
}
