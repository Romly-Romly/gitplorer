// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 作業ツリーの変更が、索引側(ステージ済み)と作業ツリー側(未ステージ)のどちらに属するか。変更ファイルにこの印を持たせ、ステージ・ステージ解除のどちらの操作の対象かを一意に定める。コミットの差分にはこの区別が無いため印を持たない。
/// </summary>
public enum WorkingTreeSide
{
	/// <summary>
	/// 未ステージ(索引と作業ツリーの差)。ステージする操作の対象。
	/// </summary>
	Unstaged,

	/// <summary>
	/// ステージ済み(HEAD と索引の差)。ステージ解除する操作の対象。
	/// </summary>
	Staged,
}
