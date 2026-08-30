// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Microsoft.Windows.ApplicationModel.Resources;

namespace Gitplorer_App.Helpers;

/// <summary>
/// コードで組み立てる文字列をリソース(resw)から引くための薄いラッパー。
/// </summary>
/// <remarks>
/// XAML 上の文字列は x:Uid でリソースを直接参照するため、ここが扱うのはコードから引く分(ダイアログの文言・タイトルバーの見出し等)だけ。
/// <see cref="ResourceLoader"/> は生成にコストがあるため一度だけ作って使い回す。非パッケージアプリでは WinRT 版ではなく WinAppSDK 版の <see cref="ResourceLoader"/> を使う。
/// ここが返すのはアプリが定めた表示言語の文字列だけで、別の言語を併せて引くことはできない。表示言語と英語の双方を同時に要する文言は <see cref="Gitplorer.Core.Helpers.CoreLoc"/> の側に置く。
/// </remarks>
public static class Loc
{
	private static readonly ResourceLoader loader = new();




	/// <summary>
	/// 指定したキーの文字列を返す。
	/// </summary>
	/// <param name="key">resw のキー。</param>
	/// <returns>現在の表示言語での文字列。</returns>
	public static string Get(string key)
	{
		return loader.GetString(key);
	}
}
