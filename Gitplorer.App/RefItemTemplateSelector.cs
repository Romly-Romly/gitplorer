// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App;

/// <summary>
/// 参照ピッカーの行(<see cref="RepoRefItem"/>)を、ブランチかタグかで異なるテンプレートへ振り分ける。ブランチは git ブランチ形のアイコン、タグはタグ形のアイコンを添えて描き分けるために用いる。ローカルとリモートの見た目の差はブランチ側のテンプレート内で付けるため、ここでは区別しない。
/// </summary>
public sealed class RefItemTemplateSelector : DataTemplateSelector
{
	/// <summary>
	/// ブランチ(ローカル・リモート追跡枝)に用いるテンプレート。
	/// </summary>
	public DataTemplate? Branch { get; set; }

	/// <summary>
	/// タグに用いるテンプレート。
	/// </summary>
	public DataTemplate? Tag { get; set; }

	/// <summary>
	/// 参照の行を、タグなら <see cref="Tag"/>、それ以外は <see cref="Branch"/> のテンプレートへ振り分ける。
	/// </summary>
	/// <param name="item">振り分け対象の参照。</param>
	/// <returns>選んだテンプレート。</returns>
	protected override DataTemplate? SelectTemplateCore(object item)
	{
		return item is RepoRefItem { Kind: RepoRefKind.Tag } ? Tag : Branch;
	}




	/// <summary>
	/// 器を伴う呼び出しも、器に依らず同じ振り分けを行う。
	/// </summary>
	/// <param name="item">振り分け対象の参照。</param>
	/// <param name="container">行を載せる器。振り分けには用いない。</param>
	/// <returns>選んだテンプレート。</returns>
	protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container)
	{
		return SelectTemplateCore(item);
	}
}
