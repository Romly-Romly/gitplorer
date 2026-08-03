// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Globalization;

namespace Gitplorer.Core.Models;

/// <summary>
/// ごみ箱に入っている 1 項目を表す。ごみ箱は実体のあるフォルダーではなくシェルが見せる仮想の入れ物のため、掲げる列も通常のフォルダーとは異なり、名前のほかに削除前の在り処と捨てられた日時を持つ。項目自身は読み取り専用で、行える操作は元に戻すか完全に削除するかの二つに限られる。
/// </summary>
public sealed class RecycleBinEntry : FileSystemEntryBase
{
	/// <summary>
	/// 捨てられる前にこの項目が入っていたフォルダーのパス。元に戻したときの行き先でもある。
	/// </summary>
	public string OriginalLocation { get; }

	/// <summary>
	/// 捨てられた日時(ローカル時刻)。
	/// </summary>
	public DateTime DeletedAt { get; }

	/// <summary>
	/// シェル名前空間でこの項目を指し示す解析名。ごみ箱の項目はディスク上の在り処とは別に、シェルの名前空間の中での位置でしか指定できない操作(元に戻す・完全に削除する)を持つため、その指定に用いる鍵として控える。文字列のため、プラットフォーム依存の型を Core へ持ち込まずに持ち回せる。
	/// </summary>
	public string ParsingName { get; }

	/// <summary>
	/// <see cref="DeletedAt"/> を一覧に表示するための文字列。
	/// </summary>
	public string DeletedAtText => DeletedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

	/// <inheritdoc />
	/// <remarks>
	/// 同じ名前・同じ元の場所の項目が別々に捨てられて並ぶことがあるため、名前や元の在り処ではなく、名前空間の中でただ一つに定まる解析名を鍵にする。
	/// </remarks>
	public override string IdentityKey => ParsingName;

	/// <inheritdoc />
	/// <remarks>
	/// 捨てられた項目の中身はごみ箱の中で書き換わらないため、捨てられた日時をそのまま版の刻みとする。
	/// </remarks>
	public override long ContentStamp => DeletedAt.Ticks;

	/// <summary>
	/// ごみ箱の 1 項目を生成する。
	/// </summary>
	/// <param name="name">表示する名前。捨てられる前の名前。</param>
	/// <param name="fullPath">ごみ箱の中でのこの項目の実体のフルパス。アイコンと縮小画像はここから引く。</param>
	/// <param name="isDirectory">フォルダーなら true、ファイルなら false。</param>
	/// <param name="size">ファイルのサイズ(バイト)。フォルダーでは 0 を渡す。</param>
	/// <param name="originalLocation">捨てられる前に入っていたフォルダーのパス。</param>
	/// <param name="deletedAt">捨てられた日時(ローカル時刻)。</param>
	/// <param name="parsingName">シェル名前空間での解析名。</param>
	public RecycleBinEntry(string name, string fullPath, bool isDirectory, long size, string originalLocation, DateTime deletedAt, string parsingName)
		: base(name, fullPath, isDirectory, size)
	{
		OriginalLocation = originalLocation;
		DeletedAt = deletedAt;
		ParsingName = parsingName;
	}
}
