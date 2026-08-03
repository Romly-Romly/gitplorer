// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.ComponentModel;
using Microsoft.UI.Xaml;

namespace Gitplorer_App.Controls;

/// <summary>
/// 一覧の 1 列分の表示・非表示を、列見出しと各行のテンプレートへ配るための共有値。データテンプレートは名前スコープの隔たりからページのフィールドへ直接束縛できないため、リソースに置いたこの実体を介して表示状態を配る。ページが列見出しの右クリックメニューでの切り替えを <see cref="IsVisible"/> へ書き込み、見出しと各行のセルが <see cref="Visibility"/> へ束縛して表示を揃える。セルは Auto 幅の列に固定幅で置かれるため、畳まれると列ごと幅 0 になる。
/// </summary>
public sealed class ColumnState : INotifyPropertyChanged
{
	private bool isVisible = true;

	/// <summary>
	/// プロパティの変化通知。列の表示・非表示の束縛を最新の値へ追随させるために発火する。
	/// </summary>
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>
	/// この列を表示するかどうか。ページが保存済みの値とメニューでの切り替えに合わせて書き込む。値が変わると <see cref="Visibility"/> の変化も併せて通知する。
	/// </summary>
	public bool IsVisible
	{
		get => isVisible;
		set
		{
			if (isVisible == value)
			{
				return;
			}

			isVisible = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsVisible)));
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Visibility)));
		}
	}

	/// <summary>
	/// この列のセルへ配る表示状態。表示なら Visible、非表示なら Collapsed。
	/// </summary>
	public Visibility Visibility => isVisible ? Visibility.Visible : Visibility.Collapsed;
}
