// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Text.Json.Serialization;
using Romly.WinUI.Common.Settings;

namespace Gitplorer_App.Services;

/// <summary>
/// アプリのテーマ(配色)と表示言語をローカルアプリケーションデータ下の JSON ファイルへ読み書きする。保存先は %LOCALAPPDATA%\Gitplorer\appearance.json。
/// </summary>
/// <remarks>
/// テーマは UI 框架(WinUI)の <c>ElementTheme</c> へ、表示言語は WinAppSDK の言語上書きへ結び付くガワ側だけの関心のため、Core 層のインターフェースには載せない。移植性の境界を保つため。
/// 実際の読み書きは共通ライブラリの <see cref="JsonSettingsFile"/> に委ね、一時ファイル経由の原子的な差し替えと破損ファイルの退避を得る。
/// </remarks>
public sealed class AppearanceStore
{
	private readonly string filePath;

	/// <summary>
	/// 保存先ファイルのパスを組み立てる。
	/// </summary>
	public AppearanceStore()
	{
		var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gitplorer");
		filePath = Path.Combine(directory, "appearance.json");
	}




	/// <summary>
	/// 保存済みの外観設定を読み込む。保存がまだ無い場合や、読み書き・解析に失敗した場合は未指定の設定を返す。
	/// </summary>
	/// <returns>保存済みの外観設定。</returns>
	public AppearanceState Load()
	{
		return JsonSettingsFile.Load(filePath, AppearanceJsonContext.Default.AppearanceState);
	}




	/// <summary>
	/// 外観設定を JSON ファイルへ書き出す。
	/// </summary>
	/// <param name="state">保存する外観設定。</param>
	public void Save(AppearanceState state)
	{
		JsonSettingsFile.Save(state, filePath, AppearanceJsonContext.Default.AppearanceState);
	}
}




/// <summary>
/// appearance.json へ読み書きする入れ物。外観に関わる項目を足すときはここへプロパティを加える。
/// </summary>
public sealed class AppearanceState
{
	/// <summary>
	/// アプリのテーマ。"light" / "dark" / "system"。未指定や未知の値はシステム設定に従う(system)として扱う。
	/// </summary>
	[JsonPropertyName("theme")]
	public string? Theme { get; set; }

	/// <summary>
	/// アプリの表示言語。"ja" / "en" / "system"。未指定や未知の値は OS の表示言語に合わせる(system)として扱う。
	/// </summary>
	[JsonPropertyName("language")]
	public string? Language { get; set; }
}




/// <summary>
/// <see cref="AppearanceState"/> のシリアライズ情報を source-gen で生成するコンテキスト。トリム配布(PublishTrimmed)でも対象型のメンバが削られないよう、リフレクションではなくこの生成メタデータ経由で読み書きする。書き出しはインデント整形し null のプロパティは省く。既存の appearance.json の書式を保つため。
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AppearanceState))]
internal sealed partial class AppearanceJsonContext : JsonSerializerContext
{
}
