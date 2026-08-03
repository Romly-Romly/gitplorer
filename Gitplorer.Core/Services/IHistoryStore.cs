// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;

namespace Gitplorer.Core.Services;

/// <summary>
/// 訪れたフォルダーの履歴を永続化する仕組みを提供する。保存先や保存形式は OS・環境に依存するため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface IHistoryStore
{
	/// <summary>
	/// 保存済みの履歴一覧を読み込む。保存がまだ無い場合や読み込みに失敗した場合は空を返す。並びは保存時のまま(新しい順)で返す。
	/// </summary>
	/// <returns>履歴の一覧。</returns>
	IReadOnlyList<HistoryItem> Load();

	/// <summary>
	/// 履歴一覧を保存する。
	/// </summary>
	/// <param name="items">保存する履歴の一覧。</param>
	void Save(IEnumerable<HistoryItem> items);
}
