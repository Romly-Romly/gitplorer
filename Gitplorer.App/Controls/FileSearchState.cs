// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.ComponentModel;

namespace Gitplorer_App.Controls;

/// <summary>
/// ファイル名検索の検索語を、ファイル一覧の各行のテンプレートへ配るための共有値。データテンプレートは名前スコープの隔たりからページの ViewModel へ直接束縛できないため、リソースに置いたこの実体を介して検索語を配る。ページが ViewModel の <see cref="Gitplorer.Core.ViewModels.ShellViewModel.FileSearchQuery"/> の変化を拾って <see cref="Query"/> を書き込み、各行の名前は <see cref="SearchHighlight"/> の付加プロパティ越しにこの値を受け取ってヒット箇所を塗り分ける。
/// </summary>
public sealed class FileSearchState : INotifyPropertyChanged
{
	private string query = string.Empty;

	/// <summary>
	/// プロパティの変化通知。各行のハイライトを最新の検索語へ追随させるために発火する。
	/// </summary>
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>
	/// 現在の検索語。ページが ViewModel の値に合わせて書き込む。空のときは各行を素の表示(ハイライト無し)に戻す。
	/// </summary>
	public string Query
	{
		get => query;
		set
		{
			if (query == value)
			{
				return;
			}

			query = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Query)));
		}
	}
}
