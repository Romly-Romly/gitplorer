// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Services;

/// <summary>
/// ファイル・フォルダーを OS のクリップボードへ載せ、また指定フォルダーへ貼り付ける仕組みを提供する。クリップボードもファイルの複製・移動も OS 依存の仕組みのため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface IClipboardService
{
	/// <summary>
	/// クリップボードに貼り付け可能なファイル・フォルダーが載っているかどうか。貼り付け操作の可否判定に用いる。
	/// </summary>
	bool ContainsFiles { get; }

	/// <summary>
	/// クリップボードの中身が入れ替わったときに発生する。自アプリ・他アプリのどちらの書き換えでも発生し、切り取り中の項目の淡色表示を現状へ合わせ直す契機に用いる。通知の届くスレッドは定まらない。
	/// </summary>
	event EventHandler? ContentChanged;

	/// <summary>
	/// クリップボードへ切り取り(貼り付け先へ移動)として載っているファイル・フォルダーのフルパスの一覧を返す。コピーとして載っている場合や、ファイル以外が載っている場合は空の一覧を返す。
	/// </summary>
	/// <returns>切り取りとして載っている項目のフルパスの一覧。</returns>
	IReadOnlyList<string> GetCutFiles();

	/// <summary>
	/// 指定の項目をクリップボードへ載せる。エクスプローラーを含む他のアプリは、これを通常のファイルのコピー・切り取りとして扱える。
	/// </summary>
	/// <param name="paths">載せる項目のフルパスの一覧。</param>
	/// <param name="cut">true なら切り取り(貼り付け先へ移動)、false ならコピーとして載せる。</param>
	void SetFiles(IReadOnlyList<string> paths, bool cut);

	/// <summary>
	/// クリップボードのファイル・フォルダーを指定フォルダーへ貼り付ける。コピーとして貼るか移動として貼るかはクリップボードの内容に従う。進捗の表示と、名前が衝突したときの上書き確認はシェルが受け持つ。切り取りの内容を移動として貼り付けられたあとは、同じ内容を繰り返し貼れないようクリップボードを空にする。
	/// </summary>
	/// <param name="destinationFolder">貼り付け先フォルダーのフルパス。</param>
	/// <returns>貼り付けられたら true。貼り付ける項目が無い、シェルの確認を利用者が取り消した、または失敗した場合は false。</returns>
	bool Paste(string destinationFolder);

	/// <summary>
	/// 指定した項目を、それが今あるフォルダーの中へそのまま複製する。宛先にはコピー元と同名の項目が既にあるため、複製された項目には「 - コピー」などの別名が OS のロケールに従って付く。クリップボードは用いず、その内容も変えない。
	/// </summary>
	/// <param name="paths">複製する項目のフルパスの一覧。すべて同じフォルダーにあることを前提とする。</param>
	/// <returns>複製できたら true。複製する項目が無い、シェルの確認を利用者が取り消した、または失敗した場合は false。</returns>
	bool Duplicate(IReadOnlyList<string> paths);

	/// <summary>
	/// 指定した項目を宛先フォルダーへ移動または複製する。ドラッグアンドドロップの受け入れなど、クリップボードを介さない受け渡しに用いる。クリップボードは用いず、その内容も変えない。進捗の表示と、名前が衝突したときの確認は OS が受け持つ。
	/// </summary>
	/// <param name="paths">移動・複製する項目のフルパスの一覧。</param>
	/// <param name="destinationFolder">宛先フォルダーのフルパス。</param>
	/// <param name="move">true なら移動、false なら複製。</param>
	/// <returns>操作できたら true。操作する項目が無い、シェルの確認を利用者が取り消した、または失敗した場合は false。</returns>
	bool TransferInto(IReadOnlyList<string> paths, string destinationFolder, bool move);
}
