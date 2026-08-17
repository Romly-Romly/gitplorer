// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Helpers;
using Gitplorer.Core.Models;
using LibGit2Sharp;

namespace Gitplorer.Core.Services;

/// <summary>
/// LibGit2Sharp を用いて git リポジトリの検出とコミットログの読み取りを担う。
/// </summary>
public sealed class GitService
{
	/// <summary>
	/// git の空 blob の SHA。差分の片側が存在しない(追加・削除)とき、その側を空ファイルとして見せるための内容識別子に用いる。
	/// </summary>
	private const string EmptyBlobSha = "e69de29bb2d1d6434b8b29ae775ad8c2e48c5391";

	/// <summary>
	/// コミットログの行へ添える本文抜粋の最大文字数。表示は 1 行の残り幅で省略される前提のため、行に入り得る分だけ保持して数千コミット分の本文全文を抱え込まないようにする。
	/// </summary>
	private const int MessageExcerptMaxLength = 200;

	/// <summary>
	/// 外部の比較アプリへ渡す一時ファイルの置き場。コミットや索引の blob をファイルとして見せる際の書き出し先。
	/// </summary>
	private readonly DiffTempStore diffTempStore;

	public GitService(DiffTempStore diffTempStore)
	{
		this.diffTempStore = diffTempStore;
	}




	/// <summary>
	/// 指定フォルダーがそれ自身リポジトリの根かを調べる。上位方向へは遡らないため、リポジトリ配下の子孫フォルダーではリポジトリ無しと判じる。リポジトリの中に別のリポジトリを構える使い方では、子孫フォルダーで上位のリポジトリを掴むと、そのフォルダーを新たなリポジトリに仕立てる最中でも上位の履歴が現れてしまう。現在地と表示内容を常に一致させるため、根に立ったときだけリポジトリとして扱う。
	/// 根でなければリポジトリ無しと確定し、根らしいのに開けなかったときは、ロックや一時的なアクセス不可の可能性があるため判定を保留する。呼び出し側はこの区分を見て、リポジトリ無しと判定保留を取り違えずに扱う。
	/// </summary>
	/// <param name="path">調べるフォルダーのパス。</param>
	/// <returns>検出結果の区分と、開けたときの位置情報。判定を保留するときは、監視を保つ手掛かりとして掴めた .git パスを伴う。</returns>
	public RepositoryProbe Discover(string path)
	{
		string? gitPath = null;
		try
		{
			// .git はディレクトリとは限らない。submodule や linked worktree では、本体の git ディレクトリの在り処を記した 1 つのファイルになる。いずれも作業ツリーの根なのでリポジトリとして扱う。
			var dotGit = Path.Combine(path, ".git");
			if (Directory.Exists(dotGit) || File.Exists(dotGit))
			{
				gitPath = dotGit;
			}
			else if (!Repository.IsValid(path))
			{
				// .git を持たず、フォルダーそのものが git ディレクトリ(bare リポジトリ)でもない。リポジトリではないと確定できる。
				return RepositoryProbe.Absent;
			}

			// 作業ツリーの根、または git ディレクトリそのものを開く。この開き方は上位方向を探索しないため、根でないフォルダーが上位のリポジトリを掴むことはない。
			using var repo = new Repository(path);
			var repositoryGitPath = repo.Info.Path;
			return RepositoryProbe.Found(new RepositoryLocation(repositoryGitPath, repo.Info.WorkingDirectory ?? repositoryGitPath, repo.Info.IsBare));
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			// 根らしいのに開けなかった、あるいは根かどうかの判定自体ができなかった。コミット中のロックや一時的なアクセス不可でも起こるため、リポジトリ無しとは断定せず判定を保留する。掴めた .git パスがあれば、監視を保って次の変化で読み直せるよう伴わせる。
			return RepositoryProbe.Unavailable(gitPath);
		}
	}




	/// <summary>
	/// 指定フォルダーがそれ自身リポジトリの根かどうかと、根であるときのその種類を返す。<see cref="Discover"/> と同じく上位方向へは遡らないため、リポジトリ配下の子孫フォルダーでは「根ではない」になる。.git がファイル(gitfile)のときはその指す先の所在で、サブモジュールと linked worktree を独立したリポジトリから見分ける。パンくずの各階層に根の印を種類付きで付けるために用いる。
	/// </summary>
	/// <param name="path">調べるフォルダーのパス。</param>
	/// <returns>根の種類。作業ツリーの根でも git ディレクトリそのもの(bare リポジトリ)でもないときと、開けないときは <see cref="RepositoryRootKind.None"/>。</returns>
	public RepositoryRootKind GetRootKind(string path)
	{
		try
		{
			if (!Repository.IsValid(path))
			{
				return RepositoryRootKind.None;
			}

			var target = ResolveGitFileTarget(path);
			return target is null ? RepositoryRootKind.Repository : ClassifyGitFileTarget(target);
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return RepositoryRootKind.None;
		}
	}




	/// <summary>
	/// 指定フォルダー直下の .git がファイル(gitfile)のとき、その中の gitdir: 行が指す git ディレクトリをフルパスへ解決して返す。.git がファイルでないときと、gitfile として読み取れないときは null。サブモジュールの gitfile は相対パスで書かれることが多いため、フォルダーを基準に絶対化する。
	/// </summary>
	/// <param name="path">調べるフォルダーのパス。</param>
	/// <returns>gitfile の指す git ディレクトリのフルパス。gitfile でなければ null。</returns>
	private static string? ResolveGitFileTarget(string path)
	{
		var dotGit = Path.Combine(path, ".git");
		if (!File.Exists(dotGit))
		{
			return null;
		}

		// gitfile は "gitdir: <パス>" の 1 行を持つ小さなテキストファイル。
		foreach (var line in File.ReadLines(dotGit))
		{
			if (line.StartsWith("gitdir:", StringComparison.Ordinal))
			{
				var target = line["gitdir:".Length..].Trim();
				if (target.Length == 0)
				{
					return null;
				}

				return Path.GetFullPath(Path.IsPathRooted(target) ? target : Path.Combine(path, target));
			}
		}

		return null;
	}




	/// <summary>
	/// gitfile の指す git ディレクトリの所在から、その作業ツリーの種類を見分ける。親ディレクトリ名が worktrees なら linked worktree、パスに .git/modules を含むならサブモジュール、どちらでもなければ独立したリポジトリとみなす。
	/// </summary>
	/// <param name="target">gitfile の指す git ディレクトリのフルパス。</param>
	/// <returns>作業ツリーの種類。</returns>
	private static RepositoryRootKind ClassifyGitFileTarget(string target)
	{
		var normalized = target.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar);

		// linked worktree の git ディレクトリは、本体の git ディレクトリ内の worktrees ディレクトリ直下に作られる。サブモジュールのリポジトリへ worktree を足した場合(.git/modules の下に worktrees が並ぶ)もこちらに該当するため、modules より先に判じる。
		if (string.Equals(Path.GetFileName(Path.GetDirectoryName(normalized)), "worktrees", StringComparison.OrdinalIgnoreCase))
		{
			return RepositoryRootKind.Worktree;
		}

		// サブモジュールの git ディレクトリは、親リポジトリの .git/modules 配下に置かれる。
		var marker = $"{Path.DirectorySeparatorChar}.git{Path.DirectorySeparatorChar}modules{Path.DirectorySeparatorChar}";
		if (normalized.Contains(marker, StringComparison.OrdinalIgnoreCase))
		{
			return RepositoryRootKind.Submodule;
		}

		return RepositoryRootKind.Repository;
	}




	/// <summary>
	/// 指定の作業ツリーの根がサブモジュールであるとき、その親リポジトリとの関係を返す。gitfile の指す先が親リポジトリの .git/modules 配下であることをサブモジュールの証とし、親リポジトリは作業ツリーを上位方向へ遡って最も近いリポジトリの根として求める。サブモジュールの作業ツリーは親リポジトリの作業ツリーの内側に置かれるため、最も近い根がそのまま直接の親になる。サブモジュールでないときと、親を見つけられなかったときは null。
	/// </summary>
	/// <param name="workingDirectory">調べる作業ツリーの根のパス。</param>
	/// <returns>親リポジトリのフォルダー名・所在と、親リポジトリ内でのサブモジュールの相対パス。サブモジュールでなければ null。</returns>
	public SubmoduleContext? GetSubmoduleContext(string workingDirectory)
	{
		try
		{
			var root = Path.TrimEndingDirectorySeparator(workingDirectory);
			var target = ResolveGitFileTarget(root);
			if (target is null || ClassifyGitFileTarget(target) != RepositoryRootKind.Submodule)
			{
				return null;
			}

			for (var parent = Directory.GetParent(root); parent is not null; parent = parent.Parent)
			{
				if (Repository.IsValid(parent.FullName))
				{
					var pathInParent = Path.GetRelativePath(parent.FullName, root).Replace(Path.DirectorySeparatorChar, '/');
					return new SubmoduleContext(parent.Name, parent.FullName, pathInParent);
				}
			}

			return null;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return null;
		}
	}










	/// <summary>
	/// 指定リポジトリの HEAD から新しい順にコミットを取得する。取得は指定の件数までに留めつつ、その先にまだ古いコミットが残っているかも併せて返し、呼び出し側が末尾からの追加読み込みの要否を判じられるようにする。LibGit2Sharp のオブジェクトは内部で破棄し、表示用の値だけを抜き出して返す。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="maxCount">取得するコミットの最大件数。</param>
	/// <returns>新しい順に並んだコミット情報の一覧と、その先に古いコミットが残っているかどうか。コミットが無い場合や読み取りに失敗した場合は空の一区切り。</returns>
	public CommitPage GetCommits(string gitPath, int maxCount)
	{
		var commits = new List<CommitInfo>();
		bool hasMore = false;
		try
		{
			using var repo = new Repository(gitPath);

			// リポジトリの全ブランチの先端から辿れるコミットを対象にする。並びは新しい順を基調としつつ位相順を優先し、親が子より前へ来ないようにする。グラフ描画は各コミットの親を下方の行に見つけてレーンを閉じる前提のため、subtree の潰しコミットのように親子が同時刻でも順序が入れ替わらないようにする必要がある。期間ごとのグループ表示と、その上へ重ねるグラフの描画に渡す。
			var filter = new CommitFilter
			{
				IncludeReachableFrom = CollectBranchTips(repo),
				SortBy = CommitSortStrategies.Topological | CommitSortStrategies.Time,
			};

			// ブランチとタグは、いずれも指すコミットのハッシュごとにまとめておき、各コミットへ札として配る。
			var branchesByCommit = CollectBranchesByCommit(repo);
			var tagsByCommit = CollectTagsByCommit(repo);

			// HEAD の指す先を控え、該当するコミットへ現在地の印を立てる。ブランチの札ではなく HEAD そのものを見るため、どのブランチも指していない detached HEAD でも印が付く。
			var headSha = repo.Head.Tip?.Sha;

			// 上限より 1 件だけ多く辿り、余りが出るかどうかでこの先に古いコミットが残っているかを判じる。余った 1 件は表示には用いず、そこで辿るのをやめる。
			foreach (var commit in repo.Commits.QueryBy(filter).Take(maxCount + 1))
			{
				if (commits.Count == maxCount)
				{
					hasMore = true;
					break;
				}

				var sha = commit.Sha;
				commits.Add(new CommitInfo(
					sha,
					GitSha.Shorten(sha),
					commit.MessageShort,
					BuildMessageExcerpt(commit.Message),
					commit.Author.Name,
					commit.Author.Email,
					commit.Author.When)
				{
					ParentShas = commit.Parents.Select(p => p.Sha).ToArray(),
					Branches = branchesByCommit.TryGetValue(sha, out var branches) ? branches : [],
					Tags = tagsByCommit.TryGetValue(sha, out var tags) ? tags : [],
					IsHead = sha == headSha,
				});
			}

			// スタッシュはブランチにも HEAD にも辿れず上の探索網に掛からない。実体はコミットなので、土台から一節生えたコミットとして時系列の位置へ差し込む。
			MergeStashes(commits, CollectStashes(repo));
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
		}

		return new CommitPage(commits, hasMore);
	}










	/// <summary>
	/// リポジトリの全ブランチの先端コミットを、重複を除いて集める。コミットログを特定のブランチに絞らず、すべてのブランチから辿れるコミットを対象にするために用いる。どのブランチも指していない先端(切り離された HEAD 等)を取りこぼさないよう、HEAD の先端も補う。コミットの無いリポジトリでは空を返す。
	/// </summary>
	/// <param name="repo">対象のリポジトリ。</param>
	/// <returns>全ブランチと HEAD の先端コミット。重複は除く。</returns>
	private static IReadOnlyList<Commit> CollectBranchTips(Repository repo)
	{
		var tips = new List<Commit>();
		var seen = new HashSet<string>(StringComparer.Ordinal);

		foreach (var branch in repo.Branches)
		{
			if (branch.Tip is Commit tip && seen.Add(tip.Sha))
			{
				tips.Add(tip);
			}
		}

		// どのブランチも指していない先端も辿れるよう、HEAD の先端を補う。既にいずれかのブランチで拾えていれば重複として省く。
		if (repo.Head.Tip is Commit headTip && seen.Add(headTip.Sha))
		{
			tips.Add(headTip);
		}

		return tips;
	}










	/// <summary>
	/// リポジトリのブランチを、指し示す先端コミットのハッシュごとにまとめる。ローカルとリモート追跡枝のいずれも対象にする。リモートの HEAD ポインタ(origin/HEAD 等)は特定の枝を指すだけの symbolic ref で、札にすると実在の枝と重なるため除く。1 つのコミットに複数のブランチが集まるときは、現在の枝(HEAD)を先頭に、続けてローカル・リモートの順、その中は名前の昇順で並べて表示を安定させる。コミットログでメッセージの前に付す札の元にする。
	/// </summary>
	/// <param name="repo">対象のリポジトリ。</param>
	/// <returns>コミットのハッシュから、そこを先端とするブランチの一覧への対応。各ブランチは名前とローカル/リモートの別、HEAD か否かを持つ。ブランチの先端でないコミットは含めない。</returns>
	private static Dictionary<string, List<BranchRef>> CollectBranchesByCommit(Repository repo)
	{
		var map = new Dictionary<string, List<BranchRef>>(StringComparer.Ordinal);
		foreach (var branch in repo.Branches)
		{
			// 先端がコミットでない、あるいはリモートの HEAD ポインタ(origin/HEAD 等)は札の対象にしない。
			if (branch.Tip is not Commit tip || branch.FriendlyName.EndsWith("/HEAD", StringComparison.Ordinal))
			{
				continue;
			}

			if (!map.TryGetValue(tip.Sha, out var list))
			{
				list = new List<BranchRef>();
				map[tip.Sha] = list;
			}

			list.Add(new BranchRef(branch.FriendlyName, branch.IsRemote, branch.IsCurrentRepositoryHead));
		}

		// 1 つのコミットに複数のブランチが集まるときは、現在の枝・ローカル・リモートの順で、その中は名前の昇順で並べて表示を安定させる。
		foreach (var list in map.Values)
		{
			list.Sort(CompareBranches);
		}

		return map;
	}









	/// <summary>
	/// 2 つのブランチの札を、表示順を安定させる基準で比べる。現在チェックアウト中の枝(HEAD)を最優先で先頭に、次にローカルをリモートより前に置き、同じ区分どうしは名前の昇順で並べる。
	/// </summary>
	/// <param name="a">比べるブランチ。</param>
	/// <param name="b">比べるブランチ。</param>
	/// <returns>a が先なら負、b が先なら正、同順なら 0。</returns>
	private static int CompareBranches(BranchRef a, BranchRef b)
	{
		if (a.IsHead != b.IsHead)
		{
			return a.IsHead ? -1 : 1;
		}

		if (a.IsRemote != b.IsRemote)
		{
			return a.IsRemote ? 1 : -1;
		}

		return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
	}









	/// <summary>
	/// リポジトリのタグを、指し示すコミットのハッシュごとにまとめる。軽量タグと注釈付きタグのいずれも、剥がした先がコミットのものだけを対象にする。1 つのコミットに複数のタグが付くときは名前を昇順に並べて表示を安定させる。コミットログでメッセージの前に付す札の元にする。
	/// </summary>
	/// <param name="repo">対象のリポジトリ。</param>
	/// <returns>コミットのハッシュから、それを指すタグの一覧への対応。各タグは名前と注釈付きか否かを持つ。タグの無いコミットは含めない。</returns>
	private static Dictionary<string, List<TagRef>> CollectTagsByCommit(Repository repo)
	{
		var map = new Dictionary<string, List<TagRef>>(StringComparer.Ordinal);
		foreach (var tag in repo.Tags)
		{
			if (tag.PeeledTarget is not Commit commit)
			{
				continue;
			}

			if (!map.TryGetValue(commit.Sha, out var list))
			{
				list = new List<TagRef>();
				map[commit.Sha] = list;
			}

			// 注釈付きタグは、札のホバーで見せる中身(メッセージ・貼った人・日時)を注釈オブジェクトから拾う。軽量タグは名前だけを持たせる。
			if (tag.Annotation is TagAnnotation annotation)
			{
				var tagger = annotation.Tagger;
				list.Add(new TagRef(tag.FriendlyName, true)
				{
					Message = annotation.Message?.TrimEnd(),
					TaggerName = tagger?.Name,
					TaggerEmail = tagger?.Email,
					When = tagger?.When,
				});
			}
			else
			{
				list.Add(new TagRef(tag.FriendlyName, false));
			}
		}

		// 1 つのコミットに複数のタグが付くときは、名前を昇順に並べて表示を安定させる。
		foreach (var list in map.Values)
		{
			list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
		}

		return map;
	}




	/// <summary>
	/// リポジトリのスタッシュを、コミットログへ並べる表示用のコミットとして集める。スタッシュは内部で作業ツリー・索引・未追跡の複数コミットに分かれるが、その区別は畳み、作業ツリーの節点(本体)だけを、親を土台(スタッシュ作成時の HEAD)1 つに絞ったコミットとして扱う。これにより土台から一節だけ生えた枝として描かれ、選ぶと本体と土台の差分がそのまま出る。
	/// </summary>
	/// <param name="repo">対象のリポジトリ。</param>
	/// <returns>スタッシュを表す表示用コミットの一覧。新しいスタッシュが先。スタッシュが無ければ空。</returns>
	private static List<CommitInfo> CollectStashes(Repository repo)
	{
		var result = new List<CommitInfo>();
		foreach (var stash in repo.Stashes)
		{
			if (stash.WorkTree is not Commit work || stash.Base is not Commit baseCommit)
			{
				continue;
			}

			var sha = work.Sha;
			result.Add(new CommitInfo(
				sha,
				GitSha.Shorten(sha),
				work.MessageShort,
				BuildMessageExcerpt(work.Message),
				work.Author.Name,
				work.Author.Email,
				work.Author.When)
			{
				// 索引・未追跡の補助コミットは畳み、土台から一節だけ生えた枝として見せるため親を土台 1 つに絞る。
				ParentShas = [baseCommit.Sha],
				IsStash = true,
			});
		}

		return result;
	}




	/// <summary>
	/// スタッシュを表すコミットを、既にある新しい順のコミット列へ時系列の位置で差し込む。既存の並びの相対順を崩さず、各スタッシュを自分の作成時刻が収まる位置(それより古いコミットの直前)へ挿す。土台のコミットが自分より下(古い側)に来るため、グラフのレーンが土台へ向けて素直に下りる。
	/// 時刻だけで位置を決めると、土台と時刻が並ぶ(あるいは逆転する)ときに土台がスタッシュより上へ来てしまう。グラフは親が子より下に来ることを前提にレーンを引くため、その場合は土台の直前まで引き上げて差し込む。
	/// </summary>
	/// <param name="commits">差し込み先の、新しい順に並んだコミット列。ここへ直接挿し込む。</param>
	/// <param name="stashes">差し込むスタッシュのコミット。</param>
	private static void MergeStashes(List<CommitInfo> commits, IReadOnlyList<CommitInfo> stashes)
	{
		foreach (var stash in stashes)
		{
			int index = 0;
			while (index < commits.Count && commits[index].When >= stash.When)
			{
				index += 1;
			}

			int baseIndex = IndexOfSha(commits, stash.ParentShas);
			if (baseIndex >= 0 && baseIndex < index)
			{
				index = baseIndex;
			}

			commits.Insert(index, stash);
		}
	}




	/// <summary>
	/// スタッシュの土台コミットが並びのどこに居るかを探す。スタッシュの親は土台 1 つに絞ってあるため、その最初の親を探す。
	/// </summary>
	/// <param name="commits">探す先のコミット列。</param>
	/// <param name="parentShas">スタッシュの親ハッシュ。最初の要素を土台と見なす。</param>
	/// <returns>土台コミットの添字。親を持たないか、土台が列に含まれていなければ -1。</returns>
	private static int IndexOfSha(List<CommitInfo> commits, IReadOnlyList<string> parentShas)
	{
		if (parentShas.Count == 0)
		{
			return -1;
		}

		var sha = parentShas[0];
		for (int i = 0; i < commits.Count; i++)
		{
			if (commits[i].Sha == sha)
			{
				return i;
			}
		}

		return -1;
	}










	/// <summary>
	/// 指定リポジトリのすべてのブランチとタグを、参照ピッカーに並べる表示用の一覧として集める。ブランチは先端がコミットのものだけを対象にし、リモートの HEAD ポインタ(origin/HEAD 等)は実在の枝と重なるため除く。タグは剥がした先がコミットのものだけを対象にする。並びは、ローカルブランチが HEAD を先頭にした名前の昇順、リモート追跡ブランチが名前の昇順、タグが指すコミットの新しい順(同時刻は名前の昇順)。ローカル・リモート・タグの順に連ねて返し、呼び出し側は種別でグループへ分ける。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <returns>ブランチとタグの一覧。読み取りに失敗した場合は空。</returns>
	public IReadOnlyList<RepoRefItem> GetRefs(string gitPath)
	{
		try
		{
			using var repo = new Repository(gitPath);

			var locals = new List<RepoRefItem>();
			var remotes = new List<RepoRefItem>();
			foreach (var branch in repo.Branches)
			{
				// 先端がコミットでない、あるいはリモートの HEAD ポインタ(origin/HEAD 等)は一覧に載せない。
				if (branch.Tip is not Commit tip || branch.FriendlyName.EndsWith("/HEAD", StringComparison.Ordinal))
				{
					continue;
				}

				var target = branch.IsRemote ? remotes : locals;
				target.Add(new RepoRefItem(branch.FriendlyName, branch.IsRemote ? RepoRefKind.RemoteBranch : RepoRefKind.LocalBranch, tip.Sha, branch.IsCurrentRepositoryHead, tip.Committer.When));
			}

			var tags = new List<RepoRefItem>();
			foreach (var tag in repo.Tags)
			{
				if (tag.PeeledTarget is not Commit commit)
				{
					continue;
				}

				tags.Add(new RepoRefItem(tag.FriendlyName, RepoRefKind.Tag, commit.Sha, false, commit.Committer.When));
			}

			// ローカルは HEAD を先頭に、続けて名前の昇順。リモートは名前の昇順。タグは新旧を探しやすいよう指すコミットの新しい順にし、同時刻は名前で安定させる。
			locals.Sort((a, b) => a.IsHead != b.IsHead ? (a.IsHead ? -1 : 1) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
			remotes.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
			tags.Sort((a, b) => a.When != b.When ? b.When.CompareTo(a.When) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

			var result = new List<RepoRefItem>(locals.Count + remotes.Count + tags.Count);
			result.AddRange(locals);
			result.AddRange(remotes);
			result.AddRange(tags);
			return result;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return [];
		}
	}




	/// <summary>
	/// 指定のコミットが、コミットログの並びの何番目に現れるかを数える。<see cref="GetCommits"/> と同じ対象(全ブランチと HEAD の先端から辿れるコミット)を同じ順序(位相順を優先した新しい順)で辿るため、返る位置はコミットログの読み込み上限へそのまま写せる。読み込み済みの範囲の外にある参照へ跳ぶとき、どこまで読み足せばそのコミットが載るかを先に知るために用いる。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="sha">探すコミットの完全なハッシュ。</param>
	/// <param name="maxCount">辿るコミットの上限。巨大リポジトリで際限なく歩かないための打ち切り。</param>
	/// <returns>先頭を 1 とする位置。上限までに見つからないときと、読み取りに失敗したときは -1。</returns>
	public int FindCommitPosition(string gitPath, string sha, int maxCount)
	{
		try
		{
			using var repo = new Repository(gitPath);
			var filter = new CommitFilter
			{
				IncludeReachableFrom = CollectBranchTips(repo),
				SortBy = CommitSortStrategies.Topological | CommitSortStrategies.Time,
			};

			int position = 0;
			foreach (var commit in repo.Commits.QueryBy(filter).Take(maxCount))
			{
				position += 1;
				if (string.Equals(commit.Sha, sha, StringComparison.Ordinal))
				{
					return position;
				}
			}

			return -1;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return -1;
		}
	}




	/// <summary>
	/// 指定リポジトリの HEAD の表示名を返す。ブランチをチェックアウトしているときはそのブランチ名、切り離された HEAD ではその指すコミットの短縮ハッシュにする。参照ピッカーの入口ボタンに現在地の枝を掲げるために用いる。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <returns>HEAD の表示名。読み取りに失敗した場合は null。</returns>
	public string? GetHeadName(string gitPath)
	{
		try
		{
			using var repo = new Repository(gitPath);
			if (repo.Info.IsHeadDetached && repo.Head.Tip is Commit tip)
			{
				return GitSha.Shorten(tip.Sha);
			}

			return repo.Head.FriendlyName;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return null;
		}
	}




	/// <summary>
	/// 指定リポジトリのサブモジュールとリモートを、関連リポジトリピッカーに並べる表示用の一覧として集める。サブモジュールは深さに関わらず登録されている全件を、未取得(チェックアウトしていない)のものも含めて拾い、選んだときに移動するフォルダーのフルパスを持たせる。リモートは登録名と接続先を拾い、ブラウザーで開ける URL へ写せるものにはその値を持たせる。いずれも名前の昇順で、サブモジュール・リモートの順に連ねて返し、呼び出し側は種別でグループへ分ける。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <returns>サブモジュールとリモートの一覧。読み取りに失敗した場合は空。</returns>
	public IReadOnlyList<RelatedRepoItem> GetRelatedRepos(string gitPath)
	{
		try
		{
			using var repo = new Repository(gitPath);
			var result = new List<RelatedRepoItem>();

			// サブモジュールは作業ツリーの中のフォルダーとして立つため、作業ツリーを持たない bare リポジトリでは対象にしない。
			if (repo.Info.WorkingDirectory is string workDir)
			{
				var submodules = new List<RelatedRepoItem>();
				foreach (var submodule in repo.Submodules)
				{
					// 取得済みかどうかは、作業ツリーにチェックアウトされたコミットの有無で判じる。未取得のものは登録だけがありフォルダーが空の状態で、ツリーを歩いても気づけないため、ここに並べて存在を知らせつつ、薄い見た目とツールチップで中身が無いことを伝える。
					var workDirSha = submodule.WorkDirCommitId?.Sha;
					var state = workDirSha is null ? CoreLoc.Get("SubmoduleNotCheckedOutEmptyFolder") : CoreLoc.Format("SubmoduleCheckedOut", GitSha.Shorten(workDirSha));
					submodules.Add(new RelatedRepoItem(submodule.Path, RelatedRepoKind.Submodule, workDirSha is null ? CoreLoc.Get("SubmoduleNotCheckedOut") : GitSha.Shorten(workDirSha), workDirSha is null)
					{
						NavigateTarget = Path.GetFullPath(Path.Combine(workDir, submodule.Path.Replace('/', Path.DirectorySeparatorChar))),
						Tooltip = $"{submodule.Name}\n{submodule.Url}\n{state}",
					});
				}

				submodules.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
				result.AddRange(submodules);
			}

			var remotes = new List<RelatedRepoItem>();
			foreach (var remote in repo.Network.Remotes)
			{
				var browseUrl = ToBrowseUrl(remote.Url);
				var note = browseUrl is null ? CoreLoc.Get("RemoteUrlNotBrowsable") : CoreLoc.Get("RemoteOpenInBrowser");
				remotes.Add(new RelatedRepoItem(remote.Name, RelatedRepoKind.Remote, remote.Url ?? string.Empty, browseUrl is null)
				{
					BrowseUrl = browseUrl,
					Tooltip = $"{remote.Name}\n{remote.Url}\n{note}",
				});
			}

			remotes.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
			result.AddRange(remotes);
			return result;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return [];
		}
	}




	/// <summary>
	/// リモートの接続先 URL を、ブラウザーで開けるホスティングページの URL へ写す。http(s) はそのまま用い、ssh 系(ssh:// と git@host:path の scp 形式)は、主要なホスティングサービスが同じホスト名・同じパスの https ページを持つ慣習に頼って https へ写す。いずれも末尾の .git は落として素のリポジトリページにする。写せない形式(git:// やローカルパス等)は null。
	/// </summary>
	/// <param name="url">リモートの接続先 URL。</param>
	/// <returns>ブラウザーで開く URL。写せないときは null。</returns>
	private static string? ToBrowseUrl(string? url)
	{
		if (string.IsNullOrWhiteSpace(url))
		{
			return null;
		}

		if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
		{
			return TrimRepositorySuffix(url);
		}

		if (url.StartsWith("ssh://", StringComparison.OrdinalIgnoreCase))
		{
			if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Host.Length > 0)
			{
				return TrimRepositorySuffix($"https://{uri.Host}{uri.AbsolutePath}");
			}

			return null;
		}

		// スキームを持たず user@host:path の形なら scp 形式とみなす。@ を必須にすることで、C:\ のようなローカルパスを誤って写さないようにする。
		if (!url.Contains("://", StringComparison.Ordinal))
		{
			int at = url.IndexOf('@');
			int colon = at < 0 ? -1 : url.IndexOf(':', at + 1);
			if (at > 0 && colon > at + 1 && colon < url.Length - 1)
			{
				var host = url[(at + 1)..colon];
				var path = url[(colon + 1)..].TrimStart('/');
				return TrimRepositorySuffix($"https://{host}/{path}");
			}
		}

		return null;
	}




	/// <summary>
	/// リポジトリの URL の末尾から、リポジトリの指定に付く余分(.git と末尾のスラッシュ)を落とす。ホスティングページの URL として整えるために用いる。
	/// </summary>
	/// <param name="url">整える URL。</param>
	/// <returns>末尾を整えた URL。</returns>
	private static string TrimRepositorySuffix(string url)
	{
		var trimmed = url.TrimEnd('/');
		return trimmed.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? trimmed[..^4] : trimmed;
	}




	/// <summary>
	/// 指定リポジトリの作業ツリーの未コミットの変更を種別ごとに数える。ステージ済みか否かは区別せず各ファイルを1回だけ数え、新規は「追加」、削除は「削除」、それ以外の変更(内容変更・型変更・名前変更・競合)は「変更」へ振り分ける。無視ファイルは数えない。LibGit2Sharp のオブジェクトは内部で破棄し、件数だけを返す。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <returns>種別ごとの件数。読み取りに失敗した場合は空の集計。</returns>
	public WorkingTreeStatus GetWorkingTreeStatus(string gitPath)
	{
		try
		{
			using var repo = new Repository(gitPath);
			var status = repo.RetrieveStatus(new StatusOptions
			{
				IncludeUntracked = true,
				IncludeIgnored = false,
				DetectRenamesInIndex = true,
				DetectRenamesInWorkDir = true,
			});

			int modified = 0;
			int added = 0;
			int deleted = 0;
			foreach (var entry in status)
			{
				var state = entry.State;

				// 新規はステージ済み・未追跡のいずれも「追加」とする。ただし加わってから作業ツリーで消された場合は削除側に寄せる。
				bool isNew = state.HasFlag(FileStatus.NewInIndex) || state.HasFlag(FileStatus.NewInWorkdir);
				bool isDeleted = state.HasFlag(FileStatus.DeletedFromIndex) || state.HasFlag(FileStatus.DeletedFromWorkdir);

				if (isNew && !isDeleted)
				{
					added += 1;
				}
				else if (isDeleted)
				{
					deleted += 1;
				}
				else
				{
					modified += 1;
				}
			}

			return new WorkingTreeStatus(modified, added, deleted);
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return WorkingTreeStatus.Empty;
		}
	}




	/// <summary>
	/// 指定コミットの、親との差分ファイルの一覧を取得する。ルートコミット(親が無い)のときは空ツリーとの差分を取り、全ファイルを追加として返す。コミットにはステージ済み・未ステージの区別が無いため、見出し無しの 1 グループにまとめて返す。パスはリポジトリのルートからの相対パス。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="sha">差分を取るコミットの完全なハッシュ。</param>
	/// <returns>変更ファイルを収めた見出し無しの 1 グループ。変更が無い場合や読み取りに失敗した場合は空の一覧。</returns>
	public IReadOnlyList<DiffFileGroup> GetCommitFileChanges(string gitPath, string sha)
	{
		try
		{
			using var repo = new Repository(gitPath);
			if (repo.Lookup<Commit>(sha) is not Commit commit)
			{
				return [];
			}

			var parent = commit.Parents.FirstOrDefault();
			var changes = repo.Diff.Compare<TreeChanges>(parent?.Tree, commit.Tree);

			var entries = new List<DiffFileEntry>();
			foreach (var change in changes)
			{
				entries.Add(ToDiffFileEntry(change));
			}

			if (entries.Count == 0)
			{
				return [];
			}

			entries.Sort(CompareDiffByPath);
			return [new DiffFileGroup(string.Empty, isHeaderless: true, entries)];
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return [];
		}
	}




	/// <summary>
	/// 指定コミットの詳細を取得する。コミットログの一覧が持つ値では足りない、選択した 1 件でしか要らない値(メッセージの本文、コミッター、親)をここで読み出す。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="sha">詳細を取るコミットの完全なハッシュ。</param>
	/// <returns>コミットの詳細。該当のコミットが無い場合や読み取りに失敗した場合は null。</returns>
	public CommitDetail? GetCommitDetail(string gitPath, string sha)
	{
		try
		{
			using var repo = new Repository(gitPath);
			if (repo.Lookup<Commit>(sha) is not Commit commit)
			{
				return null;
			}

			return new CommitDetail(
				commit.Sha,
				GitSha.Shorten(commit.Sha),
				commit.MessageShort,
				ExtractBody(commit.Message),
				commit.Author.Name,
				commit.Author.Email,
				commit.Author.When,
				commit.Committer.Name,
				commit.Committer.Email,
				commit.Committer.When,
				commit.Parents.Select(parent => parent.Sha).ToArray());
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return null;
		}
	}




	/// <summary>
	/// コミットメッセージの全文から本文を取り出す。最初の空行までを件名、その後を本文とみなす git の流儀に沿う。空行を含まない(件名だけの)メッセージでは空を返す。前後の余分な改行は落とし、本文の途中の空行はそのまま残す。
	/// </summary>
	/// <param name="message">コミットメッセージの全文。</param>
	/// <returns>本文。本文が無ければ空文字列。</returns>
	private static string ExtractBody(string message)
	{
		var normalized = message.Replace("\r\n", "\n").Replace('\r', '\n');
		var separator = normalized.IndexOf("\n\n", StringComparison.Ordinal);
		return separator < 0 ? string.Empty : normalized[(separator + 2)..].Trim('\n');
	}




	/// <summary>
	/// コミットメッセージの全文から、コミットログで表題の後ろへ淡色で添える本文の抜粋を作る。本文の各行を空白 1 つで繋いで 1 行に均し、先頭から <see cref="MessageExcerptMaxLength"/> 文字で打ち切る。
	/// </summary>
	/// <param name="message">コミットメッセージの全文。</param>
	/// <returns>1 行に均した本文の抜粋。本文が無ければ空文字列。</returns>
	private static string BuildMessageExcerpt(string message)
	{
		var body = ExtractBody(message);
		if (body.Length == 0)
		{
			return string.Empty;
		}

		var flattened = string.Join(' ', body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
		return flattened.Length <= MessageExcerptMaxLength ? flattened : flattened[..MessageExcerptMaxLength];
	}




	/// <summary>
	/// 指定リポジトリの作業ツリーの未コミットの変更を、「未ステージ」「ステージ済み」の 2 グループに振り分けて取得する。1 つのファイルが両方に該当する(ステージ後にさらに編集した等)ときは、両グループに現れる。無視ファイルは含めない。該当の無いグループは返さない。パスはリポジトリのルートからの相対パス。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <returns>未ステージ・ステージ済みのグループ。該当の無いグループは含めない。読み取りに失敗した場合は空の一覧。</returns>
	public IReadOnlyList<DiffFileGroup> GetWorkingTreeFileChanges(string gitPath)
	{
		try
		{
			using var repo = new Repository(gitPath);
			var status = repo.RetrieveStatus(new StatusOptions
			{
				IncludeUntracked = true,
				IncludeIgnored = false,
				DetectRenamesInIndex = true,
				DetectRenamesInWorkDir = true,
			});

			var unstaged = new List<DiffFileEntry>();
			var staged = new List<DiffFileEntry>();
			foreach (var entry in status)
			{
				var state = entry.State;

				// 索引側(HEAD と索引の差)はステージ済みの変更。
				if (IndexChangeKind(state) is DiffChangeKind stagedKind)
				{
					var old = state.HasFlag(FileStatus.RenamedInIndex) ? entry.HeadToIndexRenameDetails?.OldFilePath : null;
					staged.Add(new DiffFileEntry(entry.FilePath, stagedKind, old, WorkingTreeSide.Staged));
				}

				// 作業ツリー側(索引と作業ツリーの差)は未ステージの変更。
				if (WorkdirChangeKind(state) is DiffChangeKind unstagedKind)
				{
					var old = state.HasFlag(FileStatus.RenamedInWorkdir) ? entry.IndexToWorkDirRenameDetails?.OldFilePath : null;
					unstaged.Add(new DiffFileEntry(entry.FilePath, unstagedKind, old, WorkingTreeSide.Unstaged));
				}
			}

			var groups = new List<DiffFileGroup>();
			if (unstaged.Count > 0)
			{
				unstaged.Sort(CompareDiffByPath);
				groups.Add(new DiffFileGroup(CoreLoc.Get("DiffGroupUnstaged"), isHeaderless: false, unstaged, WorkingTreeSide.Unstaged));
			}

			if (staged.Count > 0)
			{
				staged.Sort(CompareDiffByPath);
				groups.Add(new DiffFileGroup(CoreLoc.Get("DiffGroupStaged"), isHeaderless: false, staged, WorkingTreeSide.Staged));
			}

			return groups;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return [];
		}
	}




	/// <summary>
	/// 指定リポジトリで、渡したパスの変更を索引へ載せる(ステージする)。新規・変更・削除・改名のいずれも、そのパスの作業ツリーの状態を索引へ写す。パスはリポジトリのルートからの相対パス。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="paths">ステージするファイルのリポジトリルートからの相対パス。</param>
	/// <returns>ステージできたら true。書き込みに失敗したら false。</returns>
	public bool StagePaths(string gitPath, IEnumerable<string> paths)
	{
		try
		{
			using var repo = new Repository(gitPath);
			Commands.Stage(repo, paths);
			return true;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return false;
		}
	}




	/// <summary>
	/// 指定リポジトリで、渡したパスの変更を索引から降ろす(ステージ解除する)。索引の内容を HEAD の状態へ戻し、作業ツリーには手を触れない。パスはリポジトリのルートからの相対パス。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="paths">ステージ解除するファイルのリポジトリルートからの相対パス。</param>
	/// <returns>ステージ解除できたら true。書き込みに失敗したら false。</returns>
	public bool UnstagePaths(string gitPath, IEnumerable<string> paths)
	{
		try
		{
			using var repo = new Repository(gitPath);
			Commands.Unstage(repo, paths);
			return true;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return false;
		}
	}










	/// <summary>
	/// 指定リポジトリで、索引に載っている変更を新しいコミットとして記録する。作者・コミッターの署名は git config の user.name / user.email から作る。amend が true のときは新しいコミットを作らず直前のコミット(HEAD)を差し替え、その際は作者(名前・メールアドレス・日時)を元のコミットのまま保ち、コミッターだけを現在の署名へ更新する。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="message">コミットメッセージの全文。1 行目を件名、空行を挟んだ以降を本文とする git の流儀にそのまま乗せる。</param>
	/// <param name="amend">直前のコミットを差し替えるなら true、新しいコミットを作るなら false。</param>
	/// <returns>コミットの結果の区分。成功・ステージ済みが無い・署名未設定・その他の失敗を区別する。</returns>
	public CommitResult Commit(string gitPath, string message, bool amend)
	{
		// UI のテキスト入力は改行を CR で持つことがあるが、git は LF を改行と見なす。CR のままだと件名と本文の境が git から 1 行に潰れて見えるため、CRLF と単独 CR をすべて LF へ揃えてから記録する。
		message = message.Replace("\r\n", "\n").Replace('\r', '\n');

		try
		{
			using var repo = new Repository(gitPath);

			// user.name / user.email が未設定だと署名を作れず、コミットの作者を定められない。
			var signature = repo.Config.BuildSignature(DateTimeOffset.Now);
			if (signature is null)
			{
				return CommitResult.IdentityMissing;
			}

			if (amend)
			{
				// 差し替える対象の直前コミットが無ければ amend は成り立たない。
				if (repo.Head.Tip is not Commit head)
				{
					return CommitResult.Failed;
				}

				// git commit --amend の既定に倣い、作者は元コミットのものを保ち、コミッターだけを現在の署名へ更新する。メッセージだけの修正でも通せるよう空コミットを許す。
				repo.Commit(message, head.Author, signature, new CommitOptions { AmendPreviousCommit = true, AllowEmptyCommit = true });
				return CommitResult.Success;
			}

			// 通常のコミット。作者・コミッターとも現在の署名にする。索引に載った変更が無いと EmptyCommitException が飛ぶため、空コミットは作らない。
			repo.Commit(message, signature, signature);
			return CommitResult.Success;
		}
		catch (EmptyCommitException)
		{
			return CommitResult.NothingToCommit;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return CommitResult.Failed;
		}
	}




	/// <summary>
	/// 現在チェックアウト中のブランチと、その上流(追跡先のリモート追跡枝)との進み・遅れを数える。detached HEAD や、上流を持たないブランチ、上流の実体が無いときは null。読み取りに失敗した場合も null。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <returns>上流の表示名と進み・遅れの数。上流が無いか読めないときは null。</returns>
	public UpstreamStatus? GetUpstreamStatus(string gitPath)
	{
		try
		{
			using var repo = new Repository(gitPath);
			var head = repo.Head;
			if (head.TrackedBranch is not Branch tracked || tracked.Tip is null || head.Tip is null)
			{
				return null;
			}

			var details = head.TrackingDetails;
			return new UpstreamStatus(tracked.FriendlyName, details.AheadBy ?? 0, details.BehindBy ?? 0);
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return null;
		}
	}




	/// <summary>
	/// 現在チェックアウト中のブランチへ、上流(追跡先のリモート追跡枝)を取り込む。現在のブランチに独自のコミットが無ければファストフォワードで済ませ、分岐しているときは作業ツリーへ触れる前にメモリ上でマージを試し、衝突しないと確かめられた場合に限りマージコミットを作る。衝突すると分かったときはリポジトリへ一切触れずに退く。作業ツリーの未コミットの変更が取り込みで書き換わる位置にあるときも、上書きせずに退く。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <returns>取り込みの結果の区分。</returns>
	public MergeUpstreamResult MergeUpstream(string gitPath)
	{
		try
		{
			using var repo = new Repository(gitPath);
			var head = repo.Head;
			if (head.TrackedBranch is not Branch tracked || tracked.Tip is not Commit theirs || head.Tip is not Commit ours)
			{
				return MergeUpstreamResult.NoUpstream;
			}

			var details = head.TrackingDetails;
			if ((details.BehindBy ?? 0) == 0)
			{
				return MergeUpstreamResult.UpToDate;
			}

			bool diverged = (details.AheadBy ?? 0) > 0;
			if (diverged)
			{
				// 分岐している。作業ツリーにもインデックスにも触れないメモリ上のマージで衝突の有無を先に確かめ、衝突するならリポジトリを汚す前に退く。
				var preview = repo.ObjectDatabase.MergeCommits(ours, theirs, new MergeTreeOptions());
				if (preview.Status == MergeTreeStatus.Conflicts)
				{
					return MergeUpstreamResult.WouldConflict;
				}
			}

			// マージコミットの作者を定める署名。ファストフォワードではコミットを作らないが、リフログの記録者にも用いる。
			var signature = repo.Config.BuildSignature(DateTimeOffset.Now);
			if (signature is null)
			{
				return MergeUpstreamResult.IdentityMissing;
			}

			// 独自のコミットが無ければ先端を進めるだけのファストフォワードに限定し、意図しないマージコミットを作らない。分岐しているときはマージコミットを作る。
			var options = new MergeOptions
			{
				FastForwardStrategy = diverged ? FastForwardStrategy.NoFastForward : FastForwardStrategy.FastForwardOnly,
			};

			var result = repo.Merge(tracked, signature, options);
			if (result.Status == MergeStatus.Conflicts)
			{
				return MergeUpstreamResult.Conflicted;
			}

			return diverged ? MergeUpstreamResult.Merged : MergeUpstreamResult.FastForwarded;
		}
		catch (CheckoutConflictException)
		{
			// 取り込みで書き換わるファイルに未コミットの変更が重なっている。チェックアウトは何も書き換えずに失敗するため、リポジトリはそのまま。
			return MergeUpstreamResult.LocalChangesBlocked;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return MergeUpstreamResult.Failed;
		}
	}










	/// <summary>
	/// 指定リポジトリのタグ名をすべて集める。付けようとしている名前が既に使われていないかを、書き込みを試す前に判じるために用いる。表示中のコミットに付いた札だけでは、読み込み済みの範囲の外にあるタグを見落とすため、リポジトリ全体から集める。読み取りに失敗した場合は空。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <returns>リポジトリにあるすべてのタグ名。</returns>
	public IReadOnlyList<string> GetTagNames(string gitPath)
	{
		try
		{
			using var repo = new Repository(gitPath);
			return repo.Tags.Select(tag => tag.FriendlyName).ToArray();
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return [];
		}
	}









	/// <summary>
	/// 指定リポジトリのローカルブランチ名をすべて読む。ブランチを作るダイアログで、既に使われている名前を打ち込ませないために用いる。ブランチ名が衝突するのはローカル同士だけのため、リモート追跡枝は含めない。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <returns>リポジトリにあるすべてのローカルブランチ名。読めなければ空。</returns>
	public IReadOnlyList<string> GetLocalBranchNames(string gitPath)
	{
		try
		{
			using var repo = new Repository(gitPath);
			return repo.Branches.Where(branch => !branch.IsRemote).Select(branch => branch.FriendlyName).ToArray();
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return [];
		}
	}









	/// <summary>
	/// 指定リポジトリで、指定のコミットを指すブランチを作る。参照を一つ書き足すだけで、作ったブランチへの切り替え(チェックアウト)は行わず、HEAD と作業ツリーには手を触れない。同名のブランチが既にあるときは上書きせず、その旨を返す。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="sha">ブランチが指すコミットの完全なハッシュ。</param>
	/// <param name="name">ブランチ名。前後の空白は落として扱う。</param>
	/// <returns>ブランチ作成の結果の区分。成功・同名あり・不正な名前・その他の失敗を区別する。</returns>
	public BranchResult CreateBranch(string gitPath, string sha, string name)
	{
		name = name.Trim();

		// ブランチは refs/heads/ の下のリファレンスとして作られるため、その完全な名前で git のリファレンス名の規則に照らす。空白やコロン等を含む名前はここで弾き、書き込みへ進ませない。
		if (name.Length == 0 || !Reference.IsValidName($"refs/heads/{name}"))
		{
			return BranchResult.InvalidName;
		}

		try
		{
			using var repo = new Repository(gitPath);
			repo.Branches.Add(name, sha);
			return BranchResult.Success;
		}
		catch (NameConflictException)
		{
			return BranchResult.AlreadyExists;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return BranchResult.Failed;
		}
	}









	/// <summary>
	/// 指定リポジトリで、名前を指定したローカルブランチへ切り替える(チェックアウトする)。未コミットの変更が切り替えで書き換わる位置にあるときは、何も書き換えずに退く。上書きを強行する手段は持たず、安全に済む場合に限って HEAD と作業ツリーを切り替える。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="name">切り替え先のローカルブランチ名。</param>
	/// <returns>切り替えの結果の区分。成功・未コミットの変更に阻まれた・対象が無い・その他の失敗を区別する。</returns>
	public CheckoutResult CheckoutBranch(string gitPath, string name)
	{
		try
		{
			using var repo = new Repository(gitPath);

			// リモート追跡枝への切り替えは detached HEAD を生むため対象にしない。ローカルブランチだけを切り替え先と認める。
			if (repo.Branches[name] is not Branch branch || branch.IsRemote)
			{
				return CheckoutResult.NotFound;
			}

			Commands.Checkout(repo, branch);
			return CheckoutResult.Success;
		}
		catch (CheckoutConflictException)
		{
			// 切り替えで書き換わるファイルに未コミットの変更が重なっている。チェックアウトは何も書き換えずに失敗するため、リポジトリはそのまま。
			return CheckoutResult.LocalChangesBlocked;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return CheckoutResult.Failed;
		}
	}









	/// <summary>
	/// 指定リポジトリで、指定のコミットへタグを付ける。注釈を与えたときは注釈付きタグとして貼った人の署名と日時を刻み、与えなかったときはコミットを指すだけの軽量タグにする。同名のタグが既にあるときは上書きせず、その旨を返す。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="sha">タグを付けるコミットの完全なハッシュ。</param>
	/// <param name="name">タグ名。前後の空白は落として扱う。</param>
	/// <param name="message">注釈付きタグの注釈。null のときは軽量タグとして作る。</param>
	/// <returns>タグ作成の結果の区分。成功・同名あり・不正な名前・署名未設定・その他の失敗を区別する。</returns>
	public TagResult CreateTag(string gitPath, string sha, string name, string? message)
	{
		name = name.Trim();

		// タグは refs/tags/ の下のリファレンスとして作られるため、その完全な名前で git のリファレンス名の規則に照らす。空白やコロン等を含む名前はここで弾き、書き込みへ進ませない。
		if (name.Length == 0 || !Reference.IsValidName($"refs/tags/{name}"))
		{
			return TagResult.InvalidName;
		}

		try
		{
			using var repo = new Repository(gitPath);

			if (message is null)
			{
				repo.Tags.Add(name, sha);
				return TagResult.Success;
			}

			// 注釈付きタグは貼った人を記録するため、user.name / user.email が未設定だと署名を作れず貼れない。
			var tagger = repo.Config.BuildSignature(DateTimeOffset.Now);
			if (tagger is null)
			{
				return TagResult.IdentityMissing;
			}

			// UI のテキスト入力は改行を CR で持つことがあるが、git は LF を改行と見なす。コミットメッセージと同じく LF へ揃えてから記録する。
			repo.Tags.Add(name, sha, tagger, message.Replace("\r\n", "\n").Replace('\r', '\n').Trim());
			return TagResult.Success;
		}
		catch (NameConflictException)
		{
			return TagResult.AlreadyExists;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return TagResult.Failed;
		}
	}









	/// <summary>
	/// 指定リポジトリから、名前を指定してタグを削除する。注釈付きか軽量かに関わらず、そのタグのリファレンスを取り除く。タグの指していたコミットには手を触れない。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="name">削除するタグ名。</param>
	/// <returns>タグ削除の結果の区分。成功・対象が無い・その他の失敗を区別する。</returns>
	public TagResult DeleteTag(string gitPath, string name)
	{
		try
		{
			using var repo = new Repository(gitPath);
			repo.Tags.Remove(name);
			return TagResult.Success;
		}
		catch (NotFoundException)
		{
			return TagResult.NotFound;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return TagResult.Failed;
		}
	}









	/// <summary>
	/// 指定リポジトリの直前のコミット(HEAD)のメッセージ全文を返す。amend でメッセージを引き継いで編集させる際の初期値に用いる。末尾の余分な改行は落とす。コミットがまだ無い場合や読み取りに失敗した場合は null。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <returns>HEAD のコミットメッセージの全文。コミットが無い場合や読み取りに失敗した場合は null。</returns>
	public string? GetHeadCommitMessage(string gitPath)
	{
		try
		{
			using var repo = new Repository(gitPath);
			return repo.Head.Tip is Commit head ? head.Message?.TrimEnd() : null;
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return null;
		}
	}




	/// <summary>
	/// 指定リポジトリで、これからのコミットに使われる見込みの身元を返す。Current は git config の user.name / user.email から作る現在の署名の身元で、<see cref="Commit(string, string, bool)"/> と同じ解決を使うため、ここで得た表示が実際のコミットの署名と食い違わない。user.name / user.email が未設定なら null。HeadAuthor は HEAD のコミットの作者で、amend では作者がこのまま保たれるため、amend 時の表示に用いる。コミットがまだ無ければ null。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <returns>現在の署名の身元と、HEAD のコミットの作者。読み取りに失敗した場合はどちらも null。</returns>
	public (CommitIdentity? Current, CommitIdentity? HeadAuthor) GetCommitIdentity(string gitPath)
	{
		try
		{
			using var repo = new Repository(gitPath);

			var signature = repo.Config.BuildSignature(DateTimeOffset.Now);
			var current = signature is null ? null : new CommitIdentity(signature.Name, signature.Email);
			var headAuthor = repo.Head.Tip is Commit head ? new CommitIdentity(head.Author.Name, head.Author.Email) : null;

			return (current, headAuthor);
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return (null, null);
		}
	}




	/// <summary>
	/// コミット差分の 1 変更(<see cref="TreeEntryChanges"/>)を、表示用の <see cref="DiffFileEntry"/> へ写す。変更の種別を対応付け、改名・コピーのときは改名前のパスも持たせる。
	/// </summary>
	/// <param name="change">写し取る 1 件の変更。</param>
	/// <returns>表示用の差分ファイル。</returns>
	private static DiffFileEntry ToDiffFileEntry(TreeEntryChanges change)
	{
		var kind = change.Status switch
		{
			ChangeKind.Added => DiffChangeKind.Added,
			ChangeKind.Deleted => DiffChangeKind.Deleted,
			ChangeKind.Renamed => DiffChangeKind.Renamed,
			ChangeKind.Copied => DiffChangeKind.Copied,
			ChangeKind.TypeChanged => DiffChangeKind.TypeChanged,
			ChangeKind.Conflicted => DiffChangeKind.Conflicted,
			_ => DiffChangeKind.Modified,
		};

		var old = change.Status is ChangeKind.Renamed or ChangeKind.Copied ? change.OldPath : null;
		return new DiffFileEntry(change.Path, kind, old);
	}




	/// <summary>
	/// ファイルの状態フラグから、索引側(ステージ済み)の変更の種別を導く。索引側に変更が無ければ null。
	/// </summary>
	/// <param name="state">対象ファイルの状態フラグ。</param>
	/// <returns>ステージ済みの変更の種別。索引側に変更が無ければ null。</returns>
	private static DiffChangeKind? IndexChangeKind(FileStatus state)
	{
		if (state.HasFlag(FileStatus.NewInIndex))
		{
			return DiffChangeKind.Added;
		}

		if (state.HasFlag(FileStatus.ModifiedInIndex))
		{
			return DiffChangeKind.Modified;
		}

		if (state.HasFlag(FileStatus.DeletedFromIndex))
		{
			return DiffChangeKind.Deleted;
		}

		if (state.HasFlag(FileStatus.RenamedInIndex))
		{
			return DiffChangeKind.Renamed;
		}

		if (state.HasFlag(FileStatus.TypeChangeInIndex))
		{
			return DiffChangeKind.TypeChanged;
		}

		return null;
	}




	/// <summary>
	/// ファイルの状態フラグから、作業ツリー側(未ステージ)の変更の種別を導く。競合は最優先で競合として扱う。作業ツリー側に変更が無ければ null。
	/// </summary>
	/// <param name="state">対象ファイルの状態フラグ。</param>
	/// <returns>未ステージの変更の種別。作業ツリー側に変更が無ければ null。</returns>
	private static DiffChangeKind? WorkdirChangeKind(FileStatus state)
	{
		if (state.HasFlag(FileStatus.Conflicted))
		{
			return DiffChangeKind.Conflicted;
		}

		if (state.HasFlag(FileStatus.NewInWorkdir))
		{
			return DiffChangeKind.Added;
		}

		if (state.HasFlag(FileStatus.ModifiedInWorkdir))
		{
			return DiffChangeKind.Modified;
		}

		if (state.HasFlag(FileStatus.DeletedFromWorkdir))
		{
			return DiffChangeKind.Deleted;
		}

		if (state.HasFlag(FileStatus.RenamedInWorkdir))
		{
			return DiffChangeKind.Renamed;
		}

		if (state.HasFlag(FileStatus.TypeChangeInWorkdir))
		{
			return DiffChangeKind.TypeChanged;
		}

		return null;
	}




	/// <summary>
	/// 2 つの差分ファイルを相対パスの順序で比べる。一覧をパスの昇順で安定して並べるために用いる。
	/// </summary>
	/// <param name="a">比べる差分ファイル。</param>
	/// <param name="b">比べる差分ファイル。</param>
	/// <returns>a が先なら負、b が先なら正、同順なら 0。</returns>
	private static int CompareDiffByPath(DiffFileEntry a, DiffFileEntry b)
	{
		return string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
	}




	/// <summary>
	/// コミットの 1 変更を外部の比較アプリへ渡せる形に整える。左を親コミット側、右を当該コミット側とし、blob をそれぞれ一時ファイルへ書き出す。追加やルートコミットで親側が無いとき、削除で当該コミット側が無いときは、その側を空ファイルにする。両側とも blob が引けない(サブモジュールの変更等)ときは整えられない。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="sha">変更を含むコミットの完全なハッシュ。</param>
	/// <param name="entry">整える対象の変更ファイル。</param>
	/// <returns>比較アプリへ渡す左右の指定。整えられなかったときは null。</returns>
	public DiffToolRequest? PrepareCommitDiff(string gitPath, string sha, DiffFileEntry entry)
	{
		try
		{
			using var repo = new Repository(gitPath);
			if (repo.Lookup<Commit>(sha) is not Commit commit)
			{
				return null;
			}

			var parent = commit.Parents.FirstOrDefault();
			var oldPath = entry.OldPath ?? entry.Path;
			var leftBlob = parent?.Tree[oldPath]?.Target as Blob;
			var rightBlob = commit.Tree[entry.Path]?.Target as Blob;
			if (leftBlob is null && rightBlob is null)
			{
				return null;
			}

			string leftPath;
			string leftLabel;
			if (leftBlob is null)
			{
				leftPath = MaterializeEmpty(oldPath);
				leftLabel = CoreLoc.Format("DiffLabelMissing", oldPath);
			}
			else
			{
				leftPath = MaterializeBlob(leftBlob, oldPath);
				leftLabel = $"{oldPath} ({GitSha.Shorten(parent!.Sha)})";
			}

			string rightPath;
			string rightLabel;
			if (rightBlob is null)
			{
				rightPath = MaterializeEmpty(entry.Path);
				rightLabel = CoreLoc.Format("DiffLabelMissing", entry.Path);
			}
			else
			{
				rightPath = MaterializeBlob(rightBlob, entry.Path);
				rightLabel = $"{entry.Path} ({GitSha.Shorten(commit.Sha)})";
			}

			return new DiffToolRequest(leftPath, leftLabel, LeftReadOnly: true, rightPath, rightLabel, RightReadOnly: true);
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return null;
		}
	}




	/// <summary>
	/// 作業ツリーの 1 変更を外部の比較アプリへ渡せる形に整える。未ステージの変更は索引の内容(左)と作業ツリーの実ファイル(右)、ステージ済みの変更は HEAD の内容(左)と索引の内容(右)を比べる形にする。ファイルとして存在しない側(HEAD や索引の blob)は一時ファイルへ書き出し、追加や削除で存在しない側は空ファイルにする。右が作業ツリーの実ファイルのときだけ、編集できる側として渡す。
	/// </summary>
	/// <param name="gitPath">対象リポジトリの .git ディレクトリのパス。</param>
	/// <param name="entry">整える対象の変更ファイル。未ステージ・ステージ済みのどちらの側かは項目の印に従う。</param>
	/// <returns>比較アプリへ渡す左右の指定。整えられなかったときは null。</returns>
	public DiffToolRequest? PrepareWorkingTreeDiff(string gitPath, DiffFileEntry entry)
	{
		try
		{
			using var repo = new Repository(gitPath);
			var oldPath = entry.OldPath ?? entry.Path;

			if (entry.Side == WorkingTreeSide.Staged)
			{
				var leftBlob = repo.Head.Tip?.Tree[oldPath]?.Target as Blob;
				string leftPath = leftBlob is null ? MaterializeEmpty(oldPath) : MaterializeBlob(leftBlob, oldPath);
				string leftLabel = leftBlob is null ? CoreLoc.Format("DiffLabelMissing", oldPath) : CoreLoc.Format("DiffLabelHead", oldPath);

				var rightBlob = LookupIndexBlob(repo, entry.Path);
				string rightPath = rightBlob is null ? MaterializeEmpty(entry.Path) : MaterializeBlob(rightBlob, entry.Path);
				string rightLabel = rightBlob is null ? CoreLoc.Format("DiffLabelMissing", entry.Path) : CoreLoc.Format("DiffLabelIndex", entry.Path);

				return new DiffToolRequest(leftPath, leftLabel, LeftReadOnly: true, rightPath, rightLabel, RightReadOnly: true);
			}
			else
			{
				var leftBlob = LookupIndexBlob(repo, oldPath);
				string leftPath = leftBlob is null ? MaterializeEmpty(oldPath) : MaterializeBlob(leftBlob, oldPath);
				string leftLabel = leftBlob is null ? CoreLoc.Format("DiffLabelMissing", oldPath) : CoreLoc.Format("DiffLabelIndex", oldPath);

				// 右は作業ツリーの実ファイルをそのまま見せる。比較アプリでの編集がそのまま作業ツリーへの編集になる。削除などで実ファイルが無いときは空ファイルで代える。
				var workingDirectory = repo.Info.WorkingDirectory;
				var workingFile = workingDirectory is null ? null : Path.Combine(workingDirectory, entry.Path.Replace('/', Path.DirectorySeparatorChar));
				if (workingFile is not null && File.Exists(workingFile))
				{
					return new DiffToolRequest(leftPath, leftLabel, LeftReadOnly: true, workingFile, CoreLoc.Format("DiffLabelWorkingTree", entry.Path), RightReadOnly: false);
				}

				return new DiffToolRequest(leftPath, leftLabel, LeftReadOnly: true, MaterializeEmpty(entry.Path), CoreLoc.Format("DiffLabelMissing", entry.Path), RightReadOnly: true);
			}
		}
		catch (Exception ex) when (ex is LibGit2SharpException or IOException or ArgumentException or UnauthorizedAccessException)
		{
			return null;
		}
	}




	/// <summary>
	/// 索引に載っている指定パスの blob を引く。索引に無い(未追跡や競合中)ときは null。
	/// </summary>
	/// <param name="repo">対象リポジトリ。</param>
	/// <param name="path">リポジトリルートからの相対パス。</param>
	/// <returns>索引の blob。無ければ null。</returns>
	private static Blob? LookupIndexBlob(Repository repo, string path)
	{
		var indexEntry = repo.Index[path];
		return indexEntry is null ? null : repo.Lookup<Blob>(indexEntry.Id);
	}




	/// <summary>
	/// blob の内容を一時ファイルへ書き出し、そのフルパスを返す。内容は blob のまま(改行やエンコーディングに手を加えず)書き出す。同じ blob が書き出し済みならそれを使い回す。
	/// </summary>
	/// <param name="blob">書き出す blob。</param>
	/// <param name="relativePath">この blob の元のリポジトリルートからの相対パス。拡張子を保ったファイル名を作るのに用いる。</param>
	/// <returns>一時ファイルのフルパス。</returns>
	private string MaterializeBlob(Blob blob, string relativePath)
	{
		return diffTempStore.Materialize(blob.Sha, FileNameOf(relativePath), stream =>
		{
			using var content = blob.GetContentStream();
			content.CopyTo(stream);
		});
	}




	/// <summary>
	/// 存在しない側の代わりに見せる空の一時ファイルを用意し、そのフルパスを返す。
	/// </summary>
	/// <param name="relativePath">元のリポジトリルートからの相対パス。拡張子を保ったファイル名を作るのに用いる。</param>
	/// <returns>一時ファイルのフルパス。</returns>
	private string MaterializeEmpty(string relativePath)
	{
		return diffTempStore.Materialize(EmptyBlobSha, FileNameOf(relativePath), _ => { });
	}




	/// <summary>
	/// リポジトリルートからの相対パスからファイル名部分を取り出す。git の相対パスの区切りは / で固定のため、それだけを見ればよい。
	/// </summary>
	/// <param name="relativePath">リポジトリルートからの相対パス。</param>
	/// <returns>ファイル名。</returns>
	private static string FileNameOf(string relativePath)
	{
		return relativePath[(relativePath.LastIndexOf('/') + 1)..];
	}
}
