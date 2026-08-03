// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 履歴に記録された 1 つのフォルダー。一覧に表示する名前と、選択時の移動先となるフルパスを持つ。並びは新しい順で、同じフォルダーへ再訪したときは重複させず先頭へ引き上げる。
/// </summary>
/// <param name="Name">履歴一覧に表示する名前。</param>
/// <param name="FullPath">履歴が指すフォルダーのフルパス。選択時の移動先となる。</param>
public sealed record HistoryItem(string Name, string FullPath);
