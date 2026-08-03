// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Services;

/// <summary>
/// ファイル・フォルダーを OS のごみ箱へ送る仕組みを提供する。ごみ箱は OS 依存の仕組みのため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface IRecycleBin
{
	/// <summary>
	/// 指定の項目をまとめてごみ箱へ送る。フォルダーはその中身ごと送る。複数の項目は一度の操作として送り、進捗の表示やごみ箱からの復元をまとまりごとに扱えるようにする。ごみ箱へ入れられない場所(ネットワークドライブ等)の項目は完全削除になるため、その場合は OS が可否を利用者に確かめる。
	/// </summary>
	/// <param name="paths">送る項目のフルパスの一覧。</param>
	/// <returns>すべて送れたら true。送れなかった場合と、OS の確認を利用者が取り消した場合は false。</returns>
	bool Send(IReadOnlyList<string> paths);
}
