// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer_App.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App.Controls;

/// <summary>
/// 場所ペインの項目アイコン。既知フォルダーはシェルがフォルダーごとに違うアイコンを見せるため、一般のフォルダーアイコンではなくそのフォルダー自身のアイコンを引いて表示する。届くまでの間と引けなかったときは Segoe Fluent Icons のグリフで場を持たせる。解決は <see cref="FileIconCache"/> に委ねる。
/// </summary>
public sealed partial class PlaceIcon : UserControl
{
	/// <summary>
	/// アイコンを表示する領域の一辺の論理寸法(DIP)。実際に引く画素寸法はこれに表示先の拡大率を掛けて決める。
	/// </summary>
	private const double LogicalSize = 16;

	/// <summary>
	/// <see cref="FullPath"/> の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty FullPathProperty =
		DependencyProperty.Register(nameof(FullPath), typeof(string), typeof(PlaceIcon), new PropertyMetadata(null, OnFullPathChanged));

	/// <summary>
	/// アイコンを表示する対象のフォルダーのフルパス。
	/// </summary>
	public string? FullPath
	{
		get => (string?)GetValue(FullPathProperty);
		set => SetValue(FullPathProperty, value);
	}

	/// <summary>
	/// 引き直しの世代番号。引き直しを始めるたびに進め、解決を待つ間にさらに新しい引き直しが始まっていたら、遅れて届いた結果を捨てるために用いる。
	/// </summary>
	private int updateVersion;

	/// <summary>
	/// アイコンの解決と貯蔵を担う、アプリ全体で共有するキャッシュ。
	/// </summary>
	private static FileIconCache Cache => App.Services.GetRequiredService<FileIconCache>();

	public PlaceIcon()
	{
		InitializeComponent();

		// 実体化の直後は表示先の拡大率(XamlRoot)がまだ得られないことがあるため、ツリーへ載った時点で引き直し、正しい画素寸法のアイコンに揃える。
		Loaded += (_, _) => Update();
	}




	/// <summary>
	/// 対象のフォルダーが差し替わったとき、アイコンを引き直す。
	/// </summary>
	private static void OnFullPathChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		((PlaceIcon)d).Update();
	}




	/// <summary>
	/// 置き石のグリフへ一旦戻したうえで、対象のアイコンを引き直す。解決を待つ間に対象が差し替わったり、より新しい引き直しが始まっていたら、届いたアイコンは捨てる。
	/// </summary>
	private async void Update()
	{
		var version = ++updateVersion;
		var path = FullPath;

		IconImage.Source = null;
		IconImage.Visibility = Visibility.Collapsed;
		FallbackIcon.Visibility = Visibility.Visible;

		if (string.IsNullOrEmpty(path))
		{
			return;
		}

		var scale = XamlRoot?.RasterizationScale ?? 1.0;
		var source = await Cache.GetForPathAsync(path, true, (int)Math.Round(LogicalSize * scale));
		if (source is null || version != updateVersion)
		{
			return;
		}

		IconImage.Source = source;
		IconImage.Visibility = Visibility.Visible;
		FallbackIcon.Visibility = Visibility.Collapsed;
	}
}
