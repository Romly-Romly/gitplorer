// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using Gitplorer.Core.Helpers;
using Gitplorer.Core.Models;

namespace Gitplorer.Core.Services;

/// <summary>
/// ファイルシステムのフォルダー構造を列挙する機能を提供する。
/// ディレクトリツリーのルート(ドライブ)取得と、各フォルダー直下のサブフォルダー取得を担う。
/// </summary>
public sealed class FileSystemService
{
	private readonly IFileTypeNameProvider typeNameProvider;

	/// <summary>
	/// 列挙結果に隠し属性の項目(隠しファイル・隠しフォルダー)を含めるかどうか。既定は false で、隠し属性の項目を除外する。true にすると隠し属性の項目も列挙する。システム属性の項目はこの設定に関わらず常に除外する。フォルダー列挙(<see cref="GetSubDirectories"/>・<see cref="GetEntries"/>)と展開シェブロン判定(<see cref="HasSubDirectories"/>)がいずれもこの設定に従う。
	/// </summary>
	public bool IncludeHidden { get; set; }

	/// <summary>
	/// ファイルシステムの列挙を担うサービスを生成する。
	/// </summary>
	/// <param name="typeNameProvider">項目の種類の表示名を引く仕組み。</param>
	public FileSystemService(IFileTypeNameProvider typeNameProvider)
	{
		this.typeNameProvider = typeNameProvider;
	}




	/// <summary>
	/// ツリーのルートとなる利用可能なドライブの一覧を返す。準備のできていないドライブ(空の光学ドライブや切断中のネットワークドライブ等)は除外する。
	/// </summary>
	/// <returns>ドライブを表す <see cref="DirectoryEntry"/> の一覧。</returns>
	public IReadOnlyList<DirectoryEntry> GetRoots()
	{
		var roots = new List<DirectoryEntry>();
		foreach (var drive in DriveInfo.GetDrives())
		{
			try
			{
				if (!drive.IsReady)
				{
					continue;
				}

				roots.Add(new DirectoryEntry(FormatDriveName(drive.Name, drive.VolumeLabel), drive.RootDirectory.FullName));
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
			}
		}

		return roots;
	}










	/// <summary>
	/// ツリーに表示するドライブの名前を、ドライブレターを先頭に置いた "C: [ラベル]" の書式で返す。ドライブレターを先頭に置くのは、ボリュームラベルの有無や長さに関わらずドライブレターの位置を揃えるため。
	/// </summary>
	/// <param name="driveName">"C:\" のような、区切り記号付きのドライブの名前。</param>
	/// <param name="volumeLabel">ボリュームラベル。ラベルの無いドライブでは空文字列。</param>
	/// <returns>ドライブの表示名。ボリュームラベルが空の場合は "C:" のようにドライブレターのみ。</returns>
	private static string FormatDriveName(string driveName, string volumeLabel)
	{
		var letter = driveName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		if (string.IsNullOrEmpty(volumeLabel))
			return letter;
		else
			return $"{letter} [{volumeLabel}]";
	}










	/// <summary>
	/// 指定フォルダーの直下にあるサブフォルダーを名前順で返す。システム属性のフォルダーと、アクセスできない要素は除外する。隠し属性のフォルダーは <see cref="IncludeHidden"/> が false のときだけ除外する。
	/// </summary>
	/// <param name="path">列挙対象のフォルダーのフルパス。</param>
	/// <returns>サブフォルダーを表す <see cref="DirectoryEntry"/> の一覧。列挙に失敗した場合は空の一覧。</returns>
	public IReadOnlyList<DirectoryEntry> GetSubDirectories(string path)
	{
		var result = new List<DirectoryEntry>();
		try
		{
			foreach (var dir in Directory.EnumerateDirectories(path))
			{
				try
				{
					var info = new DirectoryInfo(dir);
					if (IsExcluded(info.Attributes))
					{
						continue;
					}

					result.Add(new DirectoryEntry(info.Name, info.FullName, (info.Attributes & FileAttributes.Hidden) != 0));
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
				{
				}
			}
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
		}

		result.Sort(static (a, b) => NaturalNameComparer.Compare(a.Name, b.Name));
		return result;
	}










	/// <summary>
	/// 指定フォルダーの直下にあるサブフォルダーとファイルを返す。フォルダーを先に、続いてファイルを、それぞれ名前順で並べる。システム属性の要素と、アクセスできない要素は除外する。隠し属性の要素は <see cref="IncludeHidden"/> が false のときだけ除外する。
	/// </summary>
	/// <param name="path">列挙対象のフォルダーのフルパス。</param>
	/// <returns>直下の項目を表す <see cref="FileSystemEntry"/> の一覧。列挙に失敗した場合は空の一覧。</returns>
	public IReadOnlyList<FileSystemEntry> GetEntries(string path)
	{
		var directories = new List<FileSystemEntry>();
		var files = new List<FileSystemEntry>();
		try
		{
			// EnumerateFileSystemInfos は列挙時に各項目の属性・更新日時・サイズをまとめて取得するため、更新日時とサイズを追加の I/O なしに読み取れる。
			foreach (var info in new DirectoryInfo(path).EnumerateFileSystemInfos())
			{
				try
				{
					if (IsExcluded(info.Attributes))
					{
						continue;
					}

					var isDirectory = (info.Attributes & FileAttributes.Directory) != 0;
					var size = isDirectory ? 0L : ((FileInfo)info).Length;
					var item = new FileSystemEntry(info.Name, info.FullName, isDirectory, info.LastWriteTime, info.CreationTime, info.LastAccessTime, size, typeNameProvider.GetTypeName(info.FullName, isDirectory), (info.Attributes & FileAttributes.Hidden) != 0);
					if (isDirectory)
					{
						directories.Add(item);
					}
					else
					{
						files.Add(item);
					}
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
				{
				}
			}
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
		}

		directories.Sort(static (a, b) => NaturalNameComparer.Compare(a.Name, b.Name));
		files.Sort(static (a, b) => NaturalNameComparer.Compare(a.Name, b.Name));

		var result = new List<FileSystemEntry>(directories.Count + files.Count);
		result.AddRange(directories);
		result.AddRange(files);
		return result;
	}




	/// <summary>
	/// 指定フォルダーのサブフォルダーの中から、名前が検索語に一致する項目を、浅い階層から順に 1 件ずつ返す。指定フォルダーの直下の項目は対象にしない。システム属性の要素と、アクセスできない要素は除外する。隠し属性の要素は <see cref="IncludeHidden"/> が false のときだけ除外し、除外したフォルダーの中へは進まない。シンボリックリンクとジャンクションは項目として返すが、循環を避けるため、その中へは進まない。列挙は遅延して行い、取り消されると途中で列挙を終える。
	/// </summary>
	/// <param name="root">検索の起点のフォルダーのフルパス。</param>
	/// <param name="query">検索語。一致の判定は <see cref="FileNameFilter.Matches"/> に従う。</param>
	/// <param name="cancellationToken">列挙を取り消すためのトークン。</param>
	/// <returns>一致した項目。<see cref="FileSystemEntry.Location"/> には、起点から見た親フォルダーの相対パスが入る。</returns>
	public IEnumerable<FileSystemEntry> EnumerateSubfolderMatches(string root, string query, CancellationToken cancellationToken)
	{
		var pending = new Queue<string>();
		pending.Enqueue(root);
		var matches = new List<FileSystemEntry>();
		var isRoot = true;

		while (pending.Count > 0)
		{
			var folder = pending.Dequeue();
			matches.Clear();

			// yield は catch を持つ try の中に記述できないため、フォルダー 1 つ分の一致を集めてから、try の外で返す。
			try
			{
				var location = isRoot ? string.Empty : Path.GetRelativePath(root, folder);
				foreach (var info in new DirectoryInfo(folder).EnumerateFileSystemInfos())
				{
					if (cancellationToken.IsCancellationRequested)
					{
						break;
					}

					try
					{
						if (IsExcluded(info.Attributes))
						{
							continue;
						}

						var isDirectory = (info.Attributes & FileAttributes.Directory) != 0;
						if (isDirectory && !IsLink(info))
						{
							pending.Enqueue(info.FullName);
						}

						if (isRoot || !FileNameFilter.Matches(info.Name, query))
						{
							continue;
						}

						var size = isDirectory ? 0L : ((FileInfo)info).Length;
						matches.Add(new FileSystemEntry(info.Name, info.FullName, isDirectory, info.LastWriteTime, info.CreationTime, info.LastAccessTime, size, typeNameProvider.GetTypeName(info.FullName, isDirectory), (info.Attributes & FileAttributes.Hidden) != 0) { Location = location });
					}
					catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
					{
					}
				}
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
			}

			isRoot = false;

			if (cancellationToken.IsCancellationRequested)
			{
				yield break;
			}

			foreach (var match in matches)
			{
				yield return match;
			}
		}
	}




	/// <summary>
	/// 項目がシンボリックリンクまたはジャンクションかどうかを判定する。再解析ポイントの属性はクラウドストレージのプレースホルダーにも付くため、属性だけでは判定せず、リンク先を持つかどうかで判定する。
	/// </summary>
	/// <param name="info">判定対象の項目。</param>
	/// <returns>シンボリックリンクまたはジャンクションなら true。</returns>
	private static bool IsLink(FileSystemInfo info)
	{
		if ((info.Attributes & FileAttributes.ReparsePoint) == 0)
			return false;
		else
			return info.LinkTarget is not null;
	}




	/// <summary>
	/// 指定フォルダーの直下に新しいフォルダーを作成する。名前は「新しいフォルダー」を基点に、既存の項目と衝突しないよう連番を付けて一意にする。
	/// </summary>
	/// <param name="parentPath">新しいフォルダーを作成する親フォルダーのフルパス。</param>
	/// <returns>作成したフォルダーを表す <see cref="FileSystemEntry"/>。作成に失敗した場合は null。</returns>
	public FileSystemEntry? CreateDirectory(string parentPath)
	{
		try
		{
			var name = MakeUniqueName(parentPath, CoreLoc.Get("NewFolderName"));
			var fullPath = Path.Combine(parentPath, name);
			Directory.CreateDirectory(fullPath);
			return BuildEntry(fullPath, true);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or PathTooLongException or NotSupportedException)
		{
			return null;
		}
	}




	/// <summary>
	/// 指定した項目を新しい名前へ改名する。同じ親フォルダー内での名前変更のみを扱う。名前が空、区切り記号や無効な文字を含む、または同名の項目が既に存在する場合は改名せず、その理由を結果に区分して返す。ファイルシステム操作が失敗した場合は、OS が報せた詳細メッセージも結果へ添える。
	/// </summary>
	/// <param name="fullPath">改名対象の項目のフルパス。</param>
	/// <param name="newName">新しい名前(パスではなく名前のみ)。</param>
	/// <returns>改名の結果。成功したときは改名後の項目を、失敗したときは理由の区分を持つ。</returns>
	public RenameResult Rename(string fullPath, string newName)
	{
		if (string.IsNullOrWhiteSpace(newName) || newName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
		{
			return new RenameResult(null, RenameFailure.InvalidName, null);
		}

		try
		{
			var parent = Path.GetDirectoryName(fullPath);
			if (string.IsNullOrEmpty(parent))
			{
				return new RenameResult(null, RenameFailure.Error, null);
			}

			var target = Path.Combine(parent, newName);

			// Windows のファイルシステムは名前の大文字小文字を保存しつつ、検索では区別しない。そのため大文字小文字だけを変更する改名では、改名先の存在確認が改名対象それ自身に一致してしまう。これは衝突ではなく正当な改名なので、存在確認を通さず移動へ進める。
			var isCaseOnlyChange = string.Equals(Path.GetFileName(fullPath), newName, StringComparison.OrdinalIgnoreCase);
			if (!isCaseOnlyChange && Path.Exists(target))
			{
				return new RenameResult(null, RenameFailure.AlreadyExists, null);
			}

			var isDirectory = Directory.Exists(fullPath);
			if (isDirectory)
			{
				Directory.Move(fullPath, target);
			}
			else
			{
				File.Move(fullPath, target);
			}

			return new RenameResult(BuildEntry(target, isDirectory), RenameFailure.None, null);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or PathTooLongException or NotSupportedException)
		{
			return new RenameResult(null, RenameFailure.Error, ex.Message);
		}
	}




	/// <summary>
	/// 指定パスの項目を表す <see cref="FileSystemEntry"/> を、ディスク上の情報から組み立てる。更新日時とサイズも取り込む。フォルダーのサイズは 0 とする。
	/// </summary>
	/// <param name="fullPath">項目のフルパス。</param>
	/// <param name="isDirectory">フォルダーなら true、ファイルなら false。</param>
	/// <returns>組み立てた項目。</returns>
	private FileSystemEntry BuildEntry(string fullPath, bool isDirectory)
	{
		if (isDirectory)
		{
			var info = new DirectoryInfo(fullPath);
			return new FileSystemEntry(info.Name, info.FullName, true, info.LastWriteTime, info.CreationTime, info.LastAccessTime, 0L, typeNameProvider.GetTypeName(info.FullName, true), (info.Attributes & FileAttributes.Hidden) != 0);
		}

		var file = new FileInfo(fullPath);
		return new FileSystemEntry(file.Name, file.FullName, false, file.LastWriteTime, file.CreationTime, file.LastAccessTime, file.Length, typeNameProvider.GetTypeName(file.FullName, false), (file.Attributes & FileAttributes.Hidden) != 0);
	}




	/// <summary>
	/// 指定フォルダーの直下で、基点となる名前を出発点に既存の項目と衝突しない一意な名前を作成する。基点そのものが空いていればそのまま返し、埋まっていれば「基点 (2)」「基点 (3)」のように連番を付けて空きを探す。
	/// </summary>
	/// <param name="parentPath">名前の一意性を判定する親フォルダーのフルパス。</param>
	/// <param name="baseName">出発点となる名前。</param>
	/// <returns>親フォルダー内で衝突しない名前。</returns>
	private static string MakeUniqueName(string parentPath, string baseName)
	{
		if (!Path.Exists(Path.Combine(parentPath, baseName)))
		{
			return baseName;
		}

		for (int number = 2; ; number++)
		{
			var candidate = $"{baseName} ({number})";
			if (!Path.Exists(Path.Combine(parentPath, candidate)))
			{
				return candidate;
			}
		}
	}




	/// <summary>
	/// 指定フォルダーに表示対象のサブフォルダーが 1 つでも存在するかを返す。ツリーで展開用のシェブロンを出すかどうかの判定に用いる。
	/// </summary>
	/// <param name="path">判定対象のフォルダーのフルパス。</param>
	/// <returns>表示対象のサブフォルダー(システム属性を除き、<see cref="IncludeHidden"/> が false のときは隠し属性も除いたもの)が存在すれば true。</returns>
	public bool HasSubDirectories(string path)
	{
		try
		{
			foreach (var dir in Directory.EnumerateDirectories(path))
			{
				try
				{
					if (IsExcluded(new DirectoryInfo(dir).Attributes))
					{
						continue;
					}

					return true;
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
				{
				}
			}
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
		}

		return false;
	}




	/// <summary>
	/// 属性から、その項目を列挙結果から除外すべきかを判定する。システム属性の項目は常に除外し、隠し属性の項目は <see cref="IncludeHidden"/> が false のときだけ除外する。
	/// </summary>
	/// <param name="attributes">判定対象の項目の属性。</param>
	/// <returns>列挙結果から除外すべきなら true。</returns>
	private bool IsExcluded(FileAttributes attributes)
	{
		if ((attributes & FileAttributes.System) != 0)
		{
			return true;
		}

		return !IncludeHidden && (attributes & FileAttributes.Hidden) != 0;
	}
}
