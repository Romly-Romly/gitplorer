// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Models;

namespace Gitplorer.Core.Services;

/// <summary>
/// ファイル名に対する簡易な曖昧検索を担う。検索語が名前のどこかに連続して含まれれば一致とし、含まれなくても検索語の各文字が名前の中に順序どおり現れれば(飛び飛びでも)一致とする。大文字・小文字は区別しない。一致判定と、名前のどの文字が一致したかの範囲算出の両方を提供する。UI に依存しない純粋なロジックのため、ビュー(ハイライト表示)と ViewModel(絞り込み)の双方から用いる。
/// </summary>
public static class FileNameFilter
{
	/// <summary>
	/// 名前が検索語に一致するかを判定する。検索語が空のときは、すべてを一致とみなす(絞り込み無し)。まず検索語が連続した部分文字列として含まれるかを見て、含まれなければ検索語の各文字が名前の中に順序どおり現れるか(部分列)を見る。
	/// </summary>
	/// <param name="name">判定対象のファイル名。</param>
	/// <param name="query">検索語。</param>
	/// <returns>一致するなら true。</returns>
	public static bool Matches(string name, string query)
	{
		if (string.IsNullOrEmpty(query))
		{
			return true;
		}

		if (string.IsNullOrEmpty(name))
		{
			return false;
		}

		if (name.Contains(query, StringComparison.InvariantCultureIgnoreCase))
		{
			return true;
		}

		return IsSubsequence(name, query);
	}




	/// <summary>
	/// 名前の中で検索語に一致した文字の範囲を、強調表示のために返す。連続した部分文字列として含まれるときはその 1 区間を、そうでなく部分列として一致するときは一致した各文字をまとめた連続区間ごとに返す。検索語が空、名前が空、または一致しないときは空を返す。
	/// </summary>
	/// <param name="name">対象のファイル名。</param>
	/// <param name="query">検索語。</param>
	/// <returns>強調する区間の一覧。一致しないときは空。</returns>
	public static IReadOnlyList<HighlightSpan> HighlightSpans(string name, string query)
	{
		if (string.IsNullOrEmpty(query) || string.IsNullOrEmpty(name))
		{
			return [];
		}

		// 連続した部分文字列として含まれるなら、その一区間だけをまとめて強調する。飛び飛びの部分列よりこちらを優先し、素直な一致を素直に見せる。
		int index = name.IndexOf(query, StringComparison.InvariantCultureIgnoreCase);
		if (index >= 0)
		{
			return [new HighlightSpan(index, query.Length)];
		}

		// 部分列として一致する各文字の位置を拾い、隣り合う位置は 1 区間へまとめる。
		var matchedPositions = new List<int>(query.Length);
		int queryIndex = 0;
		for (int i = 0; i < name.Length && queryIndex < query.Length; i++)
		{
			if (CharEquals(name[i], query[queryIndex]))
			{
				matchedPositions.Add(i);
				queryIndex++;
			}
		}

		if (queryIndex < query.Length)
		{
			return [];
		}

		return GroupConsecutive(matchedPositions);
	}




	/// <summary>
	/// 検索語の各文字が、名前の中に順序どおり(飛び飛びでもよい)現れるかを判定する。
	/// </summary>
	/// <param name="name">判定対象のファイル名。</param>
	/// <param name="query">検索語。</param>
	/// <returns>すべての文字が順序どおり現れれば true。</returns>
	private static bool IsSubsequence(string name, string query)
	{
		int queryIndex = 0;
		for (int i = 0; i < name.Length && queryIndex < query.Length; i++)
		{
			if (CharEquals(name[i], query[queryIndex]))
			{
				queryIndex++;
			}
		}

		return queryIndex == query.Length;
	}




	/// <summary>
	/// 昇順に並んだ位置の列を、隣り合う位置ごとに連続区間へまとめて返す。
	/// </summary>
	/// <param name="positions">昇順の位置の列。空でないことを前提とする。</param>
	/// <returns>連続区間の一覧。</returns>
	private static IReadOnlyList<HighlightSpan> GroupConsecutive(List<int> positions)
	{
		var spans = new List<HighlightSpan>();
		int start = positions[0];
		int previous = positions[0];
		for (int i = 1; i < positions.Count; i++)
		{
			if (positions[i] == previous + 1)
			{
				previous = positions[i];
				continue;
			}

			spans.Add(new HighlightSpan(start, previous - start + 1));
			start = positions[i];
			previous = positions[i];
		}

		spans.Add(new HighlightSpan(start, previous - start + 1));
		return spans;
	}




	/// <summary>
	/// 2 文字を大文字・小文字を区別せずに比べる。
	/// </summary>
	/// <param name="a">比べる文字。</param>
	/// <param name="b">比べる文字。</param>
	/// <returns>等しければ true。</returns>
	private static bool CharEquals(char a, char b)
	{
		return char.ToLowerInvariant(a) == char.ToLowerInvariant(b);
	}
}
