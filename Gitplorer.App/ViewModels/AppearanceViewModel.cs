// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using CommunityToolkit.Mvvm.ComponentModel;
using Gitplorer_App.Services;
using Microsoft.UI.Xaml;

namespace Gitplorer_App.ViewModels;

/// <summary>
/// アプリの外観設定(テーマと表示言語)を持つ ViewModel。設定画面の選択が束縛し、変更されると保存したうえで購読側へ通知する。
/// </summary>
/// <remarks>
/// テーマは <see cref="ElementTheme"/> という UI 框架依存の型を扱うため、Core 層ではなくガワ側に置く。
/// テーマの変更はウィンドウのルート要素へ即時適用できるが、表示言語は読み込み済みの UI へ動的に反映できないため、購読側(ウィンドウ)が再起動を促す。
/// </remarks>
public sealed partial class AppearanceViewModel : ObservableObject
{
	private readonly AppearanceStore store;

	private ElementTheme theme;

	/// <summary>
	/// 表示言語の選択。"ja" / "en" / "system"。
	/// </summary>
	private string language;

	/// <summary>
	/// 保存済みの設定で初期化する。保存がまだ無ければ、テーマ・言語ともにシステムに従う。
	/// </summary>
	/// <param name="store">外観設定の保存先。選択が変わるたびにここへ書き戻す。</param>
	public AppearanceViewModel(AppearanceStore store)
	{
		this.store = store;

		AppearanceState state = store.Load();
		theme = ParseTheme(state.Theme);
		language = ParseLanguage(state.Language);
	}




	/// <summary>
	/// テーマが変わったときに発火する。ウィンドウ側がこれを受けてルート要素へ適用する。
	/// </summary>
	public event EventHandler? ThemeChanged;




	/// <summary>
	/// 表示言語の選択が変わったときに発火する。ウィンドウ側がこれを受けて再起動を促す。
	/// </summary>
	public event EventHandler? LanguageChanged;




	/// <summary>
	/// 現在のテーマ。ウィンドウのルート要素の <see cref="FrameworkElement.RequestedTheme"/> へ適用する。<see cref="ElementTheme.Default"/> はシステム設定に従う。
	/// </summary>
	public ElementTheme Theme => theme;




	/// <summary>
	/// 現在の表示言語。"ja" / "en" / "system"。起動時の言語適用に使う。
	/// </summary>
	public string Language => language;




	/// <summary>
	/// テーマの選択(0=ライト, 1=ダーク, 2=システム設定に従う)。設定画面の ComboBox が束縛する。
	/// </summary>
	public int ThemeIndex
	{
		get => theme switch
		{
			ElementTheme.Light => 0,
			ElementTheme.Dark => 1,
			_ => 2,
		};
		set
		{
			ElementTheme selected = value switch
			{
				0 => ElementTheme.Light,
				1 => ElementTheme.Dark,
				_ => ElementTheme.Default,
			};

			if (theme == selected)
			{
				return;
			}

			theme = selected;
			OnPropertyChanged(nameof(ThemeIndex));
			OnPropertyChanged(nameof(Theme));
			Persist();
			ThemeChanged?.Invoke(this, EventArgs.Empty);
		}
	}




	/// <summary>
	/// 表示言語の選択(0=日本語, 1=English, 2=システムに合わせる)。設定画面の ComboBox が束縛する。
	/// </summary>
	public int LanguageIndex
	{
		get => language switch
		{
			"ja" => 0,
			"en" => 1,
			_ => 2,
		};
		set
		{
			string selected = value switch
			{
				0 => "ja",
				1 => "en",
				_ => "system",
			};

			if (language == selected)
			{
				return;
			}

			language = selected;
			OnPropertyChanged(nameof(LanguageIndex));
			OnPropertyChanged(nameof(Language));
			Persist();
			LanguageChanged?.Invoke(this, EventArgs.Empty);
		}
	}




	/// <summary>
	/// 現在の選択を保存する。設定画面には確定操作を置かず、選んだ時点で書き戻す。
	/// </summary>
	private void Persist()
	{
		store.Save(new AppearanceState { Theme = ThemeToString(theme), Language = language });
	}




	/// <summary>
	/// 保存された文字列をテーマへ解釈する。未知・未指定はシステム設定に従う(<see cref="ElementTheme.Default"/>)とする。
	/// </summary>
	private static ElementTheme ParseTheme(string? value)
	{
		return value switch
		{
			"light" => ElementTheme.Light,
			"dark" => ElementTheme.Dark,
			_ => ElementTheme.Default,
		};
	}




	/// <summary>
	/// テーマを保存用の文字列にする。
	/// </summary>
	private static string ThemeToString(ElementTheme value)
	{
		return value switch
		{
			ElementTheme.Light => "light",
			ElementTheme.Dark => "dark",
			_ => "system",
		};
	}




	/// <summary>
	/// 保存された文字列を表示言語へ解釈する。未知・未指定は OS の表示言語に合わせる(system)とする。
	/// </summary>
	private static string ParseLanguage(string? value)
	{
		return value switch
		{
			"ja" => "ja",
			"en" => "en",
			_ => "system",
		};
	}
}
