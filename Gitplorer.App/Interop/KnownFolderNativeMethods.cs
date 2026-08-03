// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;

namespace Gitplorer_App.Interop;

/// <summary>
/// OS があらかじめ用意しているフォルダー(既知フォルダー)の在り処を引くための Win32 宣言。既知フォルダーは GUID で識別し、実際のパスはユーザーの設定や OneDrive の同期で移されうるため、決め打ちせず SHGetKnownFolderPath で引く。
/// </summary>
internal static partial class KnownFolderNativeMethods
{
	/// <summary>ユーザーのプロファイルフォルダー。</summary>
	public static readonly Guid FOLDERID_Profile = new("5E6C858F-0E22-4760-9AFE-EA3317B67173");

	/// <summary>デスクトップ。</summary>
	public static readonly Guid FOLDERID_Desktop = new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641");

	/// <summary>ダウンロード。</summary>
	public static readonly Guid FOLDERID_Downloads = new("374DE290-123F-4565-9164-39C4925E467B");

	/// <summary>ドキュメント。</summary>
	public static readonly Guid FOLDERID_Documents = new("FDD39AD0-238F-46AF-ADB4-6C85480369C7");

	/// <summary>ピクチャ。</summary>
	public static readonly Guid FOLDERID_Pictures = new("33E28130-4E1E-4676-835A-98395C3BC3BB");

	/// <summary>ミュージック。</summary>
	public static readonly Guid FOLDERID_Music = new("4BD8D571-6D19-48D3-BE97-422220080E43");

	/// <summary>ビデオ。</summary>
	public static readonly Guid FOLDERID_Videos = new("18989B1D-99B5-455B-841C-AB7C74E4DDFC");

	/// <summary>
	/// 既知フォルダーの現在の在り処を引く。返る文字列は COM のタスクメモリに確保されるため、使い終えたら CoTaskMemFree(<see cref="Marshal.FreeCoTaskMem"/>) で解放する。
	/// </summary>
	/// <param name="rfid">引く既知フォルダーの識別子。</param>
	/// <param name="dwFlags">引き方の指定。既定でよいため 0 を渡すと、実在を確かめたうえでパスが返る。</param>
	/// <param name="hToken">対象とするユーザーのアクセストークン。現在のユーザーでよければ IntPtr.Zero を渡す。</param>
	/// <param name="ppszPath">パス文字列の受け皿。</param>
	/// <returns>引けたら S_OK(0)。用意されていない・在り処を確かめられない場合は失敗を表す値。</returns>
	[LibraryImport("shell32.dll")]
	public static partial int SHGetKnownFolderPath(in Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);
}
