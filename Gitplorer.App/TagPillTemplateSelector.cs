// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App;

/// <summary>
/// タグの札(<see cref="TagRef"/>)を、注釈付きか軽量かで異なるテンプレートへ振り分ける。注釈付きは中身を持つ第一級オブジェクトとして塗りつぶした札で、軽量はコミットを指すだけのポインタとして中空の札で描き分けるために用いる。
/// </summary>
public sealed class TagPillTemplateSelector : DataTemplateSelector
{
	/// <summary>
	/// 注釈付きタグに用いるテンプレート。
	/// </summary>
	public DataTemplate? Annotated { get; set; }

	/// <summary>
	/// 軽量タグに用いるテンプレート。
	/// </summary>
	public DataTemplate? Lightweight { get; set; }

	/// <summary>
	/// タグの札を、注釈付きなら <see cref="Annotated"/>、それ以外は <see cref="Lightweight"/> のテンプレートへ振り分ける。
	/// </summary>
	/// <param name="item">振り分け対象のタグの札。</param>
	/// <returns>選んだテンプレート。</returns>
	protected override DataTemplate? SelectTemplateCore(object item)
	{
		return item is TagRef { IsAnnotated: true } ? Annotated : Lightweight;
	}










	/// <summary>
	/// 器を伴う呼び出しも、器に依らず同じ振り分けを行う。
	/// </summary>
	/// <param name="item">振り分け対象のタグの札。</param>
	/// <param name="container">札を載せる器。振り分けには用いない。</param>
	/// <returns>選んだテンプレート。</returns>
	protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container)
	{
		return SelectTemplateCore(item);
	}
}
