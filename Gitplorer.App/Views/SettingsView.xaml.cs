// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Reflection;
using Gitplorer_App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gitplorer_App.Views;

/// <summary>
/// 設定ページの中身。左の NavigationView で大分類を選び、選ばれた分類の中身だけを見せる。外観設定(テーマ・表示言語)はウィンドウから受け取り、各選択がこれを束縛する。
/// </summary>
public sealed partial class SettingsView : UserControl
{
	/// <summary>
	/// アプリの外観設定。全般ページのテーマ選択・表示言語選択が束縛する。
	/// </summary>
	public AppearanceViewModel Appearance { get; }

	public SettingsView(AppearanceViewModel appearance)
	{
		Appearance = appearance;
		InitializeComponent();

		// 初期表示は先頭の分類(全般)。選択を入れると SelectionChanged 経由で対応するページが出る。
		SettingsNav.SelectedItem = SettingsNav.MenuItems[0];
	}




	/// <summary>
	/// 「このアプリについて」に出す「アプリ名 バージョン」の文字列。バージョンは情報バージョン(AssemblyInformationalVersion)から組み立て、ビルドメタデータ(+ 以降に付くコミットハッシュ等)は表示に不要なため落とす。
	/// </summary>
	public string AppNameVersionText
	{
		get
		{
			const string appName = "Gitplorer";
			var informational = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

			if (string.IsNullOrEmpty(informational))
			{
				return appName;
			}

			var plus = informational.IndexOf('+');
			var version = plus >= 0 ? informational[..plus] : informational;
			return $"{appName} {version}";
		}
	}




	/// <summary>
	/// NavigationView の選択が変わったら、選ばれた分類(Tag)に対応するページだけを見せる。
	/// </summary>
	private void OnNavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
	{
		if (args.SelectedItem is NavigationViewItem item && item.Tag is string tag)
		{
			ShowPage(tag);
		}
	}




	/// <summary>
	/// 指定した分類のページだけを表示し、他を畳む。
	/// </summary>
	/// <param name="tag">表示する分類の識別子。</param>
	private void ShowPage(string tag)
	{
		PageGeneral.Visibility = tag == "general" ? Visibility.Visible : Visibility.Collapsed;
		PageAbout.Visibility = tag == "about" ? Visibility.Visible : Visibility.Collapsed;
	}
}
