// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;
using Gitplorer.Core.Models;
using Gitplorer.Core.Services;
using Gitplorer_App.Interop;
using static Gitplorer_App.Interop.ShellIconNativeMethods;

namespace Gitplorer_App.Services;

/// <summary>
/// Windows の既知フォルダーを場所として引く <see cref="IPlacesProvider"/> の実装。在り処は SHGetKnownFolderPath で、表示名は SHGetFileInfo でシェルへ問い合わせる。どちらもユーザーの設定や表示言語で変わるため、パスも名前も決め打ちしない。ごみ箱は実体のあるフォルダーを持たずこの引き方に載らないため、ごみ箱自身の仕組みから在り処と名前を受け取る。
/// </summary>
public sealed class WindowsPlacesProvider : IPlacesProvider
{
	private readonly IRecycleBinFolder recycleBinFolder;

	/// <param name="recycleBinFolder">場所の一つとして並べるごみ箱の在り処と表示名を引くのに用いるサービス。</param>
	public WindowsPlacesProvider(IRecycleBinFolder recycleBinFolder)
	{
		this.recycleBinFolder = recycleBinFolder;
	}

	/// <summary>
	/// 場所ペインに並べる既知フォルダーと、その順。ユーザーフォルダーを頭に置き、その下に収まる場所をエクスプローラーと同じ顔ぶれで続ける。
	/// </summary>
	private static readonly Guid[] FolderIds =
	{
		KnownFolderNativeMethods.FOLDERID_Profile,
		KnownFolderNativeMethods.FOLDERID_Desktop,
		KnownFolderNativeMethods.FOLDERID_Downloads,
		KnownFolderNativeMethods.FOLDERID_Documents,
		KnownFolderNativeMethods.FOLDERID_Pictures,
		KnownFolderNativeMethods.FOLDERID_Music,
		KnownFolderNativeMethods.FOLDERID_Videos,
	};

	/// <inheritdoc />
	public IReadOnlyList<PlaceItem> GetPlaces()
	{
		var places = new List<PlaceItem>(FolderIds.Length);
		foreach (var id in FolderIds)
		{
			// 用意されていない場所や、在り処を確かめられない場所は、押しても行き先が無いため並べない。
			if (ResolvePath(id) is not string path)
			{
				continue;
			}

			places.Add(new PlaceItem(DisplayName(path), path));
		}

		// ごみ箱はユーザーフォルダーの下には収まらない別種の場所のため、既知フォルダーの並びの後ろへ添える。
		places.Add(new PlaceItem(recycleBinFolder.DisplayName, recycleBinFolder.Path));

		return places;
	}




	/// <summary>
	/// 既知フォルダーの現在の在り処を引く。
	/// </summary>
	/// <param name="id">引く既知フォルダーの識別子。</param>
	/// <returns>フォルダーのフルパス。引けなければ null。</returns>
	private static string? ResolvePath(Guid id)
	{
		if (KnownFolderNativeMethods.SHGetKnownFolderPath(in id, 0, IntPtr.Zero, out var buffer) != 0 || buffer == IntPtr.Zero)
		{
			return null;
		}

		try
		{
			var path = Marshal.PtrToStringUni(buffer);
			return string.IsNullOrEmpty(path) ? null : path;
		}
		finally
		{
			Marshal.FreeCoTaskMem(buffer);
		}
	}




	/// <summary>
	/// フォルダーの表示名をシェルへ問い合わせる。既知フォルダーはフォルダー名そのものとは別の、OS の表示言語に沿った名前を見せているため、パスの末端名では代用できない。問い合わせられなければ末端のフォルダー名で代用する。
	/// </summary>
	/// <param name="path">表示名を引くフォルダーのフルパス。</param>
	/// <returns>表示名。</returns>
	private static string DisplayName(string path)
	{
		SHFILEINFO info = default;
		if (SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_DISPLAYNAME) != IntPtr.Zero && info.szDisplayName.Length > 0)
		{
			return info.szDisplayName;
		}

		var name = Path.GetFileName(path);
		return name.Length == 0 ? path : name;
	}
}
