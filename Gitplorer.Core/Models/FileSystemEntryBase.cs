// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Gitplorer.Core.Models;

/// <summary>
/// ファイル一覧ビューに並ぶ 1 項目の共通部分。通常のフォルダーの項目(<see cref="FileSystemEntry"/>)とごみ箱の項目(<see cref="RecycleBinEntry"/>)は掲げる列も行える操作も異なるが、一覧としての骨組み(名前・在り処・選択・アイコンの引き当て)は共通のため、その部分をここへ集める。ビュー側はこの型で一覧を扱い、列の内容だけを項目の種類ごとのテンプレートで出し分ける。
/// </summary>
public abstract partial class FileSystemEntryBase : ObservableObject
{
	/// <summary>
	/// 表示する名前。改名すると差し替わる。
	/// </summary>
	[ObservableProperty]
	public partial string Name { get; set; }

	/// <summary>
	/// 項目のフルパス。アイコンと縮小画像はこのパスの実体から引く。改名すると差し替わる。
	/// </summary>
	[ObservableProperty]
	public partial string FullPath { get; set; }

	/// <summary>
	/// フォルダーなら true、ファイルなら false。
	/// </summary>
	public bool IsDirectory { get; }

	/// <summary>
	/// ファイルのサイズ(バイト)。フォルダーでは 0 とし、一覧では空欄で表す。読み直しで内容が変われば差し替わる。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(SizeText))]
	public partial long Size { get; set; }

	/// <summary>
	/// この項目の名前をインラインで編集中かどうか。true の間、一覧ではラベルの代わりに入力欄を表示する。改名できない項目(ごみ箱の項目)では常に false のままになる。
	/// </summary>
	[ObservableProperty]
	public partial bool IsEditing { get; set; }

	/// <summary>
	/// この項目が一覧で選択されているかどうか。選択中の行は空欄部分も右クリックの当たり判定に含め、行のどこを右クリックしても項目のメニューを出す。非選択の行では中身の上だけを当たり判定とし、空欄部分は一覧の空欄用メニューに委ねる。
	/// </summary>
	[ObservableProperty]
	public partial bool IsSelected { get; set; }

	/// <summary>
	/// この項目がクリップボードへ切り取りとして載っているかどうか。true の間、一覧ではアイコンを淡色にして、貼り付けで移動される予定であることを示す。クリップボードの中身が入れ替わったら付け直される。
	/// </summary>
	[ObservableProperty]
	public partial bool IsCut { get; set; }

	/// <summary>
	/// <see cref="Size"/> を一覧に表示するための文字列。フォルダーはサイズを持たないため空欄にする。
	/// </summary>
	public string SizeText => IsDirectory ? string.Empty : FormatSize(Size);

	/// <summary>
	/// 一覧の読み直しで、既に並んでいる項目と読み直した項目が同じものかを判じるための鍵。読み直しの前後で同じ項目が同じ値を返す必要がある。
	/// </summary>
	public abstract string IdentityKey { get; }

	/// <summary>
	/// 中身の版を表す刻み。縮小画像を貯める鍵に含め、中身が入れ替わった項目には新しい縮小画像を引き直させるために用いる。中身が変わりうる項目では、その変化に応じて値が変わる必要がある。
	/// </summary>
	public abstract long ContentStamp { get; }

	/// <summary>
	/// 一覧の 1 項目を生成する。
	/// </summary>
	/// <param name="name">表示する名前。</param>
	/// <param name="fullPath">項目のフルパス。</param>
	/// <param name="isDirectory">フォルダーなら true、ファイルなら false。</param>
	/// <param name="size">ファイルのサイズ(バイト)。フォルダーでは 0 を渡す。</param>
	protected FileSystemEntryBase(string name, string fullPath, bool isDirectory, long size)
	{
		Name = name;
		FullPath = fullPath;
		IsDirectory = isDirectory;
		Size = size;
	}




	/// <summary>
	/// バイト数を、1024 進で単位を繰り上げた読みやすい文字列にする。バイトは整数で、KB 以上は小数第 1 位まで示す。
	/// </summary>
	/// <param name="bytes">変換するバイト数。</param>
	/// <returns>単位付きのサイズ文字列。</returns>
	public static string FormatSize(long bytes)
	{
		if (bytes < 1024)
		{
			return $"{bytes} B";
		}

		// 表示は小数第 1 位で丸めるため、丸めると 1024 に達する範囲(1023.95 以上)では単位を繰り上げ、「1024 KB」のように単位内へ収まらない表記になるのを防ぐ。
		string[] units = { "KB", "MB", "GB", "TB", "PB" };
		double value = bytes / 1024.0;
		int unit = 0;
		while (value >= 1023.95 && unit < units.Length - 1)
		{
			value /= 1024;
			unit++;
		}

		return $"{value.ToString("0.#", CultureInfo.InvariantCulture)} {units[unit]}";
	}
}
