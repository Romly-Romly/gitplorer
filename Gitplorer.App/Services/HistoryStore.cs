// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Text.Json;
using System.Text.Json.Serialization;
using Gitplorer.Core.Models;
using Gitplorer.Core.Services;

namespace Gitplorer_App.Services;

/// <summary>
/// 履歴一覧をローカルアプリケーションデータ下の JSON ファイルへ読み書きする <see cref="IHistoryStore"/> の実装。保存先は %LOCALAPPDATA%\Gitplorer\history.json。
/// </summary>
public sealed class HistoryStore : IHistoryStore
{
	private readonly string filePath;

	/// <summary>
	/// 保存先ファイルのパスを組み立てる。
	/// </summary>
	public HistoryStore()
	{
		var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gitplorer");
		filePath = Path.Combine(directory, "history.json");
	}




	/// <summary>
	/// 保存済みの履歴一覧を JSON ファイルから読み込む。ファイルが無い場合や読み書き・解析に失敗した場合は空を返す。
	/// </summary>
	/// <returns>履歴の一覧。</returns>
	public IReadOnlyList<HistoryItem> Load()
	{
		try
		{
			if (!File.Exists(filePath))
			{
				return [];
			}

			var json = File.ReadAllText(filePath);
			return JsonSerializer.Deserialize(json, HistoryJsonContext.Default.ListHistoryItem) ?? [];
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			return [];
		}
	}




	/// <summary>
	/// 履歴一覧を JSON ファイルへ書き出す。保存先フォルダーが無ければ作成する。読み書きに失敗しても例外は投げず、保存を諦める。
	/// </summary>
	/// <param name="items">保存する履歴の一覧。</param>
	public void Save(IEnumerable<HistoryItem> items)
	{
		try
		{
			var directory = Path.GetDirectoryName(filePath);
			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}

			var json = JsonSerializer.Serialize(items, HistoryJsonContext.Default.IEnumerableHistoryItem);
			File.WriteAllText(filePath, json);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
		}
	}
}




/// <summary>
/// <see cref="HistoryStore"/> が読み書きする型のシリアライズ情報を source-gen で生成するコンテキスト。トリム配布(PublishTrimmed)でも対象型のメンバが削られないよう、リフレクションではなくこの生成メタデータ経由で読み書きする。読み込みは List、書き出しは IEnumerable を対象にするため両方を登録する。
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(List<HistoryItem>))]
[JsonSerializable(typeof(IEnumerable<HistoryItem>))]
internal sealed partial class HistoryJsonContext : JsonSerializerContext
{
}
