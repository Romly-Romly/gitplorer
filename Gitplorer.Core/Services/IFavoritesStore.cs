// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;

namespace Gitplorer.Core.Services;

/// <summary>
/// お気に入りフォルダーの一覧を永続化する仕組みを提供する。保存先や保存形式は OS・環境に依存するため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface IFavoritesStore
{
	/// <summary>
	/// 保存済みのお気に入り一覧を読み込む。保存がまだ無い場合や読み込みに失敗した場合は空を返す。
	/// </summary>
	/// <returns>お気に入りの一覧。</returns>
	IReadOnlyList<FavoriteItem> Load();

	/// <summary>
	/// お気に入り一覧を保存する。
	/// </summary>
	/// <param name="items">保存するお気に入りの一覧。</param>
	void Save(IEnumerable<FavoriteItem> items);
}
