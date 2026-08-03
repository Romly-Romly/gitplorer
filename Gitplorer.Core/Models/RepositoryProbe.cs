// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// フォルダーが git 管理下かを調べた結果の区分。「git 管理下ではない」と「一時的に開けなかった」を取り違えると、ロック中の既存リポジトリを非管理と誤判定してしまうため、両者を別の区分として扱う。
/// </summary>
public enum RepositoryDetection
{
	/// <summary>
	/// リポジトリを検出し、開くことができた。位置情報を伴う。
	/// </summary>
	Found,

	/// <summary>
	/// このフォルダーは git 管理下ではない。上位方向のどこにも .git が見つからなかったことをもって確定する。
	/// </summary>
	Absent,

	/// <summary>
	/// .git は所在するか、あるいは所在の判定自体ができなかったが、いずれにせよ今回はリポジトリを開けなかった。一時的なロックやアクセス不可の可能性があるため、リポジトリかどうかの判定を保留する。
	/// </summary>
	Unavailable,
}


/// <summary>
/// フォルダーが git 管理下かを調べた結果。区分に応じて、開けたときは位置情報を、開けなかったが .git の所在は掴めたときはその .git パスを伴う。所在を掴めていれば、判定を保留したまま監視を保ち、次の変化で読み直して回復できる。
/// </summary>
/// <param name="Detection">判定の区分。</param>
/// <param name="Location">リポジトリを開けたときの位置情報。開けなかったときは null。</param>
/// <param name="GitPath">検出できた .git ディレクトリのパス。所在すら掴めなかったときは null。判定を保留するときに監視対象を保つために用いる。</param>
public readonly record struct RepositoryProbe(RepositoryDetection Detection, RepositoryLocation? Location, string? GitPath)
{
	/// <summary>
	/// このフォルダーは git 管理下ではないと確定した結果。
	/// </summary>
	public static readonly RepositoryProbe Absent = new(RepositoryDetection.Absent, null, null);

	/// <summary>
	/// リポジトリを検出し開けたことを表す結果を作る。
	/// </summary>
	/// <param name="location">検出したリポジトリの位置情報。</param>
	/// <returns>検出済みの結果。</returns>
	public static RepositoryProbe Found(RepositoryLocation location)
	{
		return new RepositoryProbe(RepositoryDetection.Found, location, location.GitPath);
	}




	/// <summary>
	/// リポジトリを開けず判定を保留することを表す結果を作る。掴めた .git パスがあれば伴わせ、監視を保つ手掛かりにする。
	/// </summary>
	/// <param name="gitPath">検出できた .git ディレクトリのパス。所在を掴めなかったときは null。</param>
	/// <returns>判定保留の結果。</returns>
	public static RepositoryProbe Unavailable(string? gitPath)
	{
		return new RepositoryProbe(RepositoryDetection.Unavailable, null, gitPath);
	}
}
