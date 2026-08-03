// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Helpers;
using Gitplorer.Core.Models;

namespace Gitplorer.Core.ViewModels;

/// <summary>
/// お気に入りペインのツリー表示に載る 1 つのノード。登録済みのお気に入りそのものを表すか、複数のお気に入りが枝分かれする共通の親フォルダーから合成したまとめノードのどちらか。木はお気に入り一覧の各パスの階層関係から <see cref="BuildForest"/> でそのつど導出するもので、ノード自体は永続化しない。
/// </summary>
public class FavoriteNodeViewModel
{
	/// <summary>
	/// ツリーに表示する名前。お気に入りのノードでは登録時の表示名。まとめノードでは、枝分かれ地点までに畳んだ中間フォルダーを区切り記号で連ねた相対パス(木の頂点ではフルパス)。
	/// </summary>
	public string Name { get; }

	/// <summary>
	/// このノードが指すフォルダーのフルパス。まとめノードも実在する共通の親フォルダーを指す。
	/// </summary>
	public string FullPath { get; }

	/// <summary>
	/// このノードが表す登録済みのお気に入り。パスの枝分かれから合成したまとめノードでは null。
	/// </summary>
	public FavoriteItem? Favorite { get; }

	/// <summary>
	/// このノードが、お気に入りの登録ではなくパスの枝分かれから合成したまとめノードかどうか。
	/// </summary>
	public bool IsGroup => Favorite is null;

	/// <summary>
	/// このノードの直下に入れ子にするノード。表示名の順に並ぶ。
	/// </summary>
	public IReadOnlyList<FavoriteNodeViewModel> Children { get; }

	/// <summary>
	/// ノードを生成する。生成は <see cref="BuildForest"/> からのみ行う。
	/// </summary>
	/// <param name="name">ツリーに表示する名前。</param>
	/// <param name="fullPath">このノードが指すフォルダーのフルパス。</param>
	/// <param name="favorite">このノードが表すお気に入り。まとめノードでは null。</param>
	/// <param name="children">直下に入れ子にするノード。</param>
	private FavoriteNodeViewModel(string name, string fullPath, FavoriteItem? favorite, IReadOnlyList<FavoriteNodeViewModel> children)
	{
		Name = name;
		FullPath = fullPath;
		Favorite = favorite;
		Children = children;
	}




	/// <summary>
	/// このノードが指すフォルダーが、指定したパスと同じ場所かを返す。末尾の区切り記号の有無を無視し、大文字小文字も区別しない。お気に入りペインのツリー表示で現在地のノードを見つけるために用いる。
	/// </summary>
	/// <param name="path">照合するフォルダーのフルパス。</param>
	/// <returns>同じ場所を指すなら true。</returns>
	public bool Matches(string path)
	{
		return !string.IsNullOrEmpty(path) && string.Equals(NormalizePath(FullPath), NormalizePath(path), StringComparison.OrdinalIgnoreCase);
	}




	/// <summary>
	/// お気に入り一覧から、お気に入りのみで構成する木(の森)を導出する。各パスの祖先関係でノードを入れ子にし、お気に入りでない中間フォルダーは、複数のお気に入りが枝分かれする地点だけをまとめノードとして残して、一人っ子の連なりは 1 段に畳む。互いに無関係なお気に入りはそれぞれが木の頂点になる。
	/// </summary>
	/// <param name="favorites">木を導出する元のお気に入り一覧。</param>
	/// <returns>導出した木の頂点のノード。表示名の順に並ぶ。</returns>
	public static IReadOnlyList<FavoriteNodeViewModel> BuildForest(IEnumerable<FavoriteItem> favorites)
	{
		var nodes = new Dictionary<string, TrieNode>(StringComparer.OrdinalIgnoreCase);
		var roots = new List<TrieNode>();

		foreach (var favorite in favorites)
		{
			var path = NormalizePath(favorite.FullPath);
			if (path.Length == 0)
			{
				continue;
			}

			var node = EnsureNode(nodes, roots, path);
			node.Favorite ??= favorite;
		}

		var forest = new List<FavoriteNodeViewModel>(roots.Count);
		foreach (var root in roots)
		{
			forest.Add(Compress(root, null));
		}

		SortByName(forest);
		return forest;
	}




	/// <summary>
	/// 指定パスの作業ノードを取得する。まだ無ければ生成し、ファイルシステムのルートまでの祖先の作業ノードも連鎖的に確保して親子を繋ぐ。祖先を持たないノードは木の頂点として控える。
	/// </summary>
	/// <param name="nodes">生成済みの作業ノードの控え。パスを鍵に引く。</param>
	/// <param name="roots">木の頂点となる作業ノードの控え。</param>
	/// <param name="path">取得するノードの正規化済みフルパス。</param>
	/// <returns>指定パスの作業ノード。</returns>
	private static TrieNode EnsureNode(Dictionary<string, TrieNode> nodes, List<TrieNode> roots, string path)
	{
		if (nodes.TryGetValue(path, out var existing))
		{
			return existing;
		}

		var node = new TrieNode(path);
		nodes[path] = node;

		var parentPath = Path.GetDirectoryName(path);
		if (string.IsNullOrEmpty(parentPath))
		{
			roots.Add(node);
		}
		else
		{
			EnsureNode(nodes, roots, parentPath).Children.Add(node);
		}

		return node;
	}




	/// <summary>
	/// 作業ノードを表示用のノードへ組み替える。お気に入りの地点はそのままノードにし、お気に入りでない地点は、子が 1 つだけなら自分の名前を引き継ぎ先の名前へ連ねて畳み、枝分かれしていればまとめノードとして残す。
	/// </summary>
	/// <param name="node">組み替える作業ノード。</param>
	/// <param name="skippedPrefix">ここまでに畳んだ中間フォルダーの連なり。畳みの起点では null。</param>
	/// <returns>組み替えた表示用のノード。</returns>
	private static FavoriteNodeViewModel Compress(TrieNode node, string? skippedPrefix)
	{
		if (node.Favorite is FavoriteItem favorite)
		{
			return new FavoriteNodeViewModel(favorite.Name, favorite.FullPath, favorite, CompressChildren(node));
		}

		var label = skippedPrefix is null ? SegmentName(node.Path) : JoinLabel(skippedPrefix, SegmentName(node.Path));
		if (node.Children.Count == 1)
		{
			return Compress(node.Children[0], label);
		}

		return new FavoriteNodeViewModel(label, node.Path, null, CompressChildren(node));
	}




	/// <summary>
	/// 作業ノードの直下の子をそれぞれ表示用のノードへ組み替え、表示名の順に並べて返す。
	/// </summary>
	/// <param name="node">子を組み替える作業ノード。</param>
	/// <returns>組み替えた直下のノード。</returns>
	private static List<FavoriteNodeViewModel> CompressChildren(TrieNode node)
	{
		var children = new List<FavoriteNodeViewModel>(node.Children.Count);
		foreach (var child in node.Children)
		{
			children.Add(Compress(child, null));
		}

		SortByName(children);
		return children;
	}




	/// <summary>
	/// パスを祖先関係の判定に使う形へ正規化する。末尾の区切り記号を取り除くが、ドライブ直下などのルートは区切り記号まで含めたルートの形へ戻し、<see cref="Path.GetDirectoryName(string)"/> が返す親パスの形と鍵が一致するようにする。
	/// </summary>
	/// <param name="path">正規化するフルパス。</param>
	/// <returns>正規化したパス。</returns>
	private static string NormalizePath(string path)
	{
		var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		if (trimmed.Length == 0 || trimmed.EndsWith(':'))
		{
			return Path.GetPathRoot(path) ?? path;
		}

		return trimmed;
	}




	/// <summary>
	/// 畳んだ中間フォルダーの連なりへ、次の末端名を区切り記号で継ぎ足す。連なりがルート(例: "C:\")で区切り記号のまま終わっているときは、区切り記号を重ねずにそのまま続ける。
	/// </summary>
	/// <param name="prefix">ここまでに畳んだ連なり。</param>
	/// <param name="name">継ぎ足す末端のフォルダー名。</param>
	/// <returns>継ぎ足した連なり。</returns>
	private static string JoinLabel(string prefix, string name)
	{
		return prefix.EndsWith(Path.DirectorySeparatorChar) ? prefix + name : prefix + Path.DirectorySeparatorChar + name;
	}




	/// <summary>
	/// パスの末端のフォルダー名を返す。ドライブ直下などのルートでは末端名が空になるため、その場合はパスをそのまま返す。
	/// </summary>
	/// <param name="path">末端名を取り出す正規化済みパス。</param>
	/// <returns>末端のフォルダー名。</returns>
	private static string SegmentName(string path)
	{
		var name = Path.GetFileName(path);
		return string.IsNullOrEmpty(name) ? path : name;
	}




	/// <summary>
	/// ノードの一覧を表示名の数字順(大文字小文字は区別しない)に並べ替える。
	/// </summary>
	/// <param name="nodes">並べ替える一覧。</param>
	private static void SortByName(List<FavoriteNodeViewModel> nodes)
	{
		nodes.Sort(static (a, b) => NaturalNameComparer.Compare(a.Name, b.Name));
	}




	/// <summary>
	/// 木の導出の途中で使う、パス 1 つ分の作業ノード。そのパスを指すお気に入りの実体と、直下の子ノードを持つ。
	/// </summary>
	private sealed class TrieNode
	{
		/// <summary>
		/// このノードが指すフォルダーの正規化済みフルパス。
		/// </summary>
		public string Path { get; }

		/// <summary>
		/// このパスを指す登録済みのお気に入り。無ければ null。
		/// </summary>
		public FavoriteItem? Favorite { get; set; }

		/// <summary>
		/// 直下の子ノード。
		/// </summary>
		public List<TrieNode> Children { get; } = new();

		/// <summary>
		/// 指定パスの作業ノードを生成する。
		/// </summary>
		/// <param name="path">このノードが指すフォルダーの正規化済みフルパス。</param>
		public TrieNode(string path)
		{
			Path = path;
		}
	}
}
