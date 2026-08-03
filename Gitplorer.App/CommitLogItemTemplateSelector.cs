// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App;

/// <summary>
/// コミットログの項目を、通常のコミット行、作業ツリーの WIP 行、読み込み済みの範囲の終わりを示す末尾の行とで、別々のテンプレートで描き分ける。項目の型で判別する。
/// </summary>
public sealed class CommitLogItemTemplateSelector : DataTemplateSelector
{
	/// <summary>
	/// 通常のコミット行に用いるテンプレート。
	/// </summary>
	public DataTemplate? Commit { get; set; }

	/// <summary>
	/// 作業ツリーの WIP 行に用いるテンプレート。
	/// </summary>
	public DataTemplate? WorkingTree { get; set; }

	/// <summary>
	/// コミットログ末尾の行に用いるテンプレート。
	/// </summary>
	public DataTemplate? Footer { get; set; }




	/// <summary>
	/// 項目の型に応じてテンプレートを選ぶ。<see cref="WorkingTreeEntry"/> なら <see cref="WorkingTree"/>、<see cref="CommitLogFooter"/> なら <see cref="Footer"/>、それ以外は <see cref="Commit"/>。
	/// </summary>
	protected override DataTemplate? SelectTemplateCore(object item)
	{
		return item switch
		{
			WorkingTreeEntry => WorkingTree,
			CommitLogFooter => Footer,
			_ => Commit,
		};
	}




	/// <summary>
	/// コンテナ付きの選択要求も、項目の型だけで判定する引数 1 つの選択へ委ねる。
	/// </summary>
	protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container)
	{
		return SelectTemplateCore(item);
	}
}
