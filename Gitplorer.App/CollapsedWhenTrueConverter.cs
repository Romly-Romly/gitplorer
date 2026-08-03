// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace Gitplorer_App;

/// <summary>
/// 真のとき要素を畳み(Collapsed)、偽のとき表示する(Visible)ように bool を可視性へ変換する。コミットログのグループ見出しで、WIP グループのときだけ見出しを描かないために用いる。
/// </summary>
public sealed class CollapsedWhenTrueConverter : IValueConverter
{
	/// <summary>
	/// bool を可視性へ変換する。true なら <see cref="Visibility.Collapsed"/>、それ以外は <see cref="Visibility.Visible"/>。
	/// </summary>
	public object Convert(object value, Type targetType, object parameter, string language)
	{
		return value is bool flag && flag ? Visibility.Collapsed : Visibility.Visible;
	}




	/// <summary>
	/// 逆変換は用いないため対応しない。
	/// </summary>
	public object ConvertBack(object value, Type targetType, object parameter, string language)
	{
		throw new NotSupportedException();
	}
}
