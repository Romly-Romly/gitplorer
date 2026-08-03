// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;
using Gitplorer.Core.Services;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Gitplorer_App.Controls;

/// <summary>
/// コミットログの 1 行分のグラフを描くセル。コミット行では節点と線分を、グループ見出し行では通過レーンの縦線を、WIP 行では中空の節点と HEAD へ下ろす点線の始まりを描く。桁から横座標への変換は <see cref="GraphMetrics.LaneWidth"/> を基準にし、節点は行の縦中央に置く。上下の半分に分けて持つ線分を描くことで、隣り合う行の線が行境界で桁を合わせて連なる。装飾要素のため当たり判定からは外し、クリックは行の選択へ素通りさせる。
/// </summary>
public sealed class CommitGraphCell : Canvas
{
	/// <summary>
	/// 節点の半径(DIP)。
	/// </summary>
	private const double NodeRadius = 4;

	/// <summary>
	/// 線分と節点の輪郭の太さ(DIP)。
	/// </summary>
	private const double StrokeThickness = 2;

	/// <summary>
	/// 行き先の断たれた軌道を示す、節の下へ落とす切れ端の長さ(DIP)。行の下端までは届かず、次の行へ連ならない程度に短く採る。
	/// </summary>
	private const double SeveredStubLength = 7;

	/// <summary>
	/// <see cref="Mode"/> の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ModeProperty =
		DependencyProperty.Register(nameof(Mode), typeof(GraphCellMode), typeof(CommitGraphCell), new PropertyMetadata(GraphCellMode.Commit, OnGraphChanged));

	/// <summary>
	/// <see cref="Row"/> の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty RowProperty =
		DependencyProperty.Register(nameof(Row), typeof(CommitGraphRow), typeof(CommitGraphCell), new PropertyMetadata(null, OnGraphChanged));

	/// <summary>
	/// <see cref="Lanes"/> の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty LanesProperty =
		DependencyProperty.Register(nameof(Lanes), typeof(object), typeof(CommitGraphCell), new PropertyMetadata(null, OnGraphChanged));

	/// <summary>
	/// <see cref="WorkingTreeConnector"/> の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty WorkingTreeConnectorProperty =
		DependencyProperty.Register(nameof(WorkingTreeConnector), typeof(bool), typeof(CommitGraphCell), new PropertyMetadata(false, OnGraphChanged));

	/// <summary>
	/// <see cref="WorkingTreeSevered"/> の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty WorkingTreeSeveredProperty =
		DependencyProperty.Register(nameof(WorkingTreeSevered), typeof(bool), typeof(CommitGraphCell), new PropertyMetadata(false, OnGraphChanged));

	public CommitGraphCell()
	{
		// グラフは装飾であり、クリックは下の行の選択へ委ねる。
		IsHitTestVisible = false;

		// 桁幅の束縛が変わって大きさが定まった時点、および行の高さが決まった時点で描き直す。
		SizeChanged += (_, _) => Redraw();
	}

	/// <summary>
	/// このセルが描く内容の区分。コミット行・見出し行・WIP 行で描き分ける。
	/// </summary>
	public GraphCellMode Mode
	{
		get => (GraphCellMode)GetValue(ModeProperty);
		set => SetValue(ModeProperty, value);
	}

	/// <summary>
	/// コミット行の描画データ。<see cref="GraphCellMode.Commit"/> のときに節点と線分を描くのに用いる。
	/// </summary>
	public CommitGraphRow? Row
	{
		get => (CommitGraphRow?)GetValue(RowProperty);
		set => SetValue(RowProperty, value);
	}

	/// <summary>
	/// 見出しを貫く通過レーン。<see cref="GraphCellMode.Header"/> のときに縦線を描くのに用いる。<see cref="IReadOnlyList{GraphLane}"/> を想定する。
	/// </summary>
	public IReadOnlyList<GraphLane>? Lanes
	{
		get => GetValue(LanesProperty) as IReadOnlyList<GraphLane>;
		set => SetValue(LanesProperty, value);
	}




	/// <summary>
	/// WIP 行の節点から下端へ、HEAD へ下ろす点線の始まりを引くかどうか。行の下端から先はグラフのレーンが受け持ち、見出しやコミット行を貫いて HEAD の節点まで連なる。<see cref="GraphCellMode.WorkingTree"/> の区分でのみ用いる。
	/// </summary>
	public bool WorkingTreeConnector
	{
		get => (bool)GetValue(WorkingTreeConnectorProperty);
		set => SetValue(WorkingTreeConnectorProperty, value);
	}




	/// <summary>
	/// WIP 行の節点の下へ、行き先(HEAD)が読み込み済みの範囲の外にあることを示す短い切れ端を落とすかどうか。<see cref="WorkingTreeConnector"/> とは択一で、<see cref="GraphCellMode.WorkingTree"/> の区分でのみ用いる。
	/// </summary>
	public bool WorkingTreeSevered
	{
		get => (bool)GetValue(WorkingTreeSeveredProperty);
		set => SetValue(WorkingTreeSeveredProperty, value);
	}




	/// <summary>
	/// いずれかの描画データが変わったとき、そのセルを描き直す。
	/// </summary>
	/// <param name="d">変化のあったセル。</param>
	/// <param name="e">変化の内容。</param>
	private static void OnGraphChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		((CommitGraphCell)d).Redraw();
	}




	/// <summary>
	/// 現在の区分と描画データ、そして確定した大きさに合わせて、線分と節点を組み立て直す。大きさがまだ定まっていないときは何もしない。
	/// </summary>
	private void Redraw()
	{
		Children.Clear();

		double height = ActualHeight;
		if (height <= 0)
		{
			return;
		}

		switch (Mode)
		{
			case GraphCellMode.Commit:
				DrawCommit(height);
				break;

			case GraphCellMode.Header:
				DrawHeader(height);
				break;

			case GraphCellMode.WorkingTree:
				DrawWorkingTree(height);
				break;
		}
	}




	/// <summary>
	/// コミット行を描く。上下の半分に分かれた線分をそれぞれ引き、行の縦中央に節点を置く。
	/// </summary>
	/// <param name="height">行の高さ(DIP)。</param>
	private void DrawCommit(double height)
	{
		if (Row is not CommitGraphRow row)
		{
			return;
		}

		double mid = height / 2;
		foreach (var segment in row.Segments)
		{
			double y1 = segment.IsTopHalf ? 0 : mid;
			double y2 = segment.IsTopHalf ? mid : height;
			AddLine(ColumnX(segment.FromColumn), y1, ColumnX(segment.ToColumn), y2, segment.ColorIndex, segment.IsDashed);
		}

		// 行き先の断たれた軌道は、節の下へ短い破線を落として途切れさせ、続きが下方の未読込にあることを示す。節が上に重なるよう、節より先に引く。
		if (row.HasSeveredParent)
		{
			double x = ColumnX(row.NodeColumn);
			AddLine(x, mid, x, Math.Min(mid + SeveredStubLength, height), row.NodeColorIndex, dashed: true);
		}

		// スタッシュの節は、実体がコミットでも並のコミットと見分けられるよう箱形で描く。HEAD の節は現在地として二重丸で際立たせる。それ以外は塗りの丸。スタッシュは HEAD になりえないため、三者は排他に選べる。
		if (row.IsStashNode)
		{
			AddBoxNode(ColumnX(row.NodeColumn), mid, row.NodeColorIndex);
		}
		else if (row.IsHeadNode)
		{
			AddHeadNode(ColumnX(row.NodeColumn), mid, row.NodeColorIndex);
		}
		else
		{
			AddNode(ColumnX(row.NodeColumn), mid, row.NodeColorIndex, filled: true);
		}
	}




	/// <summary>
	/// グループ見出し行を描く。貫く各レーンを、行の全高にわたる縦線として引く。
	/// </summary>
	/// <param name="height">見出し行の高さ(DIP)。</param>
	private void DrawHeader(double height)
	{
		if (Lanes is not IReadOnlyList<GraphLane> lanes)
		{
			return;
		}

		foreach (var lane in lanes)
		{
			double x = ColumnX(lane.Column);
			AddLine(x, 0, x, height, lane.ColorIndex, lane.IsDashed);
		}
	}




	/// <summary>
	/// WIP 行を描く。作業ツリーの変更を、まだコミットになっていない先端として左端に中空の節点で示す。WIP のレーンは常に桁 0 に起きるため、節点も桁 0 に置く。HEAD へ下ろす点線が始まるときは節点から下端へ引き、下の行のレーンと連ねる。行き先が読み込み済みの範囲の外のときは、短い切れ端だけを落として途切れさせる。節点が線の上へ重なるよう、線を先に引く。
	/// </summary>
	/// <param name="height">WIP 行の高さ(DIP)。</param>
	private void DrawWorkingTree(double height)
	{
		double x = ColumnX(0);
		double mid = height / 2;

		if (WorkingTreeConnector)
		{
			AddLine(x, mid, x, height, CommitGraphBuilder.WorkingTreeColorIndex, dashed: true);
		}
		else if (WorkingTreeSevered)
		{
			AddLine(x, mid, x, Math.Min(mid + SeveredStubLength, height), CommitGraphBuilder.WorkingTreeColorIndex, dashed: true);
		}

		AddNode(x, mid, colorIndex: 0, filled: false);
	}




	/// <summary>
	/// 桁位置を横座標(DIP)へ変換する。桁の中央に来るよう、レーン幅の半分だけ寄せる。
	/// </summary>
	/// <param name="column">桁位置。整数の桁のほか、斜めの線分では端数も取りうる。</param>
	/// <returns>桁の中央の横座標。</returns>
	private static double ColumnX(double column)
	{
		return (column * GraphMetrics.LaneWidth) + (GraphMetrics.LaneWidth / 2);
	}




	/// <summary>
	/// 2 点を結ぶ線分を、指定の色番号の色で加える。点線を指定したときは色を保ったまま破線で引き、スタッシュや WIP のレーンを仮のものと分かるよう示す。
	/// </summary>
	/// <param name="x1">始点の横座標。</param>
	/// <param name="y1">始点の縦座標。</param>
	/// <param name="x2">終点の横座標。</param>
	/// <param name="y2">終点の縦座標。</param>
	/// <param name="colorIndex">線の色を選ぶ色番号。</param>
	/// <param name="dashed">点線で引くなら true、実線なら false。</param>
	private void AddLine(double x1, double y1, double x2, double y2, int colorIndex, bool dashed)
	{
		var line = new Line
		{
			X1 = x1,
			Y1 = y1,
			X2 = x2,
			Y2 = y2,
			Stroke = GraphPalette.BrushFor(colorIndex),
			StrokeThickness = StrokeThickness,
		};

		if (dashed)
		{
			line.StrokeDashArray = new DoubleCollection { 2, 2 };
		}
		else
		{
			line.StrokeStartLineCap = PenLineCap.Round;
			line.StrokeEndLineCap = PenLineCap.Round;
		}

		Children.Add(line);
	}




	/// <summary>
	/// 中心を指定して節点の円を加える。塗りのときは中を色で埋め、中空のときは輪郭だけを引く。
	/// </summary>
	/// <param name="centerX">中心の横座標。</param>
	/// <param name="centerY">中心の縦座標。</param>
	/// <param name="colorIndex">節点の色を選ぶ色番号。</param>
	/// <param name="filled">中を塗るなら true、輪郭だけの中空なら false。</param>
	private void AddNode(double centerX, double centerY, int colorIndex, bool filled)
	{
		var brush = GraphPalette.BrushFor(colorIndex);
		var ellipse = new Ellipse
		{
			Width = NodeRadius * 2,
			Height = NodeRadius * 2,
			Stroke = brush,
			StrokeThickness = StrokeThickness,
			Fill = filled ? brush : new SolidColorBrush(Colors.Transparent),
		};

		SetLeft(ellipse, centerX - NodeRadius);
		SetTop(ellipse, centerY - NodeRadius);
		Children.Add(ellipse);
	}




	/// <summary>
	/// 中心を指定して、HEAD を示す二重丸の節を加える。内側の塗りの丸を並のコミットより小さくし、その外側に間を空けて輪を重ねる。輪の外径はレーン幅に収め、隣のレーンへはみ出さないようにする。
	/// </summary>
	/// <param name="centerX">中心の横座標。</param>
	/// <param name="centerY">中心の縦座標。</param>
	/// <param name="colorIndex">節の色を選ぶ色番号。</param>
	private void AddHeadNode(double centerX, double centerY, int colorIndex)
	{
		var brush = GraphPalette.BrushFor(colorIndex);

		// 内側の丸。外の輪との間に隙間を残して二重丸と読めるよう、並のコミットの節点より小さく描く。
		const double innerRadius = 3;
		var inner = new Ellipse
		{
			Width = innerRadius * 2,
			Height = innerRadius * 2,
			Fill = brush,
		};
		SetLeft(inner, centerX - innerRadius);
		SetTop(inner, centerY - innerRadius);
		Children.Add(inner);

		// 外側の輪。輪の中心の半径に線の太さの半分を足した外径が、ちょうどレーン幅の半分に収まる。
		const double ringRadius = (GraphMetrics.LaneWidth / 2) - (StrokeThickness / 2);
		var ring = new Ellipse
		{
			Width = ringRadius * 2,
			Height = ringRadius * 2,
			Stroke = brush,
			StrokeThickness = StrokeThickness,
			Fill = new SolidColorBrush(Colors.Transparent),
		};
		SetLeft(ring, centerX - ringRadius);
		SetTop(ring, centerY - ringRadius);
		Children.Add(ring);
	}




	/// <summary>
	/// 中心を指定して、スタッシュを示す箱形の節を加える。中を色で塗り、角を僅かに丸める。丸の節と径を揃えて行の高さの中央に置き、コミット行と桁位置が揃うようにする。
	/// </summary>
	/// <param name="centerX">中心の横座標。</param>
	/// <param name="centerY">中心の縦座標。</param>
	/// <param name="colorIndex">節の色を選ぶ色番号。</param>
	private void AddBoxNode(double centerX, double centerY, int colorIndex)
	{
		var brush = GraphPalette.BrushFor(colorIndex);
		double side = NodeRadius * 2;
		var rect = new Rectangle
		{
			Width = side,
			Height = side,
			RadiusX = 1.5,
			RadiusY = 1.5,
			Stroke = brush,
			StrokeThickness = StrokeThickness,
			Fill = brush,
		};

		SetLeft(rect, centerX - (side / 2));
		SetTop(rect, centerY - (side / 2));
		Children.Add(rect);
	}
}
