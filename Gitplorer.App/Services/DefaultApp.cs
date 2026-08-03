// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Microsoft.UI.Xaml.Media;

namespace Gitplorer_App.Services;

/// <summary>
/// ファイルを開いたときにシェルが起動する既定のアプリ。「開く」メニューに掲げる表示名とアイコンを持つ。
/// </summary>
/// <param name="DisplayName">アプリの表示名。引けなければ null。</param>
/// <param name="Icon">アプリのアイコン。引けなければ null。</param>
public sealed record DefaultApp(string? DisplayName, ImageSource? Icon);
