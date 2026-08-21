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
	/// 記録されているウィンドウのセッション状態をすべて JSON ファイルから読み込む。記録がまだ無い場合や読み書き・解析に失敗した場合は空の一覧を返す。
	/// </summary>
	/// <returns>記録されているウィンドウのセッション状態の一覧。</returns>
	public IReadOnlyList<WindowSessionState> LoadWindows()
	{
		return ReadState()?.Windows ?? [];
	}




	/// <summary>
	/// ウィンドウの記録をすべて取り除いて JSON ファイルへ書き戻す。アプリ全体の設定は消さない。
	/// </summary>
	public void ClearWindows()
	{
		var state = ReadState() ?? new SessionState();
		state.Windows.Clear();
		WriteState(state);
	}




	/// <summary>
	/// ウィンドウのセッション状態を採番して記録へ加え、JSON ファイルへ書き戻す。番号は記録中の最大値の次を割り当てるため、閉じて空いた番号は再利用される。
	/// </summary>
	/// <param name="state">記録へ加えるウィンドウのセッション状態。<see cref="WindowSessionState.Id"/> へ採番した番号を書き込む。</param>
	/// <returns>採番した番号。</returns>
	public int AddWindow(WindowSessionState state)
	{
		var session = ReadState() ?? new SessionState();
		state.Id = session.Windows.Count == 0 ? 1 : session.Windows.Max(w => w.Id) + 1;
		session.Windows.Add(state);
		WriteState(session);
		return state.Id;
	}




	/// <summary>
	/// 指定した番号のウィンドウの記録を取り除き、JSON ファイルへ書き戻す。記録が無ければ何もしない。
	/// </summary>
	/// <param name="windowId">取り除くウィンドウの番号。</param>
	public void RemoveWindow(int windowId)
	{
		var state = ReadState();
		if (state is null || state.Windows.RemoveAll(w => w.Id == windowId) == 0)
		{
			return;
		}

		WriteState(state);
	}




	/// <summary>
	/// 指定したウィンドウの現在地フォルダーのフルパスを JSON ファイルへ書き出す。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="path">保存する現在地フォルダーのフルパス。</param>
	public void SaveWindowLastPath(int windowId, string path)
	{
		UpdateWindow(windowId, window => window.LastPath = path);
	}




	/// <summary>
	/// 指定したウィンドウのサイドバーの表示ペインを JSON ファイルへ書き出す。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="pane">保存するサイドバーの表示ペイン。</param>
	public void SaveWindowActivePane(int windowId, SidebarPane pane)
	{
		UpdateWindow(windowId, window => window.ActivePane = pane);
	}




	/// <summary>
	/// 指定したウィンドウの、サイドバーを表示するかどうかの状態を JSON ファイルへ書き出す。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="visible">サイドバーを表示するなら true、畳むなら false。</param>
	public void SaveWindowSidebarVisible(int windowId, bool visible)
	{
		UpdateWindow(windowId, window => window.SidebarVisible = visible);
	}




	/// <summary>
	/// 指定したウィンドウのサイドバーの幅(DIP)を JSON ファイルへ書き出す。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="width">保存するサイドバーの幅(DIP)。</param>
	public void SaveWindowSidebarWidth(int windowId, double width)
	{
		UpdateWindow(windowId, window => window.SidebarWidth = width);
	}




	/// <summary>
	/// 指定したウィンドウの変更ファイル一覧ペインの幅(DIP)を JSON ファイルへ書き出す。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="width">保存する変更ファイル一覧ペインの幅(DIP)。</param>
	public void SaveWindowChangesPanelWidth(int windowId, double width)
	{
		UpdateWindow(windowId, window => window.ChangesPanelWidth = width);
	}




	/// <summary>
	/// 指定したウィンドウの、分割表示でコミットログのペインが占める割合を JSON ファイルへ書き出す。
	/// </summary>
	/// <param name="windowId">保存先のウィンドウの番号。</param>
	/// <param name="ratio">保存する、上下の合計に対するコミットログのペインの割合(0〜1)。</param>
	public void SaveWindowSplitLogRatio(int windowId, double ratio)
	{
		UpdateWindow(windowId, window => window.SplitLogRatio = ratio);
	}




	/// <summary>
	/// 指定した番号のウィンドウのスロットへ変更を適用し、JSON ファイルへ書き戻す。他の項目を消さないよう、現在の状態を読み込んで該当スロットだけを書き換える。スロットが見付からなければその番号で作る。ファイルの記録と開いているウィンドウの食い違いで保存が空振りしないようにするため。
	/// </summary>
	/// <param name="windowId">書き換えるウィンドウの番号。</param>
	/// <param name="update">スロットへ適用する変更。</param>
	private void UpdateWindow(int windowId, Action<WindowSessionState> update)
	{
		var state = ReadState() ?? new SessionState();
		var window = state.Windows.FirstOrDefault(w => w.Id == windowId);

		if (window is null)
		{
			window = new WindowSessionState { Id = windowId };
			state.Windows.Add(window);
		}

		update(window);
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
	/// 保存済みの、ファイル一覧でフォルダーをファイルより先頭にまとめて並べるかどうかの設定を JSON ファイルから読み込む。保存がまだ無い場合や読み書き・解析に失敗した場合は null を返す。
	/// </summary>
	/// <returns>フォルダーを先頭にまとめるなら true、フォルダーとファイルを混ぜて並べるなら false。無ければ null。</returns>
	public bool? LoadSortFoldersFirst()
	{
		return ReadState()?.SortFoldersFirst;
	}




	/// <summary>
	/// ファイル一覧でフォルダーをファイルより先頭にまとめて並べるかどうかの設定を JSON ファイルへ書き出す。他の項目を消さないよう、現在の状態を読み込んでこの設定だけを差し替えてから書き戻す。
	/// </summary>
	/// <param name="foldersFirst">フォルダーを先頭にまとめるなら true、フォルダーとファイルを混ぜて並べるなら false。</param>
	public void SaveSortFoldersFirst(bool foldersFirst)
	{
		var state = ReadState() ?? new SessionState();
		state.SortFoldersFirst = foldersFirst;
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
	/// JSON ファイルからセッション状態を読み込む。ファイルが無い場合や読み書き・解析に失敗した場合は null を返す。ウィンドウ別の項目をファイル直下に 1 つずつ持つ以前の形式を読んだ場合は、その内容を 1 枚のウィンドウの記録として取り込み、以降の書き出しから今の形式だけにする。
	/// </summary>
	/// <returns>読み込んだセッション状態。読み込めなければ null。</returns>
	private SessionState? ReadState()
	{
		SessionState? state;

		try
		{
			if (!File.Exists(filePath))
			{
				return null;
			}

			var json = File.ReadAllText(filePath);
			state = JsonSerializer.Deserialize(json, SessionJsonContext.Default.SessionState);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			return null;
		}

		if (state is not null && state.Windows.Count == 0 &&
			(state.LastPath is not null || state.ActivePane is not null || state.SidebarVisible is not null || state.SidebarWidth is not null || state.ChangesPanelWidth is not null))
		{
			state.Windows.Add(new WindowSessionState
			{
				Id = 1,
				LastPath = state.LastPath,
				ActivePane = state.ActivePane,
				SidebarVisible = state.SidebarVisible,
				SidebarWidth = state.SidebarWidth,
				ChangesPanelWidth = state.ChangesPanelWidth,
			});

			// 取り込んだ項目は null にして、書き戻し時に以前の形式の項目が残らないようにする。
			state.LastPath = null;
			state.ActivePane = null;
			state.SidebarVisible = null;
			state.SidebarWidth = null;
			state.ChangesPanelWidth = null;
		}

		return state;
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
	/// JSON ファイルへ読み書きするセッション状態の入れ物。項目を足すときはここへプロパティを加える。ウィンドウごとの項目は <see cref="Windows"/> の各要素が持ち、ここへ直に置くのはアプリ全体で 1 つの設定だけ。
	/// </summary>
	private sealed class SessionState
	{
		/// <summary>
		/// 記録されているウィンドウのセッション状態。開いているウィンドウ 1 枚につき 1 要素。
		/// </summary>
		public List<WindowSessionState> Windows { get; set; } = [];

		/// <summary>
		/// 現在地フォルダーのフルパス。ウィンドウ別の項目をファイル直下に持つ以前の形式の読み込み専用で、読み込み時に <see cref="Windows"/> へ取り込み、書き出しには使わない。
		/// </summary>
		public string? LastPath { get; set; }

		/// <summary>
		/// サイドバーの表示ペイン。以前の形式の読み込み専用で、読み込み時に <see cref="Windows"/> へ取り込み、書き出しには使わない。
		/// </summary>
		public SidebarPane? ActivePane { get; set; }

		/// <summary>
		/// サイドバーを表示するかどうかの状態。以前の形式の読み込み専用で、読み込み時に <see cref="Windows"/> へ取り込み、書き出しには使わない。
		/// </summary>
		public bool? SidebarVisible { get; set; }

		/// <summary>
		/// サイドバーの幅(DIP)。以前の形式の読み込み専用で、読み込み時に <see cref="Windows"/> へ取り込み、書き出しには使わない。
		/// </summary>
		public double? SidebarWidth { get; set; }

		/// <summary>
		/// コミットログの変更ファイル一覧ペインの幅(DIP)。以前の形式の読み込み専用で、読み込み時に <see cref="Windows"/> へ取り込み、書き出しには使わない。
		/// </summary>
		public double? ChangesPanelWidth { get; set; }

		/// <summary>
		/// 前回の、隠しファイル・隠しフォルダーを表示するかどうかの設定。保存がまだ無ければ null。
		/// </summary>
		public bool? ShowHiddenFiles { get; set; }

		/// <summary>
		/// 前回の、ファイル一覧でフォルダーをファイルより先頭にまとめて並べるかどうかの設定。保存がまだ無ければ null。
		/// </summary>
		public bool? SortFoldersFirst { get; set; }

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
	/// <see cref="SessionState"/> のシリアライズ情報を source-gen で生成するコンテキスト。トリム配布(PublishTrimmed)でも対象型のメンバが削られないよう、リフレクションではなくこの生成メタデータ経由で読み書きする。表示ペインの種類は列挙値のため、数値ではなく名前として読み書きし、列挙の増減や並べ替えがあっても保存済みの値を取り違えないようにする。null のプロパティは書き出しから省き、読み込み専用の項目や未保存の項目がファイルに現れないようにする。SessionState が private のため、コンテキストもこのクラスの入れ子として持つ。
	/// </summary>
	[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
	[JsonSerializable(typeof(SessionState))]
	private sealed partial class SessionJsonContext : JsonSerializerContext
	{
	}
}
