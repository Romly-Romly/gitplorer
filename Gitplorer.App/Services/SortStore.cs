// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Text.Json;
using System.Text.Json.Serialization;
using Gitplorer.Core.Models;
using Gitplorer.Core.Services;

namespace Gitplorer_App.Services;

/// <summary>
/// 並び順の記憶をローカルアプリケーションデータ下の JSON ファイルへ読み書きする <see cref="ISortStore"/> の実装。保存先は %LOCALAPPDATA%\Gitplorer\sort.json。
/// </summary>
public sealed class SortStore : ISortStore
{
	private readonly string filePath;

	/// <summary>
	/// 保存先ファイルのパスを組み立てる。
	/// </summary>
	public SortStore()
	{
		var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gitplorer");
		filePath = Path.Combine(directory, "sort.json");
	}




	/// <summary>
	/// 保存済みの並び順の記憶を JSON ファイルから読み込む。ファイルが無い場合や読み書き・解析に失敗した場合は、既定の並びと空の対応表を持つ記憶を返す。
	/// </summary>
	/// <returns>並び順の記憶。</returns>
	public SortPreferences Load()
	{
		try
		{
			if (!File.Exists(filePath))
			{
				return new SortPreferences();
			}

			var json = File.ReadAllText(filePath);
			return JsonSerializer.Deserialize(json, SortJsonContext.Default.SortPreferences) ?? new SortPreferences();
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			return new SortPreferences();
		}
	}




	/// <summary>
	/// 並び順の記憶を JSON ファイルへ書き出す。保存先フォルダーが無ければ作成する。読み書きに失敗しても例外は投げず、保存を諦める。
	/// </summary>
	/// <param name="preferences">保存する並び順の記憶。</param>
	public void Save(SortPreferences preferences)
	{
		try
		{
			var directory = Path.GetDirectoryName(filePath);
			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}

			var json = JsonSerializer.Serialize(preferences, SortJsonContext.Default.SortPreferences);
			File.WriteAllText(filePath, json);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
		}
	}
}




/// <summary>
/// <see cref="SortPreferences"/> のシリアライズ情報を source-gen で生成するコンテキスト。トリム配布(PublishTrimmed)でも対象型のメンバが削られないよう、リフレクションではなくこの生成メタデータ経由で読み書きする。並び基準の列は列挙値のため、数値ではなく名前として読み書きし、列の増減や並べ替えがあっても保存済みの値を取り違えないようにする。
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(SortPreferences))]
internal sealed partial class SortJsonContext : JsonSerializerContext
{
}
