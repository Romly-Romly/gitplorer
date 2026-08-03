// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;
using System.Text;

namespace Gitplorer_App.Interop;

/// <summary>
/// ファイルの関連付けをシェルへ問い合わせるための Win32 宣言。拡張子から、それを開く既定のアプリの表示名とアイコンの在り処を引くまでに使う。
/// </summary>
internal static class ShellAssocNativeMethods
{
	/// <summary>既定のアプリの表示名。</summary>
	public const uint ASSOCSTR_FRIENDLYAPPNAME = 4;

	/// <summary>
	/// 既定のアプリのアイコンの在り処。「パス,番号」の形で返るほか、MSIX で配られるアプリでは「@{パッケージ?ms-resource://...}」の形で返り、<see cref="SHLoadIndirectString"/> で実体の画像ファイルへ解決できる。実行ファイルのように、開く相手がファイル自身である種類では「%1」が返る。
	/// </summary>
	public const uint ASSOCSTR_APPICONREFERENCE = 23;

	/// <summary>
	/// 拡張子に紐付いた関連付けの情報を文字列として引く。
	/// </summary>
	/// <param name="flags">問い合わせ方の指定。既定でよいため 0 を渡す。</param>
	/// <param name="str">引きたい情報の種類。</param>
	/// <param name="pszAssoc">問い合わせる拡張子。先頭のピリオドを含める。</param>
	/// <param name="pszExtra">種類によって意味の変わる補助の指定。要らないため null を渡す。</param>
	/// <param name="pszOut">結果の受け皿。</param>
	/// <param name="pcchOut">受け皿の長さ。呼び出し後は書き込まれた長さが入る。</param>
	/// <returns>引けたら S_OK(0)。</returns>
	[DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
	public static extern int AssocQueryString(uint flags, uint str, string pszAssoc, string? pszExtra, StringBuilder pszOut, ref uint pcchOut);

	/// <summary>
	/// 「@{パッケージ?ms-resource://...}」の形で資源を指す文字列を解決する。画像の資源を指す場合は、画面の拡大率に見合う実体の画像ファイルのフルパスが返る。
	/// </summary>
	/// <param name="pszSource">解決する文字列。</param>
	/// <param name="pszOutBuf">結果の受け皿。</param>
	/// <param name="cchOutBuf">受け皿の長さ。</param>
	/// <param name="ppvReserved">予約。IntPtr.Zero を渡す。</param>
	/// <returns>解決できたら S_OK(0)。</returns>
	[DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
	public static extern int SHLoadIndirectString(string pszSource, StringBuilder pszOutBuf, uint cchOutBuf, IntPtr ppvReserved);
}
