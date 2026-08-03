// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App.Views;

/// <summary>
/// 設定 UI を Frame に載せて、ページ遷移の組み込みアニメーションで出し入れするための宿主ページ。ウィンドウ側で生成した <see cref="SettingsView"/> を <see cref="SetContent"/> で受け取って中身へ差し込む。
/// </summary>
/// <remarks>
/// 背景は透明にしてウィンドウの Mica をそのまま透かす。設定の表示中は本体(RootFrame)をウィンドウ側で畳むため、透明でも背後に本体は出ない。
/// </remarks>
public sealed partial class SettingsHostPage : Page
{
	public SettingsHostPage()
	{
		InitializeComponent();
	}




	/// <summary>
	/// ウィンドウ側で生成した設定 UI を中身に差し込む。ナビゲート直後に呼ぶ。XAML 要素はナビゲーションの引数で WinRT 境界を越えられないため、引数では渡さずここへ差し込む。
	/// </summary>
	/// <param name="content">差し込む設定 UI。</param>
	public void SetContent(UIElement? content)
	{
		Content = content;
	}
}
