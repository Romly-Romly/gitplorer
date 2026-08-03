// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// 1 つの変更を外部の比較アプリへ渡すための、左右のファイルの指定。左を変更前、右を変更後とする。コミットや索引の内容はファイルとして存在しないため、あらかじめ一時ファイルへ書き出したパスを渡す。
/// </summary>
/// <param name="LeftPath">左(変更前)に見せるファイルのフルパス。</param>
/// <param name="LeftLabel">左のパネルに掲げる説明。一時ファイルの無粋なパスの代わりに、元の相対パスとどの時点かを示す。</param>
/// <param name="LeftReadOnly">左が編集する側ではない(一時ファイルへ書き出した控えである)ことを示す。対応する比較アプリでは読み取り専用として開かせる。</param>
/// <param name="RightPath">右(変更後)に見せるファイルのフルパス。作業ツリーの変更では実ファイルを指す。</param>
/// <param name="RightLabel">右のパネルに掲げる説明。</param>
/// <param name="RightReadOnly">右が編集する側ではないことを示す。</param>
public sealed record DiffToolRequest(string LeftPath, string LeftLabel, bool LeftReadOnly, string RightPath, string RightLabel, bool RightReadOnly);
