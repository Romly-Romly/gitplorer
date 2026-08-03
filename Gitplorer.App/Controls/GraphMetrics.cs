// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.ComponentModel;

namespace Gitplorer_App.Controls;

/// <summary>
/// コミットグラフの桁幅を、テンプレート内の各セルへ配るための共有値。データテンプレートは名前スコープの隔たりからページの ViewModel へ直接束縛できないため、リソースに置いたこの実体を介して桁幅を配る。ページが ViewModel の最大レーン数の変化を拾って <see cref="LaneCount"/> を書き込み、各行・見出し・列見出しのグラフ桁が <see cref="ColumnWidth"/> へ束縛して幅を揃える。
/// </summary>
public sealed class GraphMetrics : INotifyPropertyChanged
{
	/// <summary>
	/// レーン 1 本あたりの横幅(DIP)。節点の桁位置もこの幅で刻む。桁から横座標への変換と桁幅の算出は、いずれもこの値を基準にする。
	/// </summary>
	public const double LaneWidth = 14;

	private int laneCount;

	/// <summary>
	/// プロパティの変化通知。桁幅の束縛を最新の値へ追随させるために発火する。
	/// </summary>
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>
	/// 現在のグラフ全体で使う最大レーン数。ページが ViewModel の値に合わせて書き込む。値が変わると <see cref="ColumnWidth"/> の変化も併せて通知する。
	/// </summary>
	public int LaneCount
	{
		get => laneCount;
		set
		{
			if (laneCount == value)
			{
				return;
			}

			laneCount = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LaneCount)));
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ColumnWidth)));
		}
	}

	/// <summary>
	/// グラフ桁の横幅(DIP)。最大レーン数にレーン幅を掛けた値。各行・見出し・列見出しのグラフ桁をこの幅で揃える。
	/// </summary>
	public double ColumnWidth => laneCount * LaneWidth;
}
