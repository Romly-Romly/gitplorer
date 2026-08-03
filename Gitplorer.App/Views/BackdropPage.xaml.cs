// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App.Views;

/// <summary>
/// 設定オーバーレイ用 Frame の待機ページ。透明な土台として置き、設定を閉じる(GoBack)操作の到達先にする。土台が見えている間は Frame の当たり判定を切り、本体側へ操作を通す。
/// </summary>
public sealed partial class BackdropPage : Page
{
	public BackdropPage()
	{
		InitializeComponent();
	}
}
