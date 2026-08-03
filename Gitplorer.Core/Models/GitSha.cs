// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// コミットハッシュの扱いをまとめた補助。
/// </summary>
public static class GitSha
{
	/// <summary>
	/// 短縮ハッシュの桁数。git の既定に合わせる。
	/// </summary>
	private const int ShortLength = 7;

	/// <summary>
	/// コミットハッシュを表示用の短縮形にする。
	/// </summary>
	/// <param name="sha">完全なコミットハッシュ。</param>
	/// <returns>短縮したハッシュ。短縮の桁数に満たなければそのまま返す。</returns>
	public static string Shorten(string sha)
	{
		return sha.Length >= ShortLength ? sha[..ShortLength] : sha;
	}
}
