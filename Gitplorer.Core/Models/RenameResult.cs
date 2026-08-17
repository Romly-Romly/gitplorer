// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 項目の改名を試みた結果。成功したときは改名後の項目を持ち、失敗したときは理由の区分と、OS が報せた詳細メッセージ(あれば)を持つ。
/// </summary>
/// <param name="Entry">改名後の項目。失敗したときは null。</param>
/// <param name="Failure">失敗の理由の区分。成功したときは <see cref="RenameFailure.None"/>。</param>
/// <param name="Detail">OS が報せた失敗の詳細メッセージ。例外を伴わない失敗では null。</param>
public sealed record RenameResult(FileSystemEntry? Entry, RenameFailure Failure, string? Detail);
