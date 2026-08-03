// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットグラフの 1 行に描く線分の 1 本。行の上半分(上端から中央まで)か下半分(中央から下端まで)のいずれかを、始点桁から終点桁へ結ぶ。桁が異なれば斜めに、同じなら縦になる。上下の半分に分けて持つことで、隣り合う行の線分が行境界で桁位置を合わせて連なる。
/// </summary>
/// <param name="FromColumn">線分の始点の桁位置。</param>
/// <param name="ToColumn">線分の終点の桁位置。</param>
/// <param name="ColorIndex">線分の色を選ぶ色番号。</param>
/// <param name="IsTopHalf">行の上半分(上端から中央)に描くなら true、下半分(中央から下端)なら false。</param>
/// <param name="IsDashed">この線分を点線で描くなら true。スタッシュの節から土台へ結ぶレーンを、仮の退避と分かるよう色は保ったまま点線にするのに用いる。</param>
public readonly record struct GraphSegment(double FromColumn, double ToColumn, int ColorIndex, bool IsTopHalf, bool IsDashed);
