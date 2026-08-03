// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;
using System.Text;

namespace Gitplorer_App.Interop;

/// <summary>
/// ファイルのコピー・切り取りをクリップボード経由でやり取りするための Win32 宣言。ファイルの一覧は CF_HDROP 形式で、コピーか切り取りかは「Preferred DropEffect」形式で載せる約束になっており、エクスプローラーもこの二つでファイルを受け渡す。
/// </summary>
internal static class ShellClipboardNativeMethods
{
	/// <summary>ファイルの一覧を載せるクリップボード形式。値は DROPFILES 構造体に続けてヌル文字区切りのパス列を並べ、末尾をヌル文字2つで閉じたもの。</summary>
	public const uint CF_HDROP = 15;

	/// <summary>「Preferred DropEffect」形式が持つ、コピーを表す値。</summary>
	public const uint DROPEFFECT_COPY = 1;

	/// <summary>「Preferred DropEffect」形式が持つ、移動(切り取り)を表す値。</summary>
	public const uint DROPEFFECT_MOVE = 2;

	/// <summary>移動可能なメモリブロックとして確保する。クリップボードへ渡すメモリはこの種別で確保する約束。</summary>
	public const uint GMEM_MOVEABLE = 0x0002;

	/// <summary>DROPFILES 構造体のバイト長。パス列はこの位置から始まる。DWORD(4) + POINT(8) + BOOL(4) + BOOL(4) の合計。</summary>
	public const int DropFilesHeaderSize = 20;

	/// <summary>
	/// クリップボードを開いて、以降の読み書きの対象にする。使い終えたら <see cref="CloseClipboard"/> で閉じる。
	/// </summary>
	/// <param name="hWndNewOwner">クリップボードを開くウィンドウ。</param>
	/// <returns>開けたら true。</returns>
	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool OpenClipboard(IntPtr hWndNewOwner);

	/// <summary>
	/// クリップボードを閉じる。
	/// </summary>
	/// <returns>閉じられたら true。</returns>
	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool CloseClipboard();

	/// <summary>
	/// クリップボードの中身を空にし、所有権を現在の開き手へ移す。新たな内容を載せる前に呼ぶ。
	/// </summary>
	/// <returns>空にできたら true。</returns>
	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool EmptyClipboard();

	/// <summary>
	/// 指定形式の内容をクリップボードへ載せる。成功するとメモリの所有権はシステムへ移るため、呼び出し側はそのメモリを解放しない。
	/// </summary>
	/// <param name="uFormat">クリップボード形式。</param>
	/// <param name="hMem">載せる内容を持つメモリ。</param>
	/// <returns>載せられたら <paramref name="hMem"/>、失敗したら <see cref="IntPtr.Zero"/>。</returns>
	[DllImport("user32.dll", SetLastError = true)]
	public static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

	/// <summary>
	/// 指定形式の内容をクリップボードから取り出す。返るメモリはシステムの持ち物のため、解放しない。
	/// </summary>
	/// <param name="uFormat">クリップボード形式。</param>
	/// <returns>内容を持つメモリ。その形式が無ければ <see cref="IntPtr.Zero"/>。</returns>
	[DllImport("user32.dll", SetLastError = true)]
	public static extern IntPtr GetClipboardData(uint uFormat);

	/// <summary>
	/// 指定形式の内容がクリップボードに載っているかを、クリップボードを開かずに調べる。
	/// </summary>
	/// <param name="format">クリップボード形式。</param>
	/// <returns>載っていれば true。</returns>
	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool IsClipboardFormatAvailable(uint format);

	/// <summary>
	/// 名前付きのクリップボード形式を登録し、その形式番号を得る。同じ名前は毎回同じ番号を返すため、「Preferred DropEffect」の番号取得に用いる。
	/// </summary>
	/// <param name="lpszFormat">形式の名前。</param>
	/// <returns>形式番号。</returns>
	[DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
	public static extern uint RegisterClipboardFormat(string lpszFormat);

	/// <summary>
	/// メモリブロックを確保する。
	/// </summary>
	/// <param name="uFlags">確保の仕方。</param>
	/// <param name="dwBytes">確保するバイト数。</param>
	/// <returns>確保したメモリ。失敗したら <see cref="IntPtr.Zero"/>。</returns>
	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

	/// <summary>
	/// メモリブロックを固定して、その先頭ポインタを得る。読み書きの前後で <see cref="GlobalUnlock"/> と対にする。
	/// </summary>
	/// <param name="hMem">対象のメモリ。</param>
	/// <returns>先頭ポインタ。失敗したら <see cref="IntPtr.Zero"/>。</returns>
	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern IntPtr GlobalLock(IntPtr hMem);

	/// <summary>
	/// <see cref="GlobalLock"/> による固定を解く。
	/// </summary>
	/// <param name="hMem">対象のメモリ。</param>
	/// <returns>固定回数が残っていれば true。</returns>
	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GlobalUnlock(IntPtr hMem);

	/// <summary>
	/// メモリブロックを解放する。クリップボードへ載せる前に失敗した場合の後始末に用いる。
	/// </summary>
	/// <param name="hMem">解放するメモリ。</param>
	/// <returns>解放できたら <see cref="IntPtr.Zero"/>。</returns>
	[DllImport("kernel32.dll", SetLastError = true)]
	public static extern IntPtr GlobalFree(IntPtr hMem);

	/// <summary>
	/// CF_HDROP のメモリから、収められたファイルの数や個々のパスを取り出す。<paramref name="iFile"/> に 0xFFFFFFFF を渡すと件数を、個々の番号を渡すとそのパスを返す。<paramref name="lpszFile"/> に null を渡すと、書き込みは行わず必要な文字数(終端のヌル文字を除く)を返す。
	/// </summary>
	/// <param name="hDrop">CF_HDROP のメモリ。</param>
	/// <param name="iFile">取り出す項目の番号、または件数を問うときは 0xFFFFFFFF。</param>
	/// <param name="lpszFile">パスの書き込み先。長さを問うときは null。</param>
	/// <param name="cch">書き込み先の文字数。</param>
	/// <returns>問い合わせの内容に応じた件数・文字数、または書き込んだ文字数。</returns>
	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	public static extern uint DragQueryFile(IntPtr hDrop, uint iFile, StringBuilder? lpszFile, uint cch);
}
