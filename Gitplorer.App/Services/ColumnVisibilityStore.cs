// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gitplorer_App.Services;

/// <summary>
/// ファイル一覧・コミットログの列の表示・非表示の記憶。永続化する記憶の入れ物として用いる。
/// </summary>
public sealed class ColumnVisibility
{
	/// <summary>
	/// ファイル一覧に更新日時の列を表示するかどうか。
	/// </summary>
	public bool FilesModified { get; set; } = true;

	/// <summary>
	/// ファイル一覧に作成日時の列を表示するかどうか。
	/// </summary>
	public bool FilesCreated { get; set; }

	/// <summary>
	/// ファイル一覧にアクセス日時の列を表示するかどうか。
	/// </summary>
	public bool FilesAccessed { get; set; }

	/// <summary>
	/// ファイル一覧にサイズの列を表示するかどうか。
	/// </summary>
	public bool FilesSize { get; set; } = true;

	/// <summary>
	/// ファイル一覧に種類の列を表示するかどうか。
	/// </summary>
	public bool FilesType { get; set; }

	/// <summary>
	/// コミットログに SHA の列を表示するかどうか。
	/// </summary>
	public bool CommitSha { get; set; } = true;

	/// <summary>
	/// ごみ箱の一覧に元の場所の列を表示するかどうか。
	/// </summary>
	public bool RecycleBinOriginalLocation { get; set; } = true;

	/// <summary>
	/// ごみ箱の一覧に削除日時の列を表示するかどうか。
	/// </summary>
	public bool RecycleBinDeletedAt { get; set; } = true;

	/// <summary>
	/// ごみ箱の一覧にサイズの列を表示するかどうか。
	/// </summary>
	public bool RecycleBinSize { get; set; } = true;
}

/// <summary>
/// 列の表示・非表示の記憶をローカルアプリケーションデータ下の JSON ファイルへ読み書きする場。列の表示は View だけの都合のため Core には出さない。保存先は %LOCALAPPDATA%\Gitplorer\columns.json。
/// </summary>
public sealed class ColumnVisibilityStore
{
	private readonly string filePath;

	/// <summary>
	/// 保存先ファイルのパスを組み立てる。
	/// </summary>
	public ColumnVisibilityStore()
	{
		var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gitplorer");
		filePath = Path.Combine(directory, "columns.json");
	}




	/// <summary>
	/// 保存済みの列の表示・非表示の記憶を JSON ファイルから読み込む。ファイルが無い場合や読み書き・解析に失敗した場合は、既定の表示(更新日時・サイズ・SHA とごみ箱の全列を表示、作成日時・アクセス日時・種類を非表示)を返す。
	/// </summary>
	/// <returns>列の表示・非表示の記憶。</returns>
	public ColumnVisibility Load()
	{
		try
		{
			if (!File.Exists(filePath))
			{
				return new ColumnVisibility();
			}

			var json = File.ReadAllText(filePath);
			return JsonSerializer.Deserialize(json, ColumnVisibilityJsonContext.Default.ColumnVisibility) ?? new ColumnVisibility();
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			return new ColumnVisibility();
		}
	}




	/// <summary>
	/// 列の表示・非表示の記憶を JSON ファイルへ書き出す。保存先フォルダーが無ければ作成する。読み書きに失敗しても例外は投げず、保存を諦める。
	/// </summary>
	/// <param name="columns">保存する列の表示・非表示の記憶。</param>
	public void Save(ColumnVisibility columns)
	{
		try
		{
			var directory = Path.GetDirectoryName(filePath);
			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}

			var json = JsonSerializer.Serialize(columns, ColumnVisibilityJsonContext.Default.ColumnVisibility);
			File.WriteAllText(filePath, json);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
		}
	}
}




/// <summary>
/// <see cref="ColumnVisibility"/> のシリアライズ情報を source-gen で生成するコンテキスト。トリム配布(PublishTrimmed)でも対象型のメンバが削られないよう、リフレクションではなくこの生成メタデータ経由で読み書きする。
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(ColumnVisibility))]
internal sealed partial class ColumnVisibilityJsonContext : JsonSerializerContext
{
}
