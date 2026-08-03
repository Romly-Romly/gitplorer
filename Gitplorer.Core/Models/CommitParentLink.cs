// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミット詳細に並べる親コミット 1 件ぶんのリンク。押すとその親をコミットログで選び直すため、飛び先を引き当てられるかどうかを併せて持つ。
/// </summary>
/// <param name="Sha">親コミットの完全なハッシュ。飛び先をコミットログから引き当てるのに用いる。</param>
/// <param name="ShortSha">親コミットの短縮ハッシュ。リンクの文字として表示する。</param>
/// <param name="CanJump">この親がコミットログに読み込まれていて、飛べるかどうか。読み込みは最新の一定件数までのため、それより古い親は飛び先が無く false になる。</param>
public sealed record CommitParentLink(string Sha, string ShortSha, bool CanJump);
