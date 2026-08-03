// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// OS があらかじめ用意しているフォルダー(デスクトップ・ダウンロード等) 1 つ分。表示名もフルパスも OS から引いた値をそのまま持つ。実際の在り処はユーザーの設定で移せるため、パスは起動のたびに引き直す。
/// </summary>
/// <param name="Name">場所ペインに表示する名前。OS の表示言語に沿った名前。</param>
/// <param name="FullPath">この場所が指すフォルダーのフルパス。選択時の移動先となる。</param>
public sealed record PlaceItem(string Name, string FullPath);
