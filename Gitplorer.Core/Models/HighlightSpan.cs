// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 文字列の中で強調表示する 1 区間。検索語にヒットした箇所をハイライトするために、ヒットした連続する文字の範囲を開始位置と長さで表す。ファイル名検索の結果表示で、名前のどの部分が一致したかを塗り分けるのに用いる。
/// </summary>
/// <param name="Start">強調区間の開始位置(先頭からの文字数)。</param>
/// <param name="Length">強調区間の長さ(文字数)。</param>
public readonly record struct HighlightSpan(int Start, int Length);
