// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// ディレクトリツリー上の 1 つのフォルダー(またはドライブ)を表す受け渡し用のデータ。
/// </summary>
/// <param name="Name">ツリーに表示する名前。</param>
/// <param name="FullPath">フォルダーのフルパス。</param>
/// <param name="IsHidden">隠し属性が付いているかどうか。true のフォルダーはツリーで半透明にして隠しであることを示す。</param>
public sealed record DirectoryEntry(string Name, string FullPath, bool IsHidden = false);
