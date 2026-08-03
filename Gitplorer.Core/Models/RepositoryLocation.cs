// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 検出された git リポジトリの位置情報。
/// </summary>
/// <param name="GitPath">.git ディレクトリのパス。</param>
/// <param name="WorkingDirectory">作業ツリーのルートディレクトリ。bare リポジトリでは null になりうるため、その場合は .git パスを補う。</param>
/// <param name="IsBare">bare リポジトリかどうか。</param>
public sealed record RepositoryLocation(string GitPath, string WorkingDirectory, bool IsBare);
