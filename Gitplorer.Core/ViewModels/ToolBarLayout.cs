// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.ViewModels;

/// <summary>
/// アドレスバー行に並べるボタンの表示・非表示。行の右クリックメニューで切り替え、セッションの記憶として永続化する。
/// </summary>
/// <param name="ShowBackButton">戻るボタンを表示するかどうか。</param>
/// <param name="ShowForwardButton">進むボタンを表示するかどうか。</param>
/// <param name="ShowForwardDropDown">進むボタンに足取りのドロップダウンを添えるかどうか。false のときは進むボタンをドロップダウンの無いボタンとして出す。進むボタン自体を隠しているときは意味を持たない。</param>
/// <param name="ShowFavoriteButton">現在地のお気に入り登録を切り替えるボタンを表示するかどうか。</param>
/// <param name="ShowUpButton">上へボタンを表示するかどうか。この項目を持たない保存済みの JSON からも表示のままで復元できるよう、既定値を true にしている。</param>
/// <param name="ShowUpDropDown">上へボタンに上位フォルダー一覧のドロップダウンを添えるかどうか。false のときは上へボタンをドロップダウンの無いボタンとして出す。上へボタン自体を隠しているときは意味を持たない。既定値の理由は <paramref name="ShowUpButton"/> と同じ。</param>
public sealed record ToolBarLayout(bool ShowBackButton, bool ShowForwardButton, bool ShowForwardDropDown, bool ShowFavoriteButton, bool ShowUpButton = true, bool ShowUpDropDown = true);
