// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Text.Json.Serialization;
using Romly.WinUI.Common.Settings;
using Romly.WinUI.Common.Windowing;

namespace Gitplorer_App.Services;

/// <summary>
/// ウィンドウの位置・サイズ・最大化状態を、セッション上のウィンドウ番号ごとにローカルアプリケーションデータ下の JSON ファイルへ読み書きする。保存先は %LOCALAPPDATA%\Gitplorer\window.json。番号はセッションストアがウィンドウの記録に採番したものと同じで、セッション復元でウィンドウごとの配置を突き合わせる鍵になる。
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
	/// 指定した番号のウィンドウの保存済み配置を読み込む。保存がまだ無い場合や、読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <param name="windowId">読み込むウィンドウの番号。</param>
	/// <returns>保存済みのウィンドウ配置。無ければ null。</returns>
	public WindowPlacement? Load(int windowId)
	{
		return ReadState().Windows.FirstOrDefault(entry => entry.Id == windowId)?.Placement;
	}




	/// <summary>
	/// 指定した番号のウィンドウの配置を JSON ファイルへ書き出す。他の番号の配置は消さないよう、現在の状態を読み込んで該当の配置だけを差し替えてから書き戻す。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="placement">保存するウィンドウ配置。</param>
	public void Save(int windowId, WindowPlacement placement)
	{
		var state = ReadState();
		var entry = state.Windows.FirstOrDefault(e => e.Id == windowId);

		if (entry is null)
		{
			entry = new Entry { Id = windowId };
			state.Windows.Add(entry);
		}

		entry.Placement = placement;
		JsonSettingsFile.Save(state, filePath, WindowPlacementJsonContext.Default.State);
	}




	/// <summary>
	/// 指定した番号のウィンドウの配置を取り除き、JSON ファイルへ書き戻す。ウィンドウを個別に閉じてセッションの記録から外れるときに、対応する配置も残さないようにする。保存が無ければ何もしない。
	/// </summary>
	/// <param name="windowId">取り除くウィンドウの番号。</param>
	public void Remove(int windowId)
	{
		var state = ReadState();

		if (state.Windows.RemoveAll(entry => entry.Id == windowId) == 0)
		{
			return;
		}

		JsonSettingsFile.Save(state, filePath, WindowPlacementJsonContext.Default.State);
	}




	/// <summary>
	/// JSON ファイルから状態を読み込む。配置 1 つをファイル直下に持つ以前の形式を読んだ場合は、その配置を番号 1 のウィンドウのものとして取り込む。セッションストア側の同じ取り込みが以前の形式の記録を番号 1 のウィンドウにするため、番号を揃えて突き合わせが成り立つようにする。
	/// </summary>
	/// <returns>読み込んだ状態。ファイルが無い・読めない場合は空の状態。</returns>
	private State ReadState()
	{
		var state = JsonSettingsFile.Load(filePath, WindowPlacementJsonContext.Default.State);

		if (state.Windows.Count == 0 && state.Placement is not null)
		{
			state.Windows.Add(new Entry { Id = 1, Placement = state.Placement });

			// 取り込んだ項目は null にして、書き戻し時に以前の形式の項目が残らないようにする。
			state.Placement = null;
		}

		return state;
	}




	/// <summary>
	/// window.json へ読み書きする入れ物。ウィンドウ関連の項目を足すときはここへプロパティを加える。
	/// </summary>
	private sealed class State
	{
		/// <summary>
		/// ウィンドウ番号ごとの配置。記録されているウィンドウ 1 枚につき 1 要素。
		/// </summary>
		[JsonPropertyName("windows")]
		public List<Entry> Windows { get; set; } = [];

		/// <summary>
		/// ウィンドウ配置。配置 1 つをファイル直下に持つ以前の形式の読み込み専用で、読み込み時に <see cref="Windows"/> へ取り込み、書き出しには使わない。
		/// </summary>
		[JsonPropertyName("placement")]
		public WindowPlacement? Placement { get; set; }
	}




	/// <summary>
	/// ウィンドウ 1 枚ぶんの配置の記録。セッションストアの記録と同じ番号で突き合わせる。
	/// </summary>
	private sealed class Entry
	{
		/// <summary>
		/// このウィンドウを識別する番号。
		/// </summary>
		[JsonPropertyName("id")]
		public int Id { get; set; }

		/// <summary>
		/// このウィンドウの配置。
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
