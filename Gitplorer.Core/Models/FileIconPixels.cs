// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// ファイルアイコンの画素。UI 框架にも OS にも依存しない形で受け渡すため、寸法と画素列だけを持つ。ガワ側はこれを各框架のビットマップへ組み立てる。
/// </summary>
/// <param name="Width">アイコンの幅(ピクセル)。</param>
/// <param name="Height">アイコンの高さ(ピクセル)。</param>
/// <param name="Bgra">左上から行優先で並ぶ画素列。1 画素 4 バイトで、青・緑・赤・アルファの順。色はアルファを乗算済み。</param>
public sealed record FileIconPixels(int Width, int Height, byte[] Bgra);
