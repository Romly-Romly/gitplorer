// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Text.Json;
using System.Text.Json.Serialization;
using Gitplorer.Core.Models;
using Gitplorer.Core.Services;

namespace Gitplorer_App.Services;

/// <summary>
/// お気に入り一覧をローカルアプリケーションデータ下の JSON ファイルへ読み書きする <see cref="IFavoritesStore"/> の実装。保存先は %LOCALAPPDATA%\Gitplorer\favorites.json。
/// </summary>
public sealed class FavoritesStore : IFavoritesStore
{
	private readonly string filePath;

	/// <summary>
	/// 保存先ファイルのパスを組み立てる。
	/// </summary>
	public FavoritesStore()
	{
		var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gitplorer");
		filePath = Path.Combine(directory, "favorites.json");
	}




	/// <summary>
	/// 保存済みのお気に入り一覧を JSON ファイルから読み込む。ファイルが無い場合や読み書き・解析に失敗した場合は空を返す。
	/// </summary>
	/// <returns>お気に入りの一覧。</returns>
	public IReadOnlyList<FavoriteItem> Load()
	{
		try
		{
			if (!File.Exists(filePath))
			{
				return [];
			}

			var json = File.ReadAllText(filePath);
			return JsonSerializer.Deserialize(json, FavoritesJsonContext.Default.ListFavoriteItem) ?? [];
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			return [];
		}
	}




	/// <summary>
	/// お気に入り一覧を JSON ファイルへ書き出す。保存先フォルダーが無ければ作成する。読み書きに失敗しても例外は投げず、保存を諦める。
	/// </summary>
	/// <param name="items">保存するお気に入りの一覧。</param>
	public void Save(IEnumerable<FavoriteItem> items)
	{
		try
		{
			var directory = Path.GetDirectoryName(filePath);
			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}

			var json = JsonSerializer.Serialize(items, FavoritesJsonContext.Default.IEnumerableFavoriteItem);
			File.WriteAllText(filePath, json);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
		}
	}
}




/// <summary>
/// <see cref="FavoritesStore"/> が読み書きする型のシリアライズ情報を source-gen で生成するコンテキスト。トリム配布(PublishTrimmed)でも対象型のメンバが削られないよう、リフレクションではなくこの生成メタデータ経由で読み書きする。読み込みは List、書き出しは IEnumerable を対象にするため両方を登録する。
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(List<FavoriteItem>))]
[JsonSerializable(typeof(IEnumerable<FavoriteItem>))]
internal sealed partial class FavoritesJsonContext : JsonSerializerContext
{
}
