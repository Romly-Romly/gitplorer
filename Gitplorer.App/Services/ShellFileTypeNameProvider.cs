// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Gitplorer.Core.Services;
using static Gitplorer_App.Interop.ShellIconNativeMethods;

namespace Gitplorer_App.Services;

/// <summary>
/// Windows のシェルから項目の種類の表示名を引く <see cref="IFileTypeNameProvider"/> の実装。SHGetFileInfo へ SHGFI_USEFILEATTRIBUTES を添えて問い合わせ、実体へ触れずに拡張子と属性だけで種類名を決めさせる。種類名は拡張子ごとに決まるため、一度引いた名前は拡張子を鍵に貯めて使い回し、フォルダーの列挙のたびにシェルへ問い合わせ直さないようにする。
/// </summary>
public sealed class ShellFileTypeNameProvider : IFileTypeNameProvider
{
	/// <summary>
	/// 拡張子だけから種類名を引くときに、シェルへ渡す仮のファイル名。SHGFI_USEFILEATTRIBUTES を添えるため実在する必要は無く、名前のうち拡張子だけが見られる。
	/// </summary>
	private const string SampleFileName = "file";

	/// <summary>
	/// 引いた種類名の貯蔵。鍵は先頭のドットを含む拡張子(拡張子を持たないファイルは空文字)。列挙は背景スレッドで走り、複数ウィンドウから同時に引かれうるため、スレッド安全な辞書にする。
	/// </summary>
	private readonly ConcurrentDictionary<string, string> namesByExtension = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// フォルダーの種類名の貯蔵。フォルダーはどれも同じ種類名になるため 1 つだけ持つ。未取得の間は null。
	/// </summary>
	private string? directoryTypeName;

	/// <inheritdoc />
	public string GetTypeName(string path, bool isDirectory)
	{
		if (isDirectory)
		{
			return directoryTypeName ??= Query(SampleFileName, FILE_ATTRIBUTE_DIRECTORY);
		}

		var extension = Path.GetExtension(path);
		return namesByExtension.GetOrAdd(extension, static e => Query(SampleFileName + e, FILE_ATTRIBUTE_NORMAL));
	}




	/// <summary>
	/// シェルへ種類名を問い合わせる。SHGFI_USEFILEATTRIBUTES を添えるため、渡す名前は実在しなくてよく、拡張子と属性だけで種類名が決まる。
	/// </summary>
	/// <param name="name">問い合わせる名前。実在しなくてよい。</param>
	/// <param name="attributes">実体の代わりにシェルへ伝えるファイル属性。</param>
	/// <returns>種類の表示名。引けなければ空文字。</returns>
	private static string Query(string name, uint attributes)
	{
		SHFILEINFO info = default;
		if (SHGetFileInfo(name, attributes, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_TYPENAME | SHGFI_USEFILEATTRIBUTES) == IntPtr.Zero)
		{
			return string.Empty;
		}

		return info.szTypeName ?? string.Empty;
	}
}
