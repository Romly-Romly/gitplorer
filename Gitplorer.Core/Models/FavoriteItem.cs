// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// お気に入りに登録された 1 つのフォルダー。一覧に表示する名前と、選択時の移動先となるフルパスを持つ。
/// </summary>
/// <param name="Name">お気に入り一覧に表示する名前。</param>
/// <param name="FullPath">お気に入りが指すフォルダーのフルパス。選択時の移動先となる。</param>
public sealed record FavoriteItem(string Name, string FullPath);
