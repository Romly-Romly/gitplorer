// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;

namespace Gitplorer.Core.Services;

/// <summary>
/// OS がファイルの種類に割り当てているアイコンを引く仕組みを提供する。アイコンの解決は OS 依存のため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface IFileIconProvider
{
	/// <summary>
	/// 指定の項目に OS が割り当てているアイコンを、画素として取り出す。実体へ触れて待たされる場合があるため、UI スレッドからは直接呼ばず背景スレッドで実行する。
	/// </summary>
	/// <param name="path">項目のフルパス。</param>
	/// <param name="isDirectory">フォルダーなら true。</param>
	/// <returns>アイコンの画素。引けなければ null。</returns>
	FileIconPixels? GetIcon(string path, bool isDirectory);

	/// <summary>
	/// 指定の項目に OS が割り当てているアイコンを、指定の画素寸法で取り出す。ドラッグゴーストなど一覧の行より大きく描く場面で、拡大によるぼやけを避けるために使う。実体へ触れて待たされる場合があるため、UI スレッドからは直接呼ばず背景スレッドで実行する。
	/// </summary>
	/// <param name="path">項目のフルパス。実在する項目を指すこと。</param>
	/// <param name="isDirectory">フォルダーなら true。</param>
	/// <param name="pixelSize">取り出す一辺の画素寸法。表示先の拡大率を掛けた物理画素で渡す。</param>
	/// <returns>アイコンの画素。指定寸法で引けないときは、より小さい寸法が返ることがある。引けなければ null。</returns>
	FileIconPixels? GetIcon(string path, bool isDirectory, int pixelSize);

	/// <summary>
	/// 指定の項目の縮小画像を、指定の画素寸法で取り出す。画像や動画などシェルが縮小画像を作れる種類ではその縮小画像を、作れない種類では関連付けアイコンを指定寸法で返す。サムネイル表示のタイルに用いる。実体を読んで縮小画像を作るため待たされる場合があり、UI スレッドからは直接呼ばず背景スレッドで実行する。
	/// </summary>
	/// <param name="path">項目のフルパス。実在する項目を指すこと。</param>
	/// <param name="isDirectory">フォルダーなら true。</param>
	/// <param name="pixelSize">取り出す一辺の画素寸法。表示先の拡大率を掛けた物理画素で渡す。</param>
	/// <returns>縮小画像またはアイコンの画素。縦横比は保たれ、長辺が指定寸法以下になる。引けなければ null。</returns>
	FileIconPixels? GetThumbnail(string path, bool isDirectory, int pixelSize);

	/// <summary>
	/// 拡張子だけを頼りに、その種類の代表アイコンを取り出す。実体へは一切触れないため、既に消えたファイルや、ディスク上の在り処が定まらない項目でもアイコンが得られる。実行ファイルのように項目ごとのアイコンを抱える種類でも、ここでは中身を覗かずその拡張子の代表アイコンを返す。
	/// </summary>
	/// <param name="extension">先頭のドットを含む拡張子(".cs" 等)。拡張子を持たないファイルでは空文字を渡す。</param>
	/// <returns>アイコンの画素。引けなければ null。</returns>
	FileIconPixels? GetIconByExtension(string extension);

	/// <summary>
	/// その項目のアイコンが、同じ種類の他の項目と共有できず項目ごとに異なりうるかどうかを示す。実行ファイルやショートカットのように自前のアイコンを抱える種類では true になる。呼び出し側はこれを見て、アイコンを種類ごとに使い回してよいか、項目ごとに引き直すかを決める。
	/// </summary>
	/// <param name="path">項目のフルパス。</param>
	/// <param name="isDirectory">フォルダーなら true。</param>
	/// <returns>項目ごとに異なりうるなら true。</returns>
	bool IsPerItemIcon(string path, bool isDirectory);
}
