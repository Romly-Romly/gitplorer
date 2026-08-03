// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Globalization;

namespace Gitplorer.Core.Helpers;

/// <summary>
/// ファイル名・フォルダー名を数字順(natural sort)で比較する機能を提供する。
/// </summary>
/// <remarks>
/// 名前に含まれる数字の並びを桁ごとの文字としてではなく数値として比較するため、icon32 は icon256 より前に並ぶ。エクスプローラーや Finder の名前順と同じ挙動を狙ったもの。大文字小文字は区別せず、数字以外の部分は現在のカルチャの照合順序に従う。
/// </remarks>
public static class NaturalNameComparer
{
	/// <summary>
	/// 2つの名前を数字順で比較する。
	/// </summary>
	/// <param name="a">比較する名前。</param>
	/// <param name="b">比較する名前。</param>
	/// <returns>a が前に並ぶなら負、b が前に並ぶなら正、同順なら 0。</returns>
	public static int Compare(string? a, string? b)
	{
		return string.Compare(a, b, CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);
	}
}
