// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;

namespace Gitplorer.Core.Services;

/// <summary>
/// OS のごみ箱を、閲覧できる一つの場所として扱う仕組みを提供する。ごみ箱は実体のあるフォルダーではなく OS がまとめて見せる仮想の入れ物のため、中身の列挙も元に戻す操作も通常のファイル操作では行えない。Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface IRecycleBinFolder
{
	/// <summary>
	/// 現在地としてごみ箱を指すときに用いるパス。実在するフォルダーのパスではなく、OS の名前空間の中でごみ箱を指す文字列。履歴・お気に入り・並び順の記憶はいずれもパス文字列を鍵にするため、ごみ箱もこの文字列を通して通常のフォルダーと同じ仕組みに載る。
	/// </summary>
	string Path { get; }

	/// <summary>
	/// ごみ箱の表示名。OS の表示言語に沿った名前。パンくずと一覧の見出しに用いる。
	/// </summary>
	string DisplayName { get; }

	/// <summary>
	/// 指定のパスがごみ箱を指すかどうかを返す。
	/// </summary>
	/// <param name="path">判定するパス。</param>
	/// <returns>ごみ箱を指すなら true。</returns>
	bool IsRecycleBinPath(string path);

	/// <summary>
	/// ごみ箱に入っている項目をすべて列挙する。シェルへの問い合わせを伴い項目数に応じて待たされるため、UI スレッドからは直接呼ばず背景スレッドで実行する。
	/// </summary>
	/// <returns>ごみ箱の項目の一覧。読み取れなければ空の一覧。</returns>
	IReadOnlyList<RecycleBinEntry> GetEntries();

	/// <summary>
	/// ごみ箱が空かどうかを返す。「ごみ箱を空にする」を押せるかどうかの判定に用いる。
	/// </summary>
	/// <returns>一つも入っていなければ true。</returns>
	bool IsEmpty();

	/// <summary>
	/// 指定の項目をまとめて捨てられる前の場所へ戻す。戻し先に同名の項目がある場合など、続けてよいかの確認は OS が利用者に問う。
	/// </summary>
	/// <param name="entries">元に戻す項目の一覧。</param>
	/// <returns>戻せたら true。戻せなかった場合と、OS の確認を利用者が取り消した場合は false。</returns>
	bool Restore(IReadOnlyList<RecycleBinEntry> entries);

	/// <summary>
	/// 指定の項目をまとめてごみ箱から完全に削除する。取り返しが付かないため、可否の確認は OS が利用者に問う。
	/// </summary>
	/// <param name="entries">完全に削除する項目の一覧。</param>
	/// <returns>削除できたら true。削除できなかった場合と、OS の確認を利用者が取り消した場合は false。</returns>
	bool DeletePermanently(IReadOnlyList<RecycleBinEntry> entries);

	/// <summary>
	/// ごみ箱の中身をすべて完全に削除する。取り返しが付かないため、可否の確認は OS が利用者に問う。
	/// </summary>
	/// <returns>空にできたら true。できなかった場合と、OS の確認を利用者が取り消した場合は false。</returns>
	bool Empty();

	/// <summary>
	/// 監視中にごみ箱の中身が変わったときに発生する。UI スレッドとは限らないスレッドで呼ばれる。
	/// </summary>
	event Action? Changed;

	/// <summary>
	/// ごみ箱の中身の変化の監視を始める、または止める。ごみ箱を現在地として表示している間だけ監視する。
	/// </summary>
	/// <param name="enabled">監視するなら true、止めるなら false。</param>
	void Watch(bool enabled);
}
