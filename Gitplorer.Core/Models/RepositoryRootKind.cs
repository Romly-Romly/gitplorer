// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// git リポジトリの根の種類。いずれもコミットログを表示できる根である点は同じで、リポジトリの実体の置き方と他リポジトリとの関係で区別する。
/// </summary>
public enum RepositoryRootKind
{
	/// <summary>
	/// リポジトリの根ではない。
	/// </summary>
	None,

	/// <summary>
	/// 独立したリポジトリ。.git ディレクトリを持つ通常の作業ツリー、または git ディレクトリそのもの(bare リポジトリ)。
	/// </summary>
	Repository,

	/// <summary>
	/// サブモジュール。.git はファイル(gitfile)で、リポジトリの実体は親リポジトリの .git/modules 配下にある。
	/// </summary>
	Submodule,

	/// <summary>
	/// linked worktree。.git はファイル(gitfile)で、リポジトリの実体は本体の git ディレクトリの worktrees 配下にある。
	/// </summary>
	Worktree,
}
