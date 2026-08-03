// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App;

/// <summary>
/// ブランチの札(<see cref="BranchRef"/>)を、現在の枝(HEAD)かそれ以外かで異なるテンプレートへ振り分ける。HEAD の枝は今いる場所として塗りつぶした札で、それ以外は行き先を指すだけのポインタとして中空の札で描き分けるために用いる。塗り/中空の対比はタグの札(注釈付き/軽量)と同じ約束に従う。
/// </summary>
public sealed class BranchPillTemplateSelector : DataTemplateSelector
{
	/// <summary>
	/// 現在の枝(HEAD)に用いるテンプレート。
	/// </summary>
	public DataTemplate? Head { get; set; }

	/// <summary>
	/// HEAD 以外の枝に用いるテンプレート。
	/// </summary>
	public DataTemplate? Other { get; set; }

	/// <summary>
	/// ブランチの札を、現在の枝(HEAD)なら <see cref="Head"/>、それ以外は <see cref="Other"/> のテンプレートへ振り分ける。
	/// </summary>
	/// <param name="item">振り分け対象のブランチの札。</param>
	/// <returns>選んだテンプレート。</returns>
	protected override DataTemplate? SelectTemplateCore(object item)
	{
		return item is BranchRef { IsHead: true } ? Head : Other;
	}










	/// <summary>
	/// 器を伴う呼び出しも、器に依らず同じ振り分けを行う。
	/// </summary>
	/// <param name="item">振り分け対象のブランチの札。</param>
	/// <param name="container">札を載せる器。振り分けには用いない。</param>
	/// <returns>選んだテンプレート。</returns>
	protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container)
	{
		return SelectTemplateCore(item);
	}
}
