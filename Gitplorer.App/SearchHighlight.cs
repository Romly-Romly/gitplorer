// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace Gitplorer_App;

/// <summary>
/// ファイル一覧の名前に、検索語へ一致した箇所のハイライトを添える付加プロパティ。名前の文字列(<see cref="SourceTextProperty"/>)と検索語(<see cref="QueryProperty"/>)を <see cref="TextBlock"/> へ束縛しておくと、一致した文字の範囲を <see cref="TextBlock.TextHighlighters"/> で塗り分ける。塗りはブラシを指定せず既定のアクセント色に委ねるため、明暗どちらのテーマでも見分けやすい強調になる。一致範囲の算出は <see cref="FileNameFilter"/> に委ね、ここでは塗る仕事だけを担う。名前そのものは <see cref="TextBlock.Text"/> の束縛に任せ、この付加プロパティは重ねる強調だけを差し替える。
/// </summary>
public static class SearchHighlight
{
	/// <summary>
	/// ハイライト対象の元の文字列(ファイル名)。行の再利用で名前が変わったときにも塗り直せるよう、名前を束縛して変化を拾う。
	/// </summary>
	public static readonly DependencyProperty SourceTextProperty = DependencyProperty.RegisterAttached(
		"SourceText", typeof(string), typeof(SearchHighlight), new PropertyMetadata(null, OnHighlightInputChanged));

	/// <summary>
	/// 検索語。空のときはハイライトを外して素の表示へ戻す。
	/// </summary>
	public static readonly DependencyProperty QueryProperty = DependencyProperty.RegisterAttached(
		"Query", typeof(string), typeof(SearchHighlight), new PropertyMetadata(null, OnHighlightInputChanged));

	public static string GetSourceText(DependencyObject element)
	{
		return (string)element.GetValue(SourceTextProperty);
	}




	public static void SetSourceText(DependencyObject element, string value)
	{
		element.SetValue(SourceTextProperty, value);
	}




	public static string GetQuery(DependencyObject element)
	{
		return (string)element.GetValue(QueryProperty);
	}




	public static void SetQuery(DependencyObject element, string value)
	{
		element.SetValue(QueryProperty, value);
	}




	/// <summary>
	/// 元の文字列か検索語のどちらかが変わったとき、対象の <see cref="TextBlock"/> のハイライトを塗り直す。
	/// </summary>
	private static void OnHighlightInputChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		if (d is TextBlock textBlock)
		{
			Apply(textBlock);
		}
	}




	/// <summary>
	/// 現在の元の文字列と検索語から、一致した文字の範囲を <see cref="TextBlock.TextHighlighters"/> へ反映する。まず前回の強調を外し、検索語が空・元の文字列が空・一致無しのいずれかなら素の表示のままにする。一致があれば、その範囲を強調する <see cref="TextHighlighter"/> を 1 つ載せる。塗り色はブラシを指定せず既定(アクセント色)に委ねる。
	/// </summary>
	/// <param name="textBlock">ハイライトを塗り直す対象。</param>
	private static void Apply(TextBlock textBlock)
	{
		textBlock.TextHighlighters.Clear();

		var text = GetSourceText(textBlock) ?? string.Empty;
		var query = GetQuery(textBlock) ?? string.Empty;
		if (text.Length == 0 || query.Length == 0)
		{
			return;
		}

		var spans = FileNameFilter.HighlightSpans(text, query);
		if (spans.Count == 0)
		{
			return;
		}

		var highlighter = new TextHighlighter();
		foreach (var span in spans)
		{
			highlighter.Ranges.Add(new TextRange { StartIndex = span.Start, Length = span.Length });
		}

		textBlock.TextHighlighters.Add(highlighter);
	}
}
