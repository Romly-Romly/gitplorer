// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Gitplorer_App.Controls;

/// <summary>
/// コミットグラフのレーンの色番号を実際の色へ対応付ける配色表。番号は要素数で巡回させて用いる。グラフの線・節点と、コミットに付くブランチの札が同じ表を引くことで、レーンと札の色をぴたりと揃える。明暗どちらのテーマでも見分けやすい中間調で揃える。
/// </summary>
public static class GraphPalette
{
	/// <summary>
	/// 色番号に対応付ける色の並び。番号はこの要素数で巡回させる。
	/// </summary>
	private static readonly Brush[] Palette =
	[
		CreateBrush(0x3B, 0x82, 0xF6),
		CreateBrush(0x22, 0xC5, 0x5E),
		CreateBrush(0xF5, 0x9E, 0x0B),
		CreateBrush(0xEF, 0x44, 0x44),
		CreateBrush(0xA8, 0x55, 0xF7),
		CreateBrush(0xEC, 0x48, 0x99),
		CreateBrush(0x14, 0xB8, 0xA6),
		CreateBrush(0xF9, 0x73, 0x16),
	];

	/// <summary>
	/// WIP 行から HEAD へ下ろすレーン(色番号が負)の色。未コミットの変更は仮のものであることを示すため、レーンの配色とは分けた控えめな灰色にする。明暗どちらのテーマでも見える中間調。
	/// </summary>
	private static readonly Brush WorkingTreeBrush = CreateBrush(0x9E, 0x9E, 0x9E);

	/// <summary>
	/// 色番号に対応する配色表の色を返す。負の番号は WIP 行から HEAD へ下ろすレーンの印(<see cref="Gitplorer.Core.Services.CommitGraphBuilder.WorkingTreeColorIndex"/>)であり、専用の灰色を返す。それ以外の番号は要素数で巡回させる。
	/// </summary>
	/// <param name="colorIndex">色を選ぶ色番号。</param>
	/// <returns>対応する色。</returns>
	public static Brush BrushFor(int colorIndex)
	{
		if (colorIndex < 0)
		{
			return WorkingTreeBrush;
		}

		return Palette[colorIndex % Palette.Length];
	}




	/// <summary>
	/// 不透明の単色ブラシを作る。配色表の各色を組み立てるのに用いる。
	/// </summary>
	/// <param name="r">赤成分。</param>
	/// <param name="g">緑成分。</param>
	/// <param name="b">青成分。</param>
	/// <returns>不透明の単色ブラシ。</returns>
	private static SolidColorBrush CreateBrush(byte r, byte g, byte b)
	{
		return new SolidColorBrush(Color.FromArgb(0xFF, r, g, b));
	}
}
