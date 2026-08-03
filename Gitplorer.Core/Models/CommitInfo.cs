// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.ComponentModel;
using System.Globalization;

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットログに表示する 1 件分のコミット情報。LibGit2Sharp のオブジェクトをそのまま保持せず、表示に必要な値だけを抜き出して持つ。
/// </summary>
/// <param name="Sha">完全なコミットハッシュ。</param>
/// <param name="ShortSha">短縮コミットハッシュ。</param>
/// <param name="MessageShort">コミットメッセージの先頭行。</param>
/// <param name="MessageExcerpt">コミットメッセージ本文の冒頭を 1 行に均した抜粋。本文が無ければ空文字列。コミットログで表題の後ろに淡色で添え、本文の有無と冒頭を一覧のまま読めるようにする。</param>
/// <param name="Author">作者名。</param>
/// <param name="AuthorEmail">作者のメールアドレス。</param>
/// <param name="When">作者がコミットを作成した日時。</param>
public sealed record CommitInfo(string Sha, string ShortSha, string MessageShort, string MessageExcerpt, string Author, string AuthorEmail, DateTimeOffset When) : ICommitLogItem, INotifyPropertyChanged
{
	/// <summary>
	/// 作者名とメールアドレスを「名前 &lt;メール&gt;」の形にまとめた表示用文字列。メールアドレスが空のときは名前のみを返す。
	/// </summary>
	public string AuthorDisplay => string.IsNullOrEmpty(AuthorEmail) ? Author : $"{Author} <{AuthorEmail}>";

	/// <summary>
	/// <see cref="When"/> をローカル時刻の表示用文字列にしたもの。
	/// </summary>
	public string WhenText => When.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

	/// <summary>
	/// このコミットの親コミットの完全なハッシュ。マージコミットでは複数、ルートコミットでは空。コミットグラフのレーンを親へ辿るのに用いる。
	/// </summary>
	public IReadOnlyList<string> ParentShas { get; init; } = [];

	private IReadOnlyList<BranchRef> branches = [];

	/// <summary>
	/// このコミットを指すブランチの一覧。指すブランチが無ければ空。コミットログでメッセージの前に、タグの札に先立って色付きの札として表示する。札の色は指すコミットの節点の色に合わせる。ブランチの作成・切替・削除はコミットの並びを変えずに札だけを変えるため、一覧を差し替えられるようにし、変化を通知して描画へ反映する。
	/// </summary>
	public IReadOnlyList<BranchRef> Branches
	{
		get => branches;
		set
		{
			branches = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Branches)));
		}
	}

	private IReadOnlyList<TagRef> tags = [];

	/// <summary>
	/// このコミットを指すタグの一覧。指すタグが無ければ空。コミットログでメッセージの前に付す色付きの札として表示し、注釈付きか軽量かで札の見た目を分ける。タグの付け外しはコミットの並びを変えずに札だけを変えるため、一覧を差し替えられるようにし、変化を通知して描画へ反映する。
	/// </summary>
	public IReadOnlyList<TagRef> Tags
	{
		get => tags;
		set
		{
			tags = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Tags)));
		}
	}

	/// <summary>
	/// この行が git のスタッシュを指すかどうか。スタッシュは実体がコミットのためコミット行として扱うが、グラフの節を並のコミットと見分けられるよう箱形で描くための印にする。既定は false。
	/// </summary>
	public bool IsStash { get; init; }

	/// <summary>
	/// このコミットが HEAD の指す先かどうか。ブランチをチェックアウトしているときはその先端で、どのブランチも指していない detached HEAD のときは HEAD が直接指すコミットで true になる。ブランチの札に頼らないため後者でも印が立つ。コミットログで現在地を示すのと、修正(amend)を許す対象を見分けるのに用いる。チェックアウトはコミットの並びを変えずに HEAD だけを移すため、後から書き換えられるようにする。既定は false。
	/// </summary>
	public bool IsHead { get; set; }

	private CommitGraphRow? graph;

	/// <summary>
	/// このコミット行のグラフ描画データ。コミット全体の並びが決まってから、その並びに対してレーンを計算して割り当てる。割り当て前は null。現在地(HEAD)の節点は二重丸で描き分けるため、コミットの並びが変わらなくても HEAD が移れば割り当て直される。変化を通知して描画へ反映する。
	/// </summary>
	public CommitGraphRow? Graph
	{
		get => graph;
		set
		{
			graph = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Graph)));
		}
	}

	/// <summary>
	/// プロパティの変化通知。<see cref="Branches"/>・<see cref="Tags"/>・<see cref="Graph"/> の変化を束縛先へ伝えるために発火する。
	/// </summary>
	public event PropertyChangedEventHandler? PropertyChanged;
}
