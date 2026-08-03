// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;
using System.Text;

namespace Gitplorer_App.Interop;

/// <summary>
/// MSIX アプリのアプリ実行エイリアスから、指し先の実行ファイルを読み解く。エイリアスは実体 0 バイトのリパースポイントで、指し先のパッケージや実行ファイルの在り処を文字列として抱えている。
/// </summary>
internal static class AppExecutionAlias
{
	/// <summary>アプリ実行エイリアスのリパースポイントを表すタグ(IO_REPARSE_TAG_APPEXECLINK)。</summary>
	private const uint AppExecLinkTag = 0x8000001B;

	/// <summary>読み書き・削除のいずれの共有も許してファイルを開く指定。</summary>
	private const uint ShareAll = 0x00000007;

	/// <summary>既存のファイルだけを開く指定(OPEN_EXISTING)。</summary>
	private const uint OpenExisting = 3;

	/// <summary>リパースポイントを指し先へ解決せず、リパースポイント自身を開く指定(FILE_FLAG_OPEN_REPARSE_POINT)。</summary>
	private const uint OpenReparsePoint = 0x00200000;

	/// <summary>リパースポイントの中身を読み出す操作コード(FSCTL_GET_REPARSE_POINT)。</summary>
	private const uint GetReparsePointCode = 0x000900A8;

	/// <summary>リパースポイントの中身の最大長(MAXIMUM_REPARSE_DATA_BUFFER_SIZE)。</summary>
	private const int MaximumReparseDataLength = 16 * 1024;

	/// <summary>リパースポイントの中身の先頭にある、共通見出し(タグ 4 バイト + 長さ 2 バイト + 予約 2 バイト)と版番号(4 バイト)の長さ。アプリ実行エイリアスではこの後ろに NUL 区切りの文字列群が続く。</summary>
	private const int AppExecLinkHeaderLength = 12;




	/// <summary>
	/// アプリ実行エイリアスの指し先の実行ファイルのフルパスを読み出す。
	/// </summary>
	/// <param name="path">エイリアスのフルパス。</param>
	/// <returns>指し先の実行ファイルのフルパス。アプリ実行エイリアスでない、または読み出せなければ null。</returns>
	public static string? ResolveTarget(string path)
	{
		var handle = CreateFile(path, 0, ShareAll, IntPtr.Zero, OpenExisting, OpenReparsePoint, IntPtr.Zero);
		if (handle == new IntPtr(-1))
		{
			return null;
		}

		try
		{
			var buffer = new byte[MaximumReparseDataLength];
			if (!DeviceIoControl(handle, GetReparsePointCode, IntPtr.Zero, 0, buffer, (uint)buffer.Length, out var returned, IntPtr.Zero))
			{
				return null;
			}

			if (returned <= AppExecLinkHeaderLength || BitConverter.ToUInt32(buffer, 0) != AppExecLinkTag)
			{
				return null;
			}

			// 見出しの後ろには、パッケージ ID・エントリポイント・実行ファイル・種別の順で NUL 区切りの文字列が並ぶ。3 番目が指し先の実行ファイルを表す。
			var text = Encoding.Unicode.GetString(buffer, AppExecLinkHeaderLength, (int)returned - AppExecLinkHeaderLength);
			var parts = text.Split('\0');
			return parts.Length >= 3 && parts[2].Length > 0 ? parts[2] : null;
		}
		finally
		{
			CloseHandle(handle);
		}
	}




	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern IntPtr CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool DeviceIoControl(IntPtr hDevice, uint dwIoControlCode, IntPtr lpInBuffer, uint nInBufferSize, [Out] byte[] lpOutBuffer, uint nOutBufferSize, out uint lpBytesReturned, IntPtr lpOverlapped);

	[DllImport("kernel32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool CloseHandle(IntPtr hObject);
}
