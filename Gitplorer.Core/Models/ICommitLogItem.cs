// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットログの一覧に並べる 1 行を表す標識。実体は 1 件のコミット(<see cref="CommitInfo"/>)か、作業ツリーの未コミットの変更を示す WIP 行(<see cref="WorkingTreeEntry"/>)のいずれか。両者を同じ一覧の項目として扱えるようにするために設ける。
/// </summary>
public interface ICommitLogItem
{
}
