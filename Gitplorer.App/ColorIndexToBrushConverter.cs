// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer_App.Controls;
using Microsoft.UI.Xaml.Data;

namespace Gitplorer_App;

/// <summary>
/// グラフの色番号を、その番号に対応するレーンの色ブラシへ変換する。コミットに付くブランチの札の縁取り・アイコン・文字を、指すコミットの節点と同じレーンの色で塗るのに用いる。色の対応は <see cref="GraphPalette"/> を引き、グラフの線・節点と同じ表を共有して色をぴたりと揃える。
/// </summary>
public sealed class ColorIndexToBrushConverter : IValueConverter
{
	/// <summary>
	/// 色番号をレーンの色ブラシへ変換する。整数でない値が来たときは先頭の色を返す。
	/// </summary>
	public object Convert(object value, Type targetType, object parameter, string language)
	{
		return GraphPalette.BrushFor(value is int index ? index : 0);
	}


	/// <summary>
	/// 逆変換は用いないため対応しない。
	/// </summary>
	public object ConvertBack(object value, Type targetType, object parameter, string language)
	{
		throw new NotSupportedException();
	}
}
