// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Gitplorer.Core.Models;
using Gitplorer.Core.Services;
using Gitplorer_App.Interop;
using static Gitplorer_App.Interop.ShellIconNativeMethods;

namespace Gitplorer_App.Services;

/// <summary>
/// Windows のシェルから関連付けアイコンを引く <see cref="IFileIconProvider"/> の実装。一覧用の小アイコンは SHGetFileInfo で、寸法指定のアイコンは IShellItemImageFactory でハンドルを得て、その画素を BGRA8 で取り出す。自前のアイコンを抱えない種類では SHGFI_USEFILEATTRIBUTES を添え、実体を見ずに拡張子と属性だけでアイコンを決めさせる。一覧を開いた瞬間に大量の実体を舐めに行くと、取り外し中のメディアや応答しないネットワークドライブで待たされるため。
/// </summary>
public sealed class ShellFileIconProvider : IFileIconProvider
{
	/// <summary>
	/// 項目ごとに固有のアイコンを抱えうる拡張子。実行ファイルは自身のリソースに、ショートカットは指し示す先に、アイコンファイルは中身そのものにアイコンを持つため、種類ごとに使い回せない。
	/// </summary>
	private static readonly HashSet<string> PerItemExtensions = new(StringComparer.OrdinalIgnoreCase)
	{
		".exe", ".lnk", ".ico", ".url", ".scr", ".msc", ".cpl"
	};

	/// <summary>
	/// 拡張子だけからアイコンを引くときに、シェルへ渡す仮のファイル名。SHGFI_USEFILEATTRIBUTES を添えるため実在する必要は無く、名前のうち拡張子だけが見られる。
	/// </summary>
	private const string SampleFileName = "file";

	/// <inheritdoc />
	public bool IsPerItemIcon(string path, bool isDirectory)
	{
		return !isDirectory && PerItemExtensions.Contains(Path.GetExtension(path));
	}




	/// <inheritdoc />
	public FileIconPixels? GetIcon(string path, bool isDirectory)
	{
		var flags = SHGFI_ICON | SHGFI_SMALLICON;
		uint attributes = 0;

		// 自前のアイコンを抱える種類は実体を読まないとアイコンが決まらない。それ以外は実体へ触れずに済ませる。
		if (!IsPerItemIcon(path, isDirectory))
		{
			flags |= SHGFI_USEFILEATTRIBUTES;
			attributes = isDirectory ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
		}

		return Query(path, attributes, flags);
	}




	/// <inheritdoc />
	public FileIconPixels? GetIcon(string path, bool isDirectory, int pixelSize)
	{
		// SHGetFileInfo が返せる寸法はシステムの小・大の 2 種だけのため、任意の画素寸法は IShellItemImageFactory へ要求する。SIIGBF_ICONONLY を添えて、縮小画像ではなく関連付けアイコンを指定寸法で受け取る。
		if (QueryShellItemImage(path, pixelSize, SIIGBF_ICONONLY) is FileIconPixels pixels)
		{
			return pixels;
		}

		// シェル項目を作れない・画像を引けない項目は、システムの大アイコン寸法で妥協する。指定寸法より小さいまま返ることがあり、その扱いは描画側に委ねる。
		var flags = SHGFI_ICON | SHGFI_LARGEICON;
		uint attributes = 0;
		if (!IsPerItemIcon(path, isDirectory))
		{
			flags |= SHGFI_USEFILEATTRIBUTES;
			attributes = isDirectory ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL;
		}

		return Query(path, attributes, flags);
	}




	/// <inheritdoc />
	public FileIconPixels? GetThumbnail(string path, bool isDirectory, int pixelSize)
	{
		// フラグ無し(SIIGBF_RESIZETOFIT)で要求すると、縮小画像を作れる項目では縮小画像が、作れない項目では関連付けアイコンが指定寸法で返る。エクスプローラーのサムネイル表示と同じ出し分けをシェルに委ねる。
		if (QueryShellItemImage(path, pixelSize, SIIGBF_RESIZETOFIT) is FileIconPixels pixels)
		{
			return pixels;
		}

		// シェル項目を作れない・画像を引けない項目は、寸法指定の関連付けアイコンで代用する。
		return GetIcon(path, isDirectory, pixelSize);
	}




	/// <summary>
	/// シェル項目から指定寸法の画像を引く。パスからシェル項目を作り、IShellItemImageFactory へ指定の引き方で画像を要求して、その画素を取り出す。
	/// </summary>
	/// <param name="path">項目のフルパス。実在する項目を指すこと。</param>
	/// <param name="pixelSize">要求する一辺の画素寸法。</param>
	/// <param name="flags">画像の引き方の指定(SIIGBF_*)。</param>
	/// <returns>画像の画素。シェル項目を作れない・画像を引けないときは null。</returns>
	private static FileIconPixels? QueryShellItemImage(string path, int pixelSize, int flags)
	{
		var iid = IID_IShellItemImageFactory;
		if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var factory) != 0 || factory is null)
		{
			return null;
		}

		try
		{
			var size = new SIZE { cx = pixelSize, cy = pixelSize };
			if (factory.GetImage(size, flags, out var bitmap) == 0 && bitmap != IntPtr.Zero)
			{
				try
				{
					return IconPixelReader.ReadBitmap(bitmap);
				}
				finally
				{
					DeleteObject(bitmap);
				}
			}
		}
		finally
		{
			// source-gen COM の RCW は ComWrappers 由来で Marshal.ReleaseComObject が使えないため、ComObject.FinalRelease で基底の COM 参照を即時に手放す。ComObject は sealed でインターフェースからの直接キャストをコンパイラが許さないため、object を挟んで実行時キャストにする。
			((ComObject)(object)factory).FinalRelease();
		}

		return null;
	}




	/// <inheritdoc />
	public FileIconPixels? GetIconByExtension(string extension)
	{
		// SHGFI_USEFILEATTRIBUTES を添えると、渡した名前は実在しなくてよく、拡張子と属性だけでアイコンが決まる。実体を持たない項目でも引けるようにするため、自前のアイコンを抱える種類かどうかを問わず、常にこの引き方をする。
		return Query(SampleFileName + extension, FILE_ATTRIBUTE_NORMAL, SHGFI_ICON | SHGFI_SMALLICON | SHGFI_USEFILEATTRIBUTES);
	}




	/// <summary>
	/// シェルへアイコンを問い合わせ、返ったハンドルから画素を取り出す。ハンドルは呼び出し側が持ち主となるため、取り出した後に必ず解放する。
	/// </summary>
	/// <param name="path">問い合わせる名前。SHGFI_USEFILEATTRIBUTES を添えるときは実在しなくてよい。</param>
	/// <param name="attributes">実体を見ないときに、代わりにシェルへ伝えるファイル属性。</param>
	/// <param name="flags">問い合わせ方の指定。</param>
	/// <returns>アイコンの画素。引けなければ null。</returns>
	private static FileIconPixels? Query(string path, uint attributes, uint flags)
	{
		SHFILEINFO info = default;
		var result = SHGetFileInfo(path, attributes, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), flags);
		if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
		{
			return null;
		}

		try
		{
			return IconPixelReader.Read(info.hIcon);
		}
		finally
		{
			DestroyIcon(info.hIcon);
		}
	}
}
