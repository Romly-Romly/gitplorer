// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App;

/// <summary>
/// 項目を、行としてもタイルとしても並べられる一覧。
/// タイルとして並べる間(<see cref="TileContainerStyle"/> が null でない間)は、項目の器を <see cref="GridViewItem"/> にする。
/// 選択した項目を囲む枠は、器が <see cref="GridViewItem"/> の時にだけ描かれ、<see cref="ListViewItem"/> ではテンプレートを差し替えても描かれないため。
/// </summary>
public sealed partial class TileListView : ListView
{
	/// <summary>
	/// タイルの器(<see cref="GridViewItem"/>)のスタイル。null なら、項目を行として並べ、器は <see cref="ListViewItem"/> になる。既定は null。
	/// 作成済みの器は変更しないので、変更した後に <see cref="ItemsControl.ItemsPanel"/> を差し替えて、器を作成し直させること。差し替えなければ、作成済みの器は変更の前の型のまま残る。
	/// null でない間は、<see cref="ItemsControl.ItemContainerStyle"/> を null にすること。<see cref="ListViewItem"/> を対象にしたスタイルが残っていると、<see cref="GridViewItem"/> へ適用できない。
	/// </summary>
	public Style? TileContainerStyle { get; set; }




	/// <summary>
	/// 項目の器を作成する。<see cref="TileContainerStyle"/> が null なら <see cref="ListViewItem"/> を、null でなければそのスタイルを持つ <see cref="GridViewItem"/> を返す。
	/// </summary>
	protected override DependencyObject GetContainerForItemOverride()
	{
		if (TileContainerStyle is null)
		{
			return base.GetContainerForItemOverride();
		}
		else
		{
			return new GridViewItem { Style = TileContainerStyle };
		}
	}
}
