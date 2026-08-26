// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;
using Gitplorer.Core.Services;
using Microsoft.UI.Xaml.Media;

namespace Gitplorer_App.Services;

/// <summary>
/// ファイル一覧の項目アイコンを解決し、組み上げたビットマップを貯める。アイコンの解決はシェルへの問い合わせで 1 件ごとに時間がかかる一方、一覧は数千件になりうるため、同じ見た目になる項目でひとつのビットマップを使い回す。貯める鍵は原則として拡張子とし、自前のアイコンを抱える種類(実行ファイル等)だけはフルパスを鍵にする。解決そのものは背景スレッドへ逃がすが、ビットマップの組み立てと貯蔵は UI スレッドで行うため、このクラスは UI スレッドからのみ触れる。
/// </summary>
public sealed class FileIconCache
{
	/// <summary>
	/// フォルダーのアイコンを貯める鍵。ファイルの鍵(拡張子・フルパス)と衝突しないよう、いずれの頭にも現れない文字を置く。
	/// </summary>
	private const string DirectoryKey = "*directory";

	/// <summary>
	/// 拡張子を持たないファイルのアイコンを貯める鍵。
	/// </summary>
	private const string NoExtensionKey = "*noextension";

	/// <summary>
	/// 画素寸法を指定して引いたアイコンを貯める鍵の頭に付ける印。この後ろに寸法と通常の鍵を続け、通常寸法の鍵とも寸法違いの鍵とも衝突しないよう分ける。
	/// </summary>
	private const string SizedKeyPrefix = "*sized|";

	private readonly IFileIconProvider provider;

	/// <summary>
	/// 解決済みのアイコン。引けた分だけを貯める。
	/// </summary>
	private readonly Dictionary<string, ImageSource> icons = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// 解決中のアイコン。同じ鍵の項目が続けて現れても、シェルへの問い合わせを重ねずに同じ解決を待たせる。
	/// </summary>
	private readonly Dictionary<string, Task<ImageSource?>> pending = new(StringComparer.OrdinalIgnoreCase);

	public FileIconCache(IFileIconProvider provider)
	{
		this.provider = provider;
	}




	/// <summary>
	/// 項目のアイコンを取り出す。貯めてあれば完了済みのタスクを、そうでなければ背景スレッドでの解決を待つタスクを返す。UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="entry">アイコンを引く項目。</param>
	/// <returns>アイコンのビットマップ。引けなければ null。</returns>
	public Task<ImageSource?> GetAsync(FileSystemEntryBase entry)
	{
		var path = entry.FullPath;
		var isDirectory = entry.IsDirectory;
		return GetOrResolveAsync(KeyFor(path, isDirectory), () => provider.GetIcon(path, isDirectory));
	}




	/// <summary>
	/// 指定パスのファイルのアイコンを取り出す。ファイル一覧の項目を持たない呼び出し側のための口で、貯める鍵も引き方も <see cref="GetAsync(FileSystemEntryBase)"/> のファイルの場合と同じ。UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="path">アイコンを引くファイルのフルパス。実在するファイルを指すこと。</param>
	/// <returns>アイコンのビットマップ。引けなければ null。</returns>
	public Task<ImageSource?> GetForFileAsync(string path)
	{
		return GetOrResolveAsync(KeyFor(path, false), () => provider.GetIcon(path, false));
	}




	/// <summary>
	/// 項目のアイコンを、指定の画素寸法で取り出す。ドラッグゴーストなど一覧の行より大きく描く場面で、拡大によるぼやけを避けるために使う。貯める鍵は寸法ごとに分ける。UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="entry">アイコンを引く項目。</param>
	/// <param name="pixelSize">取り出す一辺の画素寸法。表示先の拡大率を掛けた物理画素で渡す。</param>
	/// <returns>アイコンのビットマップ。引けなければ null。</returns>
	public Task<ImageSource?> GetAsync(FileSystemEntryBase entry, int pixelSize)
	{
		var path = entry.FullPath;
		var isDirectory = entry.IsDirectory;
		return GetOrResolveAsync(SizedKeyPrefix + pixelSize + "|" + KeyFor(path, isDirectory), () => provider.GetIcon(path, isDirectory, pixelSize));
	}




	/// <summary>
	/// 指定パスの項目のアイコンを、その項目だけのものとして指定の画素寸法で取り出す。同じ種類でも項目ごとに違うアイコンを見せる項目(既知フォルダー等)に用い、貯める鍵は寸法とフルパスで分ける。UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="path">アイコンを引く項目のフルパス。実在する項目を指すこと。</param>
	/// <param name="isDirectory">フォルダーなら true。</param>
	/// <param name="pixelSize">取り出す一辺の画素寸法。表示先の拡大率を掛けた物理画素で渡す。</param>
	/// <returns>アイコンのビットマップ。引けなければ null。</returns>
	public Task<ImageSource?> GetForPathAsync(string path, bool isDirectory, int pixelSize)
	{
		return GetOrResolveAsync(SizedKeyPrefix + pixelSize + "|" + path, () => provider.GetIcon(path, isDirectory, pixelSize));
	}




	/// <summary>
	/// パスの拡張子だけを頼りに、その種類の代表アイコンを取り出す。実体へ触れずに済ませるため、既に消えたファイルや、ディスク上の在り処が定まらない項目でもアイコンが得られる。貯める鍵は拡張子で、<see cref="GetAsync"/> が拡張子で貯めたアイコンをそのまま使い回す。UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="path">アイコンを引く項目のパス。拡張子だけを見るため、相対パスでもファイル名だけでもよい。</param>
	/// <returns>アイコンのビットマップ。引けなければ null。</returns>
	public Task<ImageSource?> GetByExtensionAsync(string path)
	{
		var extension = Path.GetExtension(path);
		var key = extension.Length == 0 ? NoExtensionKey : extension;
		return GetOrResolveAsync(key, () => provider.GetIconByExtension(extension));
	}




	/// <summary>
	/// 鍵に対応するアイコンを取り出す。貯めてあれば完了済みのタスクを、同じ鍵の解決が既に走っていればそれを待つタスクを、いずれでもなければ新たに解決を始めてそのタスクを返す。
	/// </summary>
	/// <param name="key">貯める鍵。</param>
	/// <param name="resolve">シェルへ問い合わせてアイコンの画素を得る処理。背景スレッドで呼ばれる。</param>
	/// <returns>アイコンのビットマップ。引けなければ null。</returns>
	private Task<ImageSource?> GetOrResolveAsync(string key, Func<FileIconPixels?> resolve)
	{
		if (icons.TryGetValue(key, out var cached))
		{
			return Task.FromResult<ImageSource?>(cached);
		}

		if (pending.TryGetValue(key, out var running))
		{
			return running;
		}

		var task = ResolveAsync(key, resolve);
		pending[key] = task;
		return task;
	}




	/// <summary>
	/// シェルへの問い合わせを背景スレッドで行い、返った画素をビットマップへ組み上げて貯める。呼び出し元が UI スレッドであるため、問い合わせの後は UI スレッドへ戻ってから組み立てと貯蔵を行う。
	/// </summary>
	/// <param name="key">貯める鍵。</param>
	/// <param name="resolve">シェルへ問い合わせてアイコンの画素を得る処理。</param>
	/// <returns>アイコンのビットマップ。引けなければ null。</returns>
	private async Task<ImageSource?> ResolveAsync(string key, Func<FileIconPixels?> resolve)
	{
		FileIconPixels? pixels = null;
		try
		{
			pixels = await Task.Run(resolve);
		}
		catch (Exception)
		{
			// アイコンが引けないのは表示の欠落にすぎず、一覧そのものは成り立つ。呼び出し元は null を受けて置き石のグリフのまま表示を続ける。
		}

		var source = pixels is null ? null : IconBitmapFactory.Create(pixels);

		// 引けた分だけを貯める。シェルへの問い合わせは一過性の事情でも転びうるため、引けなかったことまで貯めると、その項目のアイコンがアプリを終えるまで欠けたままになる。引けなかった鍵は次にその項目が現れたときに引き直す。同時に求められた分は pending が束ねるため、引き直しが殺到することはない。
		if (source is not null)
		{
			icons[key] = source;
		}

		pending.Remove(key);
		return source;
	}




	/// <summary>
	/// 項目のアイコンを貯める鍵を決める。同じ見た目のアイコンになる項目が同じ鍵に集まるようにする。
	/// </summary>
	/// <param name="path">鍵を決める項目のフルパス。</param>
	/// <param name="isDirectory">フォルダーなら true。</param>
	/// <returns>貯める鍵。</returns>
	private string KeyFor(string path, bool isDirectory)
	{
		if (isDirectory)
		{
			return DirectoryKey;
		}

		if (provider.IsPerItemIcon(path, false))
		{
			return path;
		}

		var extension = Path.GetExtension(path);
		return extension.Length == 0 ? NoExtensionKey : extension;
	}
}
