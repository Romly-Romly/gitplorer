// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.ViewModels;

namespace Gitplorer.Core.Models;

/// <summary>
/// ファイル一覧の並び順の状態。並び替えの基準にする列と、昇順かどうかを持つ。フォルダーごとの並び順を覚えて永続化する際の 1 件ぶんの値として用いる。
/// </summary>
/// <param name="Column">並び替えの基準にする列。</param>
/// <param name="Ascending">昇順なら true、降順なら false。</param>
public sealed record FileSortState(FileSortColumn Column, bool Ascending);
