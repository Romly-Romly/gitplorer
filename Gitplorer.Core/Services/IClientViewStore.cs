// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.ViewModels;

namespace Gitplorer.Core.Services;

/// <summary>
/// リポジトリごとに最後に表示していたクライアント領域のビュー(コミットログかファイル一覧か)を永続化する仕組みを提供する。保存先や保存形式は OS・環境に依存するため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface IClientViewStore
{
	/// <summary>
	/// 保存済みの、リポジトリごとの最後のビューを読み込む。キーはリポジトリの作業ツリーのフルパス。保存がまだ無い場合や読み込みに失敗した場合は空を返す。
	/// </summary>
	/// <returns>リポジトリの作業ツリーのフルパスから最後のビューへの対応表。</returns>
	IReadOnlyDictionary<string, ClientView> Load();

	/// <summary>
	/// リポジトリごとの最後のビューを保存する。
	/// </summary>
	/// <param name="views">リポジトリの作業ツリーのフルパスから最後のビューへの対応表。</param>
	void Save(IReadOnlyDictionary<string, ClientView> views);
}
