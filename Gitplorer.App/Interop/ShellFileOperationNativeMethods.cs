// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;

namespace Gitplorer_App.Interop;

/// <summary>
/// ファイルの削除をシェルへ委ねるための Win32 宣言。項目をごみ箱へ送るまでに使う。
/// </summary>
internal static class ShellFileOperationNativeMethods
{
	/// <summary>操作の種類: 移動。<see cref="SHFILEOPSTRUCT.pFrom"/> の項目を <see cref="SHFILEOPSTRUCT.pTo"/> のフォルダーへ移す。</summary>
	public const uint FO_MOVE = 0x0001;

	/// <summary>操作の種類: コピー。<see cref="SHFILEOPSTRUCT.pFrom"/> の項目を <see cref="SHFILEOPSTRUCT.pTo"/> のフォルダーへ複製する。</summary>
	public const uint FO_COPY = 0x0002;

	/// <summary>操作の種類: 削除。</summary>
	public const uint FO_DELETE = 0x0003;

	/// <summary>削除した項目をごみ箱へ入れ、OS の側から元へ戻せるようにする。</summary>
	public const ushort FOF_ALLOWUNDO = 0x0040;

	/// <summary>削除の可否をシェルに問わせない。可否はアプリ側のダイアログで確かめるため。</summary>
	public const ushort FOF_NOCONFIRMATION = 0x0010;

	/// <summary>ごみ箱へ入れられず完全削除になる場合は、<see cref="FOF_NOCONFIRMATION"/> があってもその旨をシェルに確かめさせる。ネットワーク上の項目やごみ箱に収まらない大きさの項目が、戻せる約束のまま黙って消えるのを防ぐ。</summary>
	public const ushort FOF_WANTNUKEWARNING = 0x4000;

	/// <summary>コピー・移動の宛先フォルダーが存在しないとき、その作成の可否をシェルに問わせず黙って作る。</summary>
	public const ushort FOF_NOCONFIRMMKDIR = 0x0200;

	/// <summary>宛先に同名の項目があるとき、上書きの確認をせず、自動で別名(「 - コピー」など、OS のロケールに従う)を付けて複製する。</summary>
	public const ushort FOF_RENAMEONCOLLISION = 0x0008;

	/// <summary>
	/// シェルにファイル操作を行わせる。
	/// </summary>
	/// <param name="fileOp">操作の内容。</param>
	/// <returns>操作できたら 0。</returns>
	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	public static extern int SHFileOperation(ref SHFILEOPSTRUCT fileOp);
}

/// <summary>
/// <see cref="ShellFileOperationNativeMethods.SHFileOperation"/> へ渡す操作の内容。shellapi.h がこの構造体をバイト単位に詰めるのは 32 ビットのときだけ(pshpack1.h の取り込みが _WIN64 で外れる)で、64 ビットでは既定のアラインメントに従う。このアプリは x64 のみを対象とするため、こちらも詰めずに宣言を合わせる。詰めるとポインタの位置が 4 バイトずれ、シェルが別の場所をパスとして読んでアクセス違反になる。
/// </summary>
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct SHFILEOPSTRUCT
{
	/// <summary>シェルが出す確認・進捗・エラーのダイアログの親にするウィンドウ。</summary>
	public IntPtr hwnd;

	/// <summary>操作の種類。</summary>
	public uint wFunc;

	/// <summary>操作の対象。ヌル文字区切りで複数を並べ、末尾をヌル文字2つで閉じる。</summary>
	public string pFrom;

	/// <summary>操作の宛先。削除では使わない。</summary>
	public string? pTo;

	/// <summary>操作の細かな指定。</summary>
	public ushort fFlags;

	/// <summary>利用者が確認を取り消すなどして操作が中断されたかどうか。</summary>
	[MarshalAs(UnmanagedType.Bool)]
	public bool fAnyOperationsAborted;

	/// <summary>操作前後の名前の対応表。求めたときだけ返る。</summary>
	public IntPtr hNameMappings;

	/// <summary>進捗ダイアログの表題。</summary>
	public string? lpszProgressTitle;
}
