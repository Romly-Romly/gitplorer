// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Gitplorer.Core.Models;

/// <summary>
/// フォルダー直下の 1 項目(サブフォルダーまたはファイル)を表す。ファイル一覧ビューの表示に用いる。改名で表示名とフルパスが変わり、読み直しで更新日時とサイズが変わるほか、インラインでの名前編集中かどうかを持つため、監視可能なプロパティで公開する。
/// </summary>
public partial class FileSystemEntry : FileSystemEntryBase
{
	/// <summary>
	/// 隠し属性が付いているかどうか。隠しファイルの表示を有効にしているときにのみ一覧へ現れ、true の項目は一覧で半透明にして隠しであることを示す。
	/// </summary>
	public bool IsHidden { get; }

	/// <summary>
	/// サブフォルダーの検索で一致した項目の、検索の起点のフォルダーから見た親フォルダーの相対パス。一覧では名前に添えて表示し、同名の項目を区別できるようにする。フォルダー直下の項目として列挙されたものでは空文字列。
	/// </summary>
	public string Location { get; init; } = string.Empty;

	/// <summary>
	/// 最終更新日時(ローカル時刻)。読み直しで内容が変われば差し替わる。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(ModifiedText))]
	public partial DateTime Modified { get; set; }

	/// <summary>
	/// 作成日時(ローカル時刻)。読み直しで内容が変われば差し替わる。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(CreatedText))]
	public partial DateTime Created { get; set; }

	/// <summary>
	/// 最終アクセス日時(ローカル時刻)。読み直しで内容が変われば差し替わる。
	/// </summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(AccessedText))]
	public partial DateTime Accessed { get; set; }

	/// <summary>
	/// OS がこの項目の種類に付けている表示名。一覧の種類列に表示する。改名で拡張子が変われば差し替わる。
	/// </summary>
	[ObservableProperty]
	public partial string TypeText { get; set; }

	/// <summary>
	/// <see cref="Modified"/> を一覧に表示するための文字列。
	/// </summary>
	public string ModifiedText => Modified.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

	/// <summary>
	/// <see cref="Created"/> を一覧に表示するための文字列。
	/// </summary>
	public string CreatedText => Created.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

	/// <summary>
	/// <see cref="Accessed"/> を一覧に表示するための文字列。
	/// </summary>
	public string AccessedText => Accessed.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

	/// <inheritdoc />
	public override string IdentityKey => FullPath;

	/// <inheritdoc />
	/// <remarks>
	/// ファイルの中身が書き換われば最終更新日時も動くため、それをそのまま版の刻みとする。
	/// </remarks>
	public override long ContentStamp => Modified.Ticks;

	/// <summary>
	/// フォルダー直下の 1 項目を生成する。
	/// </summary>
	/// <param name="name">表示する名前。</param>
	/// <param name="fullPath">項目のフルパス。</param>
	/// <param name="isDirectory">フォルダーなら true、ファイルなら false。</param>
	/// <param name="modified">最終更新日時(ローカル時刻)。</param>
	/// <param name="created">作成日時(ローカル時刻)。</param>
	/// <param name="accessed">最終アクセス日時(ローカル時刻)。</param>
	/// <param name="size">ファイルのサイズ(バイト)。フォルダーでは 0 を渡す。</param>
	/// <param name="typeText">OS がこの項目の種類に付けている表示名。</param>
	/// <param name="isHidden">隠し属性が付いているなら true。</param>
	public FileSystemEntry(string name, string fullPath, bool isDirectory, DateTime modified, DateTime created, DateTime accessed, long size, string typeText, bool isHidden)
		: base(name, fullPath, isDirectory, size)
	{
		Modified = modified;
		Created = created;
		Accessed = accessed;
		TypeText = typeText;
		IsHidden = isHidden;
	}
}
