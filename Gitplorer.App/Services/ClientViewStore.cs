// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Text.Json;
using System.Text.Json.Serialization;
using Gitplorer.Core.Services;
using Gitplorer.Core.ViewModels;

namespace Gitplorer_App.Services;

/// <summary>
/// リポジトリごとの最後のビューをローカルアプリケーションデータ下の JSON ファイルへ読み書きする <see cref="IClientViewStore"/> の実装。保存先は %LOCALAPPDATA%\Gitplorer\view.json。
/// </summary>
public sealed class ClientViewStore : IClientViewStore
{
	private readonly string filePath;

	/// <summary>
	/// 保存先ファイルのパスを組み立てる。
	/// </summary>
	public ClientViewStore()
	{
		var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gitplorer");
		filePath = Path.Combine(directory, "view.json");
	}




	/// <summary>
	/// 保存済みの、リポジトリごとの最後のビューを JSON ファイルから読み込む。ファイルが無い場合や読み書き・解析に失敗した場合は空を返す。
	/// </summary>
	/// <returns>リポジトリの作業ツリーのフルパスから最後のビューへの対応表。</returns>
	public IReadOnlyDictionary<string, ClientView> Load()
	{
		try
		{
			if (!File.Exists(filePath))
			{
				return new Dictionary<string, ClientView>();
			}

			var json = File.ReadAllText(filePath);
			return JsonSerializer.Deserialize(json, ClientViewJsonContext.Default.DictionaryStringClientView) ?? new Dictionary<string, ClientView>();
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			return new Dictionary<string, ClientView>();
		}
	}




	/// <summary>
	/// リポジトリごとの最後のビューを JSON ファイルへ書き出す。保存先フォルダーが無ければ作成する。読み書きに失敗しても例外は投げず、保存を諦める。
	/// </summary>
	/// <param name="views">リポジトリの作業ツリーのフルパスから最後のビューへの対応表。</param>
	public void Save(IReadOnlyDictionary<string, ClientView> views)
	{
		try
		{
			var directory = Path.GetDirectoryName(filePath);
			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}

			var json = JsonSerializer.Serialize(views, ClientViewJsonContext.Default.IReadOnlyDictionaryStringClientView);
			File.WriteAllText(filePath, json);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
		}
	}
}




/// <summary>
/// <see cref="ClientViewStore"/> が読み書きする型のシリアライズ情報を source-gen で生成するコンテキスト。トリム配布(PublishTrimmed)でも対象型のメンバが削られないよう、リフレクションではなくこの生成メタデータ経由で読み書きする。読み込みは Dictionary、書き出しは IReadOnlyDictionary を対象にするため両方を登録する。ビューの種類は列挙値のため、数値ではなく名前として読み書きし、列挙の増減や並べ替えがあっても保存済みの値を取り違えないようにする。
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(Dictionary<string, ClientView>))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, ClientView>))]
internal sealed partial class ClientViewJsonContext : JsonSerializerContext
{
}
