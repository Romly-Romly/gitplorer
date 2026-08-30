// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Globalization;
using System.Resources;

namespace Gitplorer.Core.Helpers;

/// <summary>
/// Core 層が組み立てる表示用文字列をリソース(resx)から引くための薄いラッパー。
/// </summary>
/// <remarks>
/// Core はプラットフォーム非依存を保つため、WinUI の resw(MRT) ではなく素の .NET の <see cref="ResourceManager"/> を用いる。中立リソース(Strings.resx)は英語で、日本語は Strings.ja.resx の衛星アセンブリから引く。どの言語を引くかは <see cref="CultureInfo.CurrentUICulture"/> に従うため、表示言語を固定するガワは起動時にそれを合わせる責務を持つ。
/// </remarks>
public static class CoreLoc
{
	private static readonly ResourceManager resourceManager = new("Gitplorer.Core.Resources.Strings", typeof(CoreLoc).Assembly);




	/// <summary>
	/// 指定したキーの文字列を返す。
	/// </summary>
	/// <param name="key">resx のキー。</param>
	/// <returns>現在の表示言語での文字列。キーが見つからないときは、欠落に気付けるようキーそのものを返す。</returns>
	public static string Get(string key)
	{
		return resourceManager.GetString(key, CultureInfo.CurrentUICulture) ?? key;
	}










	/// <summary>
	/// 指定したキーの英語の文字列を、現在の表示言語に依らず返す。中立リソース(Strings.resx)は英語のため、言語を問わない引き当てを頼めばそのまま英語が返る。表示言語の名前に英語の名前を併記し、英語での検索を効かせるために用いる。
	/// </summary>
	/// <param name="key">resx のキー。</param>
	/// <returns>英語での文字列。キーが見つからないときは、欠落に気付けるようキーそのものを返す。</returns>
	public static string GetEnglish(string key)
	{
		return resourceManager.GetString(key, CultureInfo.InvariantCulture) ?? key;
	}










	/// <summary>
	/// 指定したキーの文字列を書式として、引数を埋め込んだ文字列を返す。
	/// </summary>
	/// <param name="key">resx のキー。値は複合書式("{0}" 等)を含む。</param>
	/// <param name="args">書式へ埋め込む引数。</param>
	/// <returns>現在の表示言語で書式化した文字列。</returns>
	public static string Format(string key, params object?[] args)
	{
		return string.Format(CultureInfo.CurrentCulture, Get(key), args);
	}
}
