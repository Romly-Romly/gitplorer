// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App;

/// <summary>
/// コミットログの項目の器を、選べる行(コミット行・WIP 行)と、選べない行(末尾の行)とで選び分ける。末尾の行は差分を持たず選択の対象にならないため、選択やホバーの装飾を持たない器に載せ、行そのものではなく中の操作だけが目に留まるようにする。
/// </summary>
public sealed class CommitLogItemContainerStyleSelector : StyleSelector
{
	/// <summary>
	/// コミット行・WIP 行に用いる器のスタイル。
	/// </summary>
	public Style? Row { get; set; }

	/// <summary>
	/// コミットログ末尾の行に用いる器のスタイル。
	/// </summary>
	public Style? Footer { get; set; }




	/// <summary>
	/// 項目の型に応じて器のスタイルを選ぶ。<see cref="CommitLogFooter"/> なら <see cref="Footer"/>、それ以外は <see cref="Row"/>。
	/// </summary>
	protected override Style? SelectStyleCore(object item, DependencyObject container)
	{
		return item is CommitLogFooter ? Footer : Row;
	}
}
