// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Gitplorer_App;

/// <summary>
/// 変更種別(<see cref="DiffChangeKind"/>)を、変更ファイル一覧の状態記号に用いる色ブラシへ変換する。追加は緑、削除・競合は赤、内容変更・種別変更は橙、改名・コピーは青で塗る。いずれの記号も明暗どちらのテーマの地色でも読めるよう選んだ固定色を用いる。
/// </summary>
public sealed class ChangeKindToBrushConverter : IValueConverter
{
	/// <summary>
	/// 追加を表す緑のブラシ。
	/// </summary>
	private static readonly Brush AddedBrush = new SolidColorBrush(Color.FromArgb(255, 0x2E, 0xA0, 0x43));

	/// <summary>
	/// 削除・競合を表す赤のブラシ。
	/// </summary>
	private static readonly Brush DeletedBrush = new SolidColorBrush(Color.FromArgb(255, 0xD1, 0x34, 0x38));

	/// <summary>
	/// 内容変更・種別変更を表す橙のブラシ。
	/// </summary>
	private static readonly Brush ModifiedBrush = new SolidColorBrush(Color.FromArgb(255, 0xC7, 0x77, 0x00));

	/// <summary>
	/// 改名・コピーを表す青のブラシ。
	/// </summary>
	private static readonly Brush RenamedBrush = new SolidColorBrush(Color.FromArgb(255, 0x2B, 0x88, 0xD8));

	/// <summary>
	/// 種別を判定できないときに退避する灰色のブラシ。
	/// </summary>
	private static readonly Brush NeutralBrush = new SolidColorBrush(Color.FromArgb(255, 0x80, 0x80, 0x80));

	/// <summary>
	/// 変更種別を状態記号の色ブラシへ変換する。種別を判定できないときは灰色を返す。
	/// </summary>
	public object Convert(object value, Type targetType, object parameter, string language)
	{
		return value is DiffChangeKind kind
			? kind switch
			{
				DiffChangeKind.Added => AddedBrush,
				DiffChangeKind.Deleted => DeletedBrush,
				DiffChangeKind.Conflicted => DeletedBrush,
				DiffChangeKind.Renamed => RenamedBrush,
				DiffChangeKind.Copied => RenamedBrush,
				DiffChangeKind.Modified => ModifiedBrush,
				DiffChangeKind.TypeChanged => ModifiedBrush,
				_ => NeutralBrush,
			}
			: NeutralBrush;
	}


	/// <summary>
	/// 逆変換は用いないため対応しない。
	/// </summary>
	public object ConvertBack(object value, Type targetType, object parameter, string language)
	{
		throw new NotSupportedException();
	}
}
