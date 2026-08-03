// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;

namespace Gitplorer.Core.Services;

/// <summary>
/// ファイル一覧の並び順の記憶を永続化する仕組みを提供する。保存先や保存形式は OS・環境に依存するため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface ISortStore
{
	/// <summary>
	/// 保存済みの並び順の記憶を読み込む。保存がまだ無い場合や読み込みに失敗した場合は、既定の並びと空の対応表を持つ記憶を返す。
	/// </summary>
	/// <returns>並び順の記憶。</returns>
	SortPreferences Load();

	/// <summary>
	/// 並び順の記憶を保存する。
	/// </summary>
	/// <param name="preferences">保存する並び順の記憶。</param>
	void Save(SortPreferences preferences);
}
