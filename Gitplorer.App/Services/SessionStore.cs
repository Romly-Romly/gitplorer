// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Text.Json;
using System.Text.Json.Serialization;
using Gitplorer.Core.Services;
using Gitplorer.Core.ViewModels;

namespace Gitplorer_App.Services;

/// <summary>
/// セッション状態をローカルアプリケーションデータ下の JSON ファイルへ読み書きする <see cref="ISessionStore"/> の実装。保存先は %LOCALAPPDATA%\Gitplorer\session.json。
/// </summary>
public sealed partial class SessionStore : ISessionStore
{
	private readonly string filePath;

	/// <summary>
	/// 保存先ファイルのパスを組み立てる。
	/// </summary>
	public SessionStore()
	{
		var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gitplorer");
		filePath = Path.Combine(directory, "session.json");
	}




	/// <summary>
	/// 保存済みの現在地フォルダーのフルパスを JSON ファイルから読み込む。保存がまだ無い場合や読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <returns>現在地フォルダーのフルパス。無ければ null。</returns>
	public string? LoadLastPath()
	{
		return ReadState()?.LastPath;
	}




	/// <summary>
	/// 現在地フォルダーのフルパスを JSON ファイルへ書き出す。他の項目を消さないよう、現在の状態を読み込んで現在地だけを差し替えてから書き戻す。
	/// </summary>
	/// <param name="path">保存する現在地フォルダーのフルパス。</param>
	public void SaveLastPath(string path)
	{
		var state = ReadState() ?? new SessionState();
		state.LastPath = path;
		WriteState(state);
	}




	/// <summary>
	/// 保存済みのサイドバーの表示ペインを JSON ファイルから読み込む。保存がまだ無い場合や読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <returns>サイドバーの表示ペイン。無ければ null。</returns>
	public SidebarPane? LoadActivePane()
	{
		return ReadState()?.ActivePane;
	}




	/// <summary>
	/// サイドバーの表示ペインを JSON ファイルへ書き出す。他の項目を消さないよう、現在の状態を読み込んで表示ペインだけを差し替えてから書き戻す。
	/// </summary>
	/// <param name="pane">保存するサイドバーの表示ペイン。</param>
	public void SaveActivePane(SidebarPane pane)
	{
		var state = ReadState() ?? new SessionState();
		state.ActivePane = pane;
		WriteState(state);
	}




	/// <summary>
	/// 保存済みの、サイドバーを表示するかどうかの状態を JSON ファイルから読み込む。保存がまだ無い場合や読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <returns>サイドバーを表示するなら true、畳むなら false。無ければ null。</returns>
	public bool? LoadSidebarVisible()
	{
		return ReadState()?.SidebarVisible;
	}




	/// <summary>
	/// サイドバーを表示するかどうかの状態を JSON ファイルへ書き出す。他の項目を消さないよう、現在の状態を読み込んでこの状態だけを差し替えてから書き戻す。
	/// </summary>
	/// <param name="visible">サイドバーを表示するなら true、畳むなら false。</param>
	public void SaveSidebarVisible(bool visible)
	{
		var state = ReadState() ?? new SessionState();
		state.SidebarVisible = visible;
		WriteState(state);
	}




	/// <summary>
	/// 保存済みのサイドバーの幅(DIP)を JSON ファイルから読み込む。保存がまだ無い場合や読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <returns>サイドバーの幅(DIP)。無ければ null。</returns>
	public double? LoadSidebarWidth()
	{
		return ReadState()?.SidebarWidth;
	}




	/// <summary>
	/// サイドバーの幅(DIP)を JSON ファイルへ書き出す。他の項目を消さないよう、現在の状態を読み込んで幅だけを差し替えてから書き戻す。
	/// </summary>
	/// <param name="width">保存するサイドバーの幅(DIP)。</param>
	public void SaveSidebarWidth(double width)
	{
		var state = ReadState() ?? new SessionState();
		state.SidebarWidth = width;
		WriteState(state);
	}




	/// <summary>
	/// 保存済みの変更ファイル一覧ペインの幅(DIP)を JSON ファイルから読み込む。保存がまだ無い場合や読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <returns>変更ファイル一覧ペインの幅(DIP)。無ければ null。</returns>
	public double? LoadChangesPanelWidth()
	{
		return ReadState()?.ChangesPanelWidth;
	}




	/// <summary>
	/// 変更ファイル一覧ペインの幅(DIP)を JSON ファイルへ書き出す。他の項目を消さないよう、現在の状態を読み込んで幅だけを差し替えてから書き戻す。
	/// </summary>
	/// <param name="width">保存する変更ファイル一覧ペインの幅(DIP)。</param>
	public void SaveChangesPanelWidth(double width)
	{
		var state = ReadState() ?? new SessionState();
		state.ChangesPanelWidth = width;
		WriteState(state);
	}




	/// <summary>
	/// 保存済みの、隠しファイル・隠しフォルダーを表示するかどうかの設定を JSON ファイルから読み込む。保存がまだ無い場合や読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <returns>隠しファイルを表示するなら true、隠すなら false。無ければ null。</returns>
	public bool? LoadShowHiddenFiles()
	{
		return ReadState()?.ShowHiddenFiles;
	}




	/// <summary>
	/// 隠しファイル・隠しフォルダーを表示するかどうかの設定を JSON ファイルへ書き出す。他の項目を消さないよう、現在の状態を読み込んでこの設定だけを差し替えてから書き戻す。
	/// </summary>
	/// <param name="show">隠しファイルを表示するなら true、隠すなら false。</param>
	public void SaveShowHiddenFiles(bool show)
	{
		var state = ReadState() ?? new SessionState();
		state.ShowHiddenFiles = show;
		WriteState(state);
	}




	/// <summary>
	/// 保存済みの、お気に入りペインをツリー表示にするかどうかの設定を JSON ファイルから読み込む。保存がまだ無い場合や読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <returns>ツリー表示なら true、一覧表示なら false。無ければ null。</returns>
	public bool? LoadFavoritesTree()
	{
		return ReadState()?.FavoritesTree;
	}




	/// <summary>
	/// お気に入りペインをツリー表示にするかどうかの設定を JSON ファイルへ書き出す。他の項目を消さないよう、現在の状態を読み込んでこの設定だけを差し替えてから書き戻す。
	/// </summary>
	/// <param name="show">ツリー表示なら true、一覧表示なら false。</param>
	public void SaveFavoritesTree(bool show)
	{
		var state = ReadState() ?? new SessionState();
		state.FavoritesTree = show;
		WriteState(state);
	}




	/// <summary>
	/// 保存済みのアドレスバー行のボタンの表示・非表示を JSON ファイルから読み込む。保存がまだ無い場合や読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <returns>アドレスバー行のボタンの表示・非表示。無ければ null。</returns>
	public ToolBarLayout? LoadToolBarLayout()
	{
		return ReadState()?.ToolBar;
	}




	/// <summary>
	/// アドレスバー行のボタンの表示・非表示を JSON ファイルへ書き出す。他の項目を消さないよう、現在の状態を読み込んでこの設定だけを差し替えてから書き戻す。
	/// </summary>
	/// <param name="layout">保存するアドレスバー行のボタンの表示・非表示。</param>
	public void SaveToolBarLayout(ToolBarLayout layout)
	{
		var state = ReadState() ?? new SessionState();
		state.ToolBar = layout;
		WriteState(state);
	}




	/// <summary>
	/// JSON ファイルからセッション状態を読み込む。ファイルが無い場合や読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <returns>読み込んだセッション状態。読み込めなければ null。</returns>
	private SessionState? ReadState()
	{
		try
		{
			if (!File.Exists(filePath))
			{
				return null;
			}

			var json = File.ReadAllText(filePath);
			return JsonSerializer.Deserialize(json, SessionJsonContext.Default.SessionState);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			return null;
		}
	}




	/// <summary>
	/// セッション状態を JSON ファイルへ書き出す。保存先フォルダーが無ければ作成する。読み書きに失敗しても例外は投げず、保存を諦める。
	/// </summary>
	/// <param name="state">書き出すセッション状態。</param>
	private void WriteState(SessionState state)
	{
		try
		{
			var directory = Path.GetDirectoryName(filePath);
			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}

			var json = JsonSerializer.Serialize(state, SessionJsonContext.Default.SessionState);
			File.WriteAllText(filePath, json);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
		}
	}




	/// <summary>
	/// JSON ファイルへ読み書きするセッション状態の入れ物。項目を足すときはここへプロパティを加える。
	/// </summary>
	private sealed class SessionState
	{
		/// <summary>
		/// 前回表示していた現在地フォルダーのフルパス。
		/// </summary>
		public string? LastPath { get; set; }

		/// <summary>
		/// 前回表示していたサイドバーのペイン。保存がまだ無ければ null。
		/// </summary>
		public SidebarPane? ActivePane { get; set; }

		/// <summary>
		/// 前回の、サイドバーを表示するかどうかの状態。保存がまだ無ければ null。
		/// </summary>
		public bool? SidebarVisible { get; set; }

		/// <summary>
		/// 前回のサイドバーの幅(DIP)。保存がまだ無ければ null。
		/// </summary>
		public double? SidebarWidth { get; set; }

		/// <summary>
		/// 前回のコミットログの変更ファイル一覧ペインの幅(DIP)。保存がまだ無ければ null。
		/// </summary>
		public double? ChangesPanelWidth { get; set; }

		/// <summary>
		/// 前回の、隠しファイル・隠しフォルダーを表示するかどうかの設定。保存がまだ無ければ null。
		/// </summary>
		public bool? ShowHiddenFiles { get; set; }

		/// <summary>
		/// 前回の、お気に入りペインをツリー表示にするかどうかの設定。保存がまだ無ければ null。
		/// </summary>
		public bool? FavoritesTree { get; set; }

		/// <summary>
		/// 前回のアドレスバー行のボタンの表示・非表示。保存がまだ無ければ null。
		/// </summary>
		public ToolBarLayout? ToolBar { get; set; }
	}




	/// <summary>
	/// <see cref="SessionState"/> のシリアライズ情報を source-gen で生成するコンテキスト。トリム配布(PublishTrimmed)でも対象型のメンバが削られないよう、リフレクションではなくこの生成メタデータ経由で読み書きする。表示ペインの種類は列挙値のため、数値ではなく名前として読み書きし、列挙の増減や並べ替えがあっても保存済みの値を取り違えないようにする。SessionState が private のため、コンテキストもこのクラスの入れ子として持つ。
	/// </summary>
	[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
	[JsonSerializable(typeof(SessionState))]
	private sealed partial class SessionJsonContext : JsonSerializerContext
	{
	}
}
