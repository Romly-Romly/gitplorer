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
	/// 「全般」の分類を指す識別子。XAML 側の NavigationViewItem の Tag と一致させる。
	/// </summary>
	public const string GeneralPage = "general";

	/// <summary>
	/// 「このアプリについて」の分類を指す識別子。XAML 側の NavigationViewItem の Tag と一致させる。
	/// </summary>
	public const string AboutPage = "about";

	/// <summary>
	/// 配布元のリポジトリの URL。「このアプリについて」のリポジトリ行から既定のブラウザーで開く。
	/// </summary>
	private const string RepositoryUrl = "https://github.com/Romly-Romly/gitplorer";

	/// <summary>
	/// アプリの外観設定。全般ページのテーマ選択・表示言語選択が束縛する。
	/// </summary>
	public AppearanceViewModel Appearance { get; }

	/// <summary>
	/// 設定 UI を組み立てる。
	/// </summary>
	/// <param name="appearance">全般ページのテーマ選択・表示言語選択が束縛する外観設定。</param>
	/// <param name="pageTag">最初に開く分類の識別子。<see cref="GeneralPage"/> または <see cref="AboutPage"/>。</param>
	public SettingsView(AppearanceViewModel appearance, string pageTag)
	{
		Appearance = appearance;
		InitializeComponent();

		SelectPage(pageTag);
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
	/// 指定した分類を左の一覧で選び、その中身を見せる。設定を開くときの初期表示と、既に開いている設定の分類を外から切り替えるときに呼ぶ。該当する分類が無ければ何もしない。
	/// </summary>
	/// <param name="pageTag">選ぶ分類の識別子。<see cref="GeneralPage"/> または <see cref="AboutPage"/>。</param>
	public void SelectPage(string pageTag)
	{
		foreach (var entry in SettingsNav.MenuItems.Concat(SettingsNav.FooterMenuItems))
		{
			if (entry is NavigationViewItem item && (item.Tag as string) == pageTag)
			{
				SettingsNav.SelectedItem = item;

				// 選択の反映は SelectionChanged 経由でも行われるが、左の一覧と中身が食い違わないようここでも直に当てる。
				ShowPage(pageTag);
				return;
			}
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
		PageGeneral.Visibility = tag == GeneralPage ? Visibility.Visible : Visibility.Collapsed;
		PageAbout.Visibility = tag == AboutPage ? Visibility.Visible : Visibility.Collapsed;
	}




	/// <summary>
	/// 「このアプリについて」のリポジトリ行が押されたとき、配布元のリポジトリを既定のブラウザーで開く。
	/// </summary>
	private async void OnRepositoryCardClick(object sender, RoutedEventArgs e)
	{
		await Windows.System.Launcher.LaunchUriAsync(new Uri(RepositoryUrl));
	}
}
