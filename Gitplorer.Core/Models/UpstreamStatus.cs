// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 現在チェックアウト中のブランチと、その上流(追跡先のリモート追跡枝)との進み・遅れの集計。ツールバーのブランチ表示に添える印と、上流の取り込みの可否の判断に用いる。
/// </summary>
/// <param name="UpstreamName">上流の表示名。"origin/main" のように追跡元を冠した名前になる。</param>
/// <param name="Ahead">現在のブランチが上流より進んでいる(上流に無いコミットを持つ)数。</param>
/// <param name="Behind">現在のブランチが上流より遅れている(上流だけが持つコミットの)数。</param>
public sealed record UpstreamStatus(string UpstreamName, int Ahead, int Behind);
