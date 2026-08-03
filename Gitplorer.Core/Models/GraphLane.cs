// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットグラフの 1 本のレーン(縦の軌道)。どの桁に、どの色番号で引かれているかを示す。見出し行を貫く通過レーンの表現にも用いる。
/// </summary>
/// <param name="Column">レーンの桁位置。左端を 0 とする。</param>
/// <param name="ColorIndex">レーンの色を選ぶ色番号。描画側が持つ配色表をこの番号で参照する。</param>
/// <param name="IsDashed">このレーンを点線で描くなら true。スタッシュの節から土台へ結ぶレーンに用いる。見出し行を貫く通過レーンでも点線を保つ。</param>
public readonly record struct GraphLane(int Column, int ColorIndex, bool IsDashed);
