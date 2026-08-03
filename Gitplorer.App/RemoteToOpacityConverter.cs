// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Microsoft.UI.Xaml.Data;

namespace Gitplorer_App;

/// <summary>
/// リモート追跡枝かどうかを、ブランチの札の不透明度へ変換する。リモートの枝はローカルの枝より控えめに見せるため薄く描き、ローカルの枝は不透明で描く。レーンの色は保ったまま濃淡だけで別を示す。
/// </summary>
public sealed class RemoteToOpacityConverter : IValueConverter
{
	/// <summary>
	/// リモートの枝を薄く見せる不透明度。
	/// </summary>
	private const double RemoteOpacity = 0.65;

	/// <summary>
	/// リモートなら薄く、そうでなければ不透明を返す。真偽値でない値が来たときは不透明を返す。
	/// </summary>
	public object Convert(object value, Type targetType, object parameter, string language)
	{
		return value is true ? RemoteOpacity : 1.0;
	}


	/// <summary>
	/// 逆変換は用いないため対応しない。
	/// </summary>
	public object ConvertBack(object value, Type targetType, object parameter, string language)
	{
		throw new NotSupportedException();
	}
}
