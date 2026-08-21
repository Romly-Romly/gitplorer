// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Services;

namespace Gitplorer.Core.ViewModels;

/// <summary>
/// ウィンドウを 1 枚開くときの指示。表示するフォルダー、クライアント領域の最初のビュー、サイドバーの表示状態、引き継ぐセッション状態を指定できる。コマンドライン引数から読み取るほか、起動時のセッション復元や新しいウィンドウを開く操作でも組み立てる。
/// </summary>
public sealed class StartupOptions
{
	/// <summary>
	/// 起動時に表示するフォルダーのフルパス。指定が無いとき、または指定されたパスが実在しないときは null で、その場合は前回のセッションの現在地フォルダーへ復帰する。
	/// </summary>
	public string? TargetPath { get; init; }

	/// <summary>
	/// 起動時にクライアント領域へ表示するビュー。指定が無いときは null で、その場合は通常の決まり方(リポジトリごとの記憶、初訪問ならコミットログ)に従う。
	/// </summary>
	public ClientView? View { get; init; }

	/// <summary>
	/// 起動時にサイドバーを表示するかどうか。指定が無いときは null で、その場合は前回のセッションの表示状態に従う。
	/// </summary>
	public bool? SidebarVisible { get; init; }

	/// <summary>
	/// このウィンドウが引き継ぐセッション状態。セッション復元では記録済みの状態(採番済み)を、新しいウィンドウを開く操作では開き元の状態の写し(未採番)を渡す。null なら引き継ぐものが無く、既定の設えで開く。
	/// </summary>
	public WindowSessionState? SessionState { get; init; }




	/// <summary>
	/// コマンドライン引数を読み解いて起動時の指示を組み立てる。書式は「[フォルダーパス] [--view log|files|split] [--sidebar show|hide]」で、各オプションは「--view log」の分離形と「--view=log」の連結形の両方を受け付ける。未知のオプション・2 つ目以降のパス・解釈できない値は黙って無視し、引数がどう壊れていても起動自体は通常どおり続けられるようにする。
	/// </summary>
	/// <param name="args">実行ファイル自身のパスを除いたコマンドライン引数。</param>
	/// <returns>読み取った起動時の指示。</returns>
	public static StartupOptions Parse(IReadOnlyList<string> args)
	{
		string? targetPath = null;
		var pathSpecified = false;
		ClientView? view = null;
		bool? sidebarVisible = null;

		for (var i = 0; i < args.Count; i++)
		{
			var arg = args[i];

			if (arg.Equals("--view", StringComparison.OrdinalIgnoreCase))
			{
				if (i + 1 < args.Count)
				{
					i += 1;
					view = ParseView(args[i]) ?? view;
				}

				continue;
			}

			if (arg.StartsWith("--view=", StringComparison.OrdinalIgnoreCase))
			{
				view = ParseView(arg["--view=".Length..]) ?? view;
				continue;
			}

			if (arg.Equals("--sidebar", StringComparison.OrdinalIgnoreCase))
			{
				if (i + 1 < args.Count)
				{
					i += 1;
					sidebarVisible = ParseSidebar(args[i]) ?? sidebarVisible;
				}

				continue;
			}

			if (arg.StartsWith("--sidebar=", StringComparison.OrdinalIgnoreCase))
			{
				sidebarVisible = ParseSidebar(arg["--sidebar=".Length..]) ?? sidebarVisible;
				continue;
			}

			// オプションでない最初の引数を表示対象のパスとして扱う。解釈に失敗しても、後続の引数をパスとして拾い直すことはしない。
			if (!pathSpecified && !arg.StartsWith('-'))
			{
				pathSpecified = true;
				targetPath = ResolveTargetPath(arg);
			}
		}

		return new StartupOptions { TargetPath = targetPath, View = view, SidebarVisible = sidebarVisible };
	}




	/// <summary>
	/// --view の値を読み解く。大文字・小文字は区別しない。
	/// </summary>
	/// <param name="value">--view に添えられた値。</param>
	/// <returns>対応するビュー。解釈できなければ null。</returns>
	private static ClientView? ParseView(string value)
	{
		if (value.Equals("log", StringComparison.OrdinalIgnoreCase))
		{
			return ClientView.Log;
		}

		if (value.Equals("files", StringComparison.OrdinalIgnoreCase))
		{
			return ClientView.Files;
		}

		if (value.Equals("split", StringComparison.OrdinalIgnoreCase))
		{
			return ClientView.Split;
		}

		return null;
	}




	/// <summary>
	/// --sidebar の値を読み解く。大文字・小文字は区別しない。
	/// </summary>
	/// <param name="value">--sidebar に添えられた値。</param>
	/// <returns>表示するなら true、畳むなら false。解釈できなければ null。</returns>
	private static bool? ParseSidebar(string value)
	{
		if (value.Equals("show", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}

		if (value.Equals("hide", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		return null;
	}




	/// <summary>
	/// パス引数を表示対象のフォルダーのフルパスへ解決する。相対パスは作業ディレクトリを基準に解決するため、ターミナルから「.」などで現在地を渡せる。ファイルのパスが渡されたときは、そのファイルを含むフォルダーを表示対象とする。
	/// </summary>
	/// <param name="argument">コマンドラインのパス引数。</param>
	/// <returns>表示対象のフォルダーのフルパス。実在しないパスや解釈できないパスのときは null。</returns>
	private static string? ResolveTargetPath(string argument)
	{
		// シェルによっては末尾が「\"」のパスを渡すと閉じ引用符が引数の中へ紛れ込むため、両端の引用符を取り除いてから解釈する。
		var trimmed = argument.Trim('"');
		if (trimmed.Length == 0)
		{
			return null;
		}

		string fullPath;
		try
		{
			fullPath = Path.GetFullPath(trimmed);
		}
		catch (Exception ex) when (ex is ArgumentException or PathTooLongException or NotSupportedException)
		{
			return null;
		}

		if (Directory.Exists(fullPath))
		{
			return fullPath;
		}

		if (File.Exists(fullPath))
		{
			return Path.GetDirectoryName(fullPath);
		}

		return null;
	}
}
