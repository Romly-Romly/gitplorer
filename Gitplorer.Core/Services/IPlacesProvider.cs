// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;

namespace Gitplorer.Core.Services;

/// <summary>
/// OS があらかじめ用意しているフォルダーの一覧を引く仕組みを提供する。顔ぶれも在り処も OS 依存のため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface IPlacesProvider
{
	/// <summary>
	/// OS があらかじめ用意しているフォルダーを、場所ペインに並べる順で取り出す。環境によっては用意されていない場所もあるため、在り処を解決できなかった場所は含めない。
	/// </summary>
	/// <returns>場所の一覧。</returns>
	IReadOnlyList<PlaceItem> GetPlaces();
}
