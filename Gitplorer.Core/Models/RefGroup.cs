// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Collections.ObjectModel;
using Gitplorer.Core.Helpers;

namespace Gitplorer.Core.Models;

/// <summary>
/// 参照ピッカーの一覧を種別で束ねた 1 つのグループ。「ブランチ」「リモート」「タグ」の見出し付きで ListView のグループ表示に渡す単位となる。
/// </summary>
public sealed class RefGroup : ObservableCollection<RepoRefItem>
{
	/// <summary>
	/// 指定した見出しで、渡した参照を収めたグループを作る。
	/// </summary>
	/// <param name="title">グループ見出しに表示する文言。</param>
	/// <param name="items">このグループに収める参照。</param>
	public RefGroup(string title, IEnumerable<RepoRefItem> items) : base(items)
	{
		Title = title;
	}

	/// <summary>
	/// このグループの見出しに表示する文言。「ブランチ」「リモート」「タグ」など。
	/// </summary>
	public string Title { get; }

	/// <summary>
	/// グループ見出しに件数として表示する文字列。要素をすべて加え終えてから表示するため、その時点の件数で確定する。
	/// </summary>
	public string CountText => CoreLoc.Format("CountItems", Count);
}
