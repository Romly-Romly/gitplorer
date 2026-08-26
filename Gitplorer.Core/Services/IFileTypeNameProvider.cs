// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Services;

/// <summary>
/// OS がファイルの種類に付けている表示名(「テキスト ドキュメント」等)を引く仕組みを提供する。種類名の解決は OS 依存のため、Core はこのインターフェースのみを定義し、実装はガワ側に置く。
/// </summary>
public interface IFileTypeNameProvider
{
	/// <summary>
	/// 指定の項目に OS が付けている種類の表示名を返す。実体へは触れず、パスの拡張子とフォルダーかどうかだけで決めることを想定する。
	/// </summary>
	/// <param name="path">項目のフルパス。実在しなくてもよい。</param>
	/// <param name="isDirectory">フォルダーなら true。</param>
	/// <returns>種類の表示名。引けなければ空文字。</returns>
	string GetTypeName(string path, bool isDirectory);
}
