// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Text.Json.Serialization;
using Romly.WinUI.Common.Settings;
using Romly.WinUI.Common.Windowing;

namespace Gitplorer_App.Services;

/// <summary>
/// ウィンドウの位置・サイズ・最大化状態をローカルアプリケーションデータ下の JSON ファイルへ読み書きする。保存先は %LOCALAPPDATA%\Gitplorer\window.json。
/// </summary>
/// <remarks>
/// 配置情報 <see cref="WindowPlacement"/> は UI 框架(WinUI)依存の型のため、この保存はガワ側だけで完結させ、Core 層のインターフェースには載せない。移植性の境界を保つため。
/// 実際の読み書きは共通ライブラリの <see cref="JsonSettingsFile"/> に委ね、一時ファイル経由の原子的な差し替えと破損ファイルの退避を得る。
/// </remarks>
public sealed partial class WindowPlacementStore
{
	private readonly string filePath;

	/// <summary>
	/// 保存先ファイルのパスを組み立てる。
	/// </summary>
	public WindowPlacementStore()
	{
		var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gitplorer");
		filePath = Path.Combine(directory, "window.json");
	}




	/// <summary>
	/// 保存済みのウィンドウ配置を読み込む。保存がまだ無い場合や、読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <returns>保存済みのウィンドウ配置。無ければ null。</returns>
	public WindowPlacement? Load()
	{
		return JsonSettingsFile.Load(filePath, WindowPlacementJsonContext.Default.State).Placement;
	}




	/// <summary>
	/// ウィンドウ配置を JSON ファイルへ書き出す。
	/// </summary>
	/// <param name="placement">保存するウィンドウ配置。</param>
	public void Save(WindowPlacement placement)
	{
		JsonSettingsFile.Save(new State { Placement = placement }, filePath, WindowPlacementJsonContext.Default.State);
	}




	/// <summary>
	/// window.json へ読み書きする入れ物。配置が未保存のときは <see cref="Placement"/> が null になり、既定サイズで開くかどうかの判定に使う。ウィンドウ関連の項目を足すときはここへプロパティを加える。
	/// </summary>
	private sealed class State
	{
		/// <summary>
		/// 前回のウィンドウ配置。保存がまだ無ければ null。
		/// </summary>
		[JsonPropertyName("placement")]
		public WindowPlacement? Placement { get; set; }
	}




	/// <summary>
	/// <see cref="State"/> のシリアライズ情報を source-gen で生成するコンテキスト。トリム配布(PublishTrimmed)でも対象型のメンバが削られないよう、リフレクションではなくこの生成メタデータ経由で読み書きする。書き出しはインデント整形し null のプロパティは省く。既存の window.json の書式を保つため。State が private のため、コンテキストもこのクラスの入れ子として持つ。
	/// </summary>
	[JsonSourceGenerationOptions(WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
	[JsonSerializable(typeof(State))]
	private sealed partial class WindowPlacementJsonContext : JsonSerializerContext
	{
	}
}
