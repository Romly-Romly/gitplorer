// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;
using Gitplorer.Core.Services;
using Microsoft.UI.Xaml.Media;

namespace Gitplorer_App.Services;

/// <summary>
/// サムネイル表示のタイルに出す縮小画像を解決し、組み上げたビットマップを貯める。縮小画像は同じ拡張子でも項目ごとに異なるため、<see cref="FileIconCache"/> と違い項目のフルパスを鍵にする。ファイルの中身が変われば縮小画像も変わるため、鍵に中身の版の刻みを含め、読み直しで中身が入れ替わった項目は新しい縮小画像を引き直す。画素をそのまま貯めるとフォルダーの項目数に比例して際限なく膨らむため、上限件数を超えたら使われた時期が最も古いものから捨てる。解決そのものは背景スレッドへ逃がすが、ビットマップの組み立てと貯蔵は UI スレッドで行うため、このクラスは UI スレッドからのみ触れる。
/// </summary>
public sealed class FileThumbnailCache
{
	/// <summary>
	/// 貯めておく縮小画像の上限件数。96px・拡大率 1.5 の縮小画像 1 枚はおよそ 80KB のため、この件数でおよそ 40MB に収まる。
	/// </summary>
	private const int Capacity = 512;

	private readonly IFileIconProvider provider;

	/// <summary>
	/// 解決済みの縮小画像。鍵から、使われた順を保つ連結リスト上の節を引く。引けなかった項目は null を貯め、引き直しを繰り返さないようにする。
	/// </summary>
	private readonly Dictionary<string, LinkedListNode<(string Key, ImageSource? Source)>> entries = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// 解決済みの縮小画像を、最近使われたものが先頭に来る順で保つ連結リスト。上限を超えたとき末尾(最も長く使われていないもの)から捨てる。
	/// </summary>
	private readonly LinkedList<(string Key, ImageSource? Source)> order = new();

	/// <summary>
	/// 解決中の縮小画像。同じ項目が続けて現れても、シェルへの問い合わせを重ねずに同じ解決を待たせる。
	/// </summary>
	private readonly Dictionary<string, Task<ImageSource?>> pending = new(StringComparer.OrdinalIgnoreCase);

	public FileThumbnailCache(IFileIconProvider provider)
	{
		this.provider = provider;
	}




	/// <summary>
	/// 項目の縮小画像を、指定の画素寸法で取り出す。貯めてあれば完了済みのタスクを、同じ項目の解決が既に走っていればそれを待つタスクを、いずれでもなければ背景スレッドでの解決を待つタスクを返す。UI スレッドから呼ぶ。
	/// </summary>
	/// <param name="entry">縮小画像を引く項目。</param>
	/// <param name="pixelSize">取り出す一辺の画素寸法。表示先の拡大率を掛けた物理画素で渡す。</param>
	/// <returns>縮小画像のビットマップ。引けなければ null。</returns>
	public Task<ImageSource?> GetAsync(FileSystemEntryBase entry, int pixelSize)
	{
		var key = entry.FullPath + "|" + entry.ContentStamp + "|" + pixelSize;

		if (entries.TryGetValue(key, out var node))
		{
			// 使われたものを先頭へ動かし、上限超過で捨てる順(末尾から)を「最も長く使われていないもの」に保つ。
			order.Remove(node);
			order.AddFirst(node);
			return Task.FromResult(node.Value.Source);
		}

		if (pending.TryGetValue(key, out var running))
		{
			return running;
		}

		var task = ResolveAsync(key, entry.FullPath, entry.IsDirectory, pixelSize);
		pending[key] = task;
		return task;
	}




	/// <summary>
	/// シェルへの問い合わせを背景スレッドで行い、返った画素をビットマップへ組み上げて貯める。呼び出し元が UI スレッドであるため、問い合わせの後は UI スレッドへ戻ってから組み立てと貯蔵を行う。貯めた結果が上限を超えたら、使われた時期が最も古いものから捨てる。
	/// </summary>
	/// <param name="key">貯める鍵。</param>
	/// <param name="path">縮小画像を引く項目のフルパス。</param>
	/// <param name="isDirectory">フォルダーなら true。</param>
	/// <param name="pixelSize">取り出す一辺の画素寸法。</param>
	/// <returns>縮小画像のビットマップ。引けなければ null。</returns>
	private async Task<ImageSource?> ResolveAsync(string key, string path, bool isDirectory, int pixelSize)
	{
		FileIconPixels? pixels = null;
		try
		{
			pixels = await Task.Run(() => provider.GetThumbnail(path, isDirectory, pixelSize));
		}
		catch (Exception)
		{
			// 縮小画像が引けないのは表示の欠落にすぎず、一覧そのものは成り立つ。呼び出し元は null を受けて置き石のグリフのまま表示を続ける。
		}

		var source = pixels is null ? null : IconBitmapFactory.Create(pixels);
		entries[key] = order.AddFirst((key, source));
		pending.Remove(key);

		while (entries.Count > Capacity && order.Last is LinkedListNode<(string Key, ImageSource? Source)> oldest)
		{
			order.RemoveLast();
			entries.Remove(oldest.Value.Key);
		}

		return source;
	}
}
