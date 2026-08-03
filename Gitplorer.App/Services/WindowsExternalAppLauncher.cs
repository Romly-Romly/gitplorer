// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.ComponentModel;
using System.Diagnostics;
using Gitplorer.Core.Models;
using Gitplorer.Core.Services;
using Gitplorer_App.Helpers;
using Microsoft.Win32;

namespace Gitplorer_App.Services;

/// <summary>
/// 外部アプリのカタログを Windows 上で組み上げ、フォルダーをそのアプリで開く。掲げるアプリを増やすときは <see cref="definitions"/> に 1 件足すだけでよく、メニューとツールバーの各所へは自動で並ぶ。
/// </summary>
public sealed class WindowsExternalAppLauncher : IExternalAppLauncher
{
	/// <summary>
	/// 実行ファイル名から導入先を引くレジストリのキー。アプリはインストール時にここへ自らの実行ファイルの在り処を登録する。
	/// </summary>
	private const string AppPathsKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";

	/// <summary>
	/// 掲げる外部アプリの定義。ここに並べた順にメニューへ現れる。
	/// </summary>
	private static readonly Definition[] definitions =
	[
		new(
			"vscode",
			"VS Code",
			() => FindByAppPath("code.exe"),
			(executable, path) => Launch(executable, path)),
		new(
			"gitkraken",
			"GitKraken",
			() => FindByProtocol("gitkraken"),
			(_, path) => LaunchUri("gitkraken://repo/" + path.Replace('\\', '/').Replace(" ", "%20"))),
		new(
			"sourcetree",
			"SourceTree",
			() => FindByProtocol("sourcetree"),
			(executable, path) => Launch(executable, "log", "-f", path)),
	];

	/// <summary>
	/// 「差分を表示」に掲げる外部の比較アプリの定義。ここに並べた順にメニューへ現れる。
	/// </summary>
	private static readonly DiffDefinition[] diffDefinitions =
	[
		new(
			"vscode-diff",
			"VS Code",
			() => FindByAppPath("code.exe"),
			(executable, request) => Launch(executable, "--diff", request.LeftPath, request.RightPath)),
		new(
			"winmerge",
			"WinMerge",
			() => FindByAppPath("WinMergeU.exe"),
			(executable, request) => Launch(executable, BuildWinMergeArguments(request))),
		new(
			"meld",
			"Meld",
			() => FindByAppPath("Meld.exe") ?? FindByKnownPaths(@"Meld\Meld.exe"),
			(executable, request) => Launch(executable, request.LeftPath, request.RightPath)),
	];

	/// <summary>
	/// この環境を調べて組み上げたカタログ。
	/// </summary>
	private readonly List<ExternalApp> apps = [];

	/// <summary>
	/// この環境を調べて組み上げた比較アプリのカタログ。
	/// </summary>
	private readonly List<ExternalApp> diffTools = [];

	/// <summary>
	/// アプリの識別子から、その定義と見つかった実行ファイルの在り処を引くための対応表。開く際に、どう起動すればよいかを引き当てるのに用いる。
	/// </summary>
	private readonly Dictionary<string, Resolved> resolved = new(StringComparer.Ordinal);

	/// <summary>
	/// 比較アプリの識別子から、その定義と見つかった実行ファイルの在り処を引くための対応表。
	/// </summary>
	private readonly Dictionary<string, DiffResolved> diffResolved = new(StringComparer.Ordinal);

	public WindowsExternalAppLauncher()
	{
		// アプリの在り処はレジストリを辿って調べる。導入の有無は動作中に変わりうるが、変わったところで次の起動で拾えばよく、メニューを開くたびに調べ直すほどのものではない。
		foreach (var definition in definitions)
		{
			var executable = definition.Locate();
			apps.Add(new ExternalApp(definition.Id, definition.DisplayName, executable is not null, executable));
			resolved[definition.Id] = new Resolved(definition, executable);
		}

		foreach (var definition in diffDefinitions)
		{
			var executable = definition.Locate();
			diffTools.Add(new ExternalApp(definition.Id, definition.DisplayName, executable is not null, executable));
			diffResolved[definition.Id] = new DiffResolved(definition, executable);
		}
	}




	public IReadOnlyList<ExternalApp> Apps => apps;




	public IReadOnlyList<ExternalApp> DiffTools => diffTools;




	/// <summary>
	/// 指定のフォルダーを外部アプリで開く。
	/// </summary>
	/// <param name="app">開く相手のアプリ。</param>
	/// <param name="path">開くフォルダーのフルパス。</param>
	/// <returns>開けなかった理由。開けたなら null。</returns>
	public string? Open(ExternalApp app, string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return null;
		}

		if (!resolved.TryGetValue(app.Id, out var entry) || entry.Executable is null)
		{
			return string.Format(Loc.Get("AppNotFound"), app.DisplayName);
		}

		try
		{
			Process.Start(entry.Definition.BuildLaunch(entry.Executable, path));
			return null;
		}
		catch (Win32Exception)
		{
			return string.Format(Loc.Get("OpenWithAppFailed"), path, app.DisplayName);
		}
	}




	/// <summary>
	/// 左右のファイルの差分を外部の比較アプリで開く。
	/// </summary>
	/// <param name="app">開く相手のアプリ。</param>
	/// <param name="request">比較アプリへ渡す左右のファイルの指定。</param>
	/// <returns>開けなかった理由。開けたなら null。</returns>
	public string? OpenDiff(ExternalApp app, DiffToolRequest request)
	{
		if (!diffResolved.TryGetValue(app.Id, out var entry) || entry.Executable is null)
		{
			return string.Format(Loc.Get("AppNotFound"), app.DisplayName);
		}

		try
		{
			Process.Start(entry.Definition.BuildLaunch(entry.Executable, request));
			return null;
		}
		catch (Win32Exception)
		{
			return string.Format(Loc.Get("DiffOpenFailed"), app.DisplayName);
		}
	}




	/// <summary>
	/// App Paths に登録された実行ファイルの在り処を引く。ユーザー単位の登録を先に見て、無ければ機械全体の登録を見る。
	/// </summary>
	/// <param name="executableName">引く実行ファイルの名前。</param>
	/// <returns>実行ファイルのフルパス。登録が無いか実体が消えていれば null。</returns>
	private static string? FindByAppPath(string executableName)
	{
		foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
		{
			using var key = root.OpenSubKey($@"{AppPathsKey}\{executableName}");
			if (key?.GetValue(null) is string value)
			{
				// 登録された値は引用符で囲まれていることも、環境変数を含むこともあるため、いずれも解いてから実体を確かめる。
				var path = Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
				if (File.Exists(path))
				{
					return path;
				}
			}
		}

		return null;
	}




	/// <summary>
	/// プロトコルハンドラーとして登録された実行ファイルの在り処を引く。GitKraken や SourceTree のように、自らの URI 形式をシェルへ登録するアプリは、この登録から実行ファイルを辿れる。
	/// </summary>
	/// <param name="scheme">アプリが登録している URI のスキーム。</param>
	/// <returns>実行ファイルのフルパス。登録が無いか実体が消えていれば null。</returns>
	private static string? FindByProtocol(string scheme)
	{
		using var key = Registry.ClassesRoot.OpenSubKey($@"{scheme}\shell\open\command");
		if (key?.GetValue(null) is not string command)
		{
			return null;
		}

		var path = ParseExecutable(command);
		return path is not null && File.Exists(path) ? path : null;
	}




	/// <summary>
	/// シェルへ登録されたコマンド行から、先頭の実行ファイルのパスを取り出す。引用符で囲まれていればその中身を、囲まれていなければ最初の空白までを実行ファイルとみなす。
	/// </summary>
	/// <param name="command">コマンド行。</param>
	/// <returns>実行ファイルのパス。取り出せなければ null。</returns>
	private static string? ParseExecutable(string command)
	{
		var text = command.Trim();
		if (text.StartsWith('"'))
		{
			var closing = text.IndexOf('"', 1);
			return closing > 1 ? Environment.ExpandEnvironmentVariables(text[1..closing]) : null;
		}

		var space = text.IndexOf(' ');
		var path = space < 0 ? text : text[..space];
		return path.Length == 0 ? null : Environment.ExpandEnvironmentVariables(path);
	}




	/// <summary>
	/// 定番のインストール先を直接当たって実行ファイルの在り処を探す。Meld のように App Paths への登録が当てにならないアプリの拾い方。Program Files(64bit/32bit)とユーザー単位のインストール先(%LOCALAPPDATA%\Programs)を順に見る。
	/// </summary>
	/// <param name="relativePath">インストール先の根からの相対パス。</param>
	/// <returns>実行ファイルのフルパス。どこにも無ければ null。</returns>
	private static string? FindByKnownPaths(string relativePath)
	{
		string[] roots =
		[
			Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
			Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
			System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
		];

		foreach (var root in roots)
		{
			if (root.Length == 0)
			{
				continue;
			}

			var path = System.IO.Path.Combine(root, relativePath);
			if (File.Exists(path))
			{
				return path;
			}
		}

		return null;
	}




	/// <summary>
	/// WinMerge へ渡す引数を組む。/e は Esc で閉じられるように、/u は最近使ったファイルの履歴を汚さないように指定する。/dl /dr でパネルの見出しを一時ファイルのパスの代わりの説明にし、編集する側ではないパネルは /wl /wr で読み取り専用として開かせる。
	/// </summary>
	/// <param name="request">比較アプリへ渡す左右のファイルの指定。</param>
	/// <returns>WinMerge へ渡す引数の並び。</returns>
	private static string[] BuildWinMergeArguments(DiffToolRequest request)
	{
		var arguments = new List<string> { "/e", "/u", "/dl", request.LeftLabel, "/dr", request.RightLabel };
		if (request.LeftReadOnly)
		{
			arguments.Add("/wl");
		}

		if (request.RightReadOnly)
		{
			arguments.Add("/wr");
		}

		arguments.Add(request.LeftPath);
		arguments.Add(request.RightPath);
		return arguments.ToArray();
	}




	/// <summary>
	/// 実行ファイルを引数付きで起動する指定を組む。ArgumentList を使い、空白を含むパスの引用符付けはランタイムに任せる。
	/// </summary>
	/// <param name="executable">起動する実行ファイルのフルパス。</param>
	/// <param name="arguments">渡す引数。</param>
	/// <returns>起動の指定。</returns>
	private static ProcessStartInfo Launch(string executable, params string[] arguments)
	{
		var startInfo = new ProcessStartInfo(executable);
		foreach (var argument in arguments)
		{
			startInfo.ArgumentList.Add(argument);
		}

		return startInfo;
	}




	/// <summary>
	/// URI をシェルへ委ねて開く指定を組む。プロトコルハンドラーを介して起動するアプリに用いる。
	/// </summary>
	/// <param name="uri">開く URI。</param>
	/// <returns>起動の指定。</returns>
	private static ProcessStartInfo LaunchUri(string uri)
	{
		return new ProcessStartInfo(uri) { UseShellExecute = true };
	}




	/// <summary>
	/// 外部アプリ 1 件の定義。この環境での見つけ方と、フォルダーの開き方を束ねる。
	/// </summary>
	/// <param name="Id">アプリを見分ける識別子。</param>
	/// <param name="DisplayName">メニューに掲げる表示名。</param>
	/// <param name="Locate">アプリの実行ファイルを探す。見つからなければ null を返す。</param>
	/// <param name="BuildLaunch">実行ファイルの在り処と開くフォルダーから、起動の指定を組む。プロトコル経由で開くアプリは実行ファイルを使わず、その在り処は導入の有無とアイコンのためだけに用いる。</param>
	private sealed record Definition(string Id, string DisplayName, Func<string?> Locate, Func<string, string, ProcessStartInfo> BuildLaunch);




	/// <summary>
	/// 定義と、この環境で見つかった実行ファイルの在り処の組。
	/// </summary>
	/// <param name="Definition">アプリの定義。</param>
	/// <param name="Executable">実行ファイルのフルパス。見つからなければ null。</param>
	private sealed record Resolved(Definition Definition, string? Executable);




	/// <summary>
	/// 外部の比較アプリ 1 件の定義。この環境での見つけ方と、左右のファイルの差分の開き方を束ねる。
	/// </summary>
	/// <param name="Id">アプリを見分ける識別子。</param>
	/// <param name="DisplayName">メニューに掲げる表示名。</param>
	/// <param name="Locate">アプリの実行ファイルを探す。見つからなければ null を返す。</param>
	/// <param name="BuildLaunch">実行ファイルの在り処と左右のファイルの指定から、起動の指定を組む。</param>
	private sealed record DiffDefinition(string Id, string DisplayName, Func<string?> Locate, Func<string, DiffToolRequest, ProcessStartInfo> BuildLaunch);




	/// <summary>
	/// 比較アプリの定義と、この環境で見つかった実行ファイルの在り処の組。
	/// </summary>
	/// <param name="Definition">アプリの定義。</param>
	/// <param name="Executable">実行ファイルのフルパス。見つからなければ null。</param>
	private sealed record DiffResolved(DiffDefinition Definition, string? Executable);
}
