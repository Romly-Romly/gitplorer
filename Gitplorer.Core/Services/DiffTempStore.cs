// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Diagnostics;
using System.Globalization;

namespace Gitplorer.Core.Services;

/// <summary>
/// 外部の比較アプリへ渡す一時ファイルの置き場を受け持つ。コミットや索引の blob はファイルとして存在しないため、比較アプリに見せる際はここへ書き出す。
/// 比較アプリがいつ閉じられたかは追えない(VS Code のように既存インスタンスへ渡してすぐ戻るアプリもある)ため、書き出したファイルはすぐには消さず、アプリ終了時のベストエフォート削除と、次回起動時の残骸一掃で片付ける。
/// 置き場はプロセスごとの専用フォルダーに分け、フォルダー名を自プロセスの ID にする。掃除の際に「持ち主のプロセスがもう居ないフォルダー」を残骸と見分けられ、同時に複数起動しても互いの置き場を消し合わない。
/// </summary>
public sealed class DiffTempStore
{
	/// <summary>
	/// 一時ファイル名の先頭に付ける、内容の識別子の桁数。同名ファイルの異なる内容を見分けるのに足りればよい。
	/// </summary>
	private const int ContentIdLength = 12;

	/// <summary>
	/// 一時ファイル置き場の根。この配下にプロセスごとのフォルダーを作る。OS は %TEMP% を勝手に掃除してくれないため、この配下は自分で始末する。
	/// </summary>
	private static readonly string Root = Path.Combine(Path.GetTempPath(), "Gitplorer", "diff");

	/// <summary>
	/// このプロセス専用の置き場。
	/// </summary>
	private readonly string sessionRoot = Path.Combine(Root, Environment.ProcessId.ToString(CultureInfo.InvariantCulture));




	/// <summary>
	/// 内容の識別子と元のファイル名から一時ファイルを用意し、そのフルパスを返す。同じ識別子と名前のファイルが既にあれば書き直さずそのまま使い、同じ blob を二度書き出さないキャッシュとして働く。ファイル名を元のまま残すのは、比較アプリが拡張子からシンタックスハイライトの言語を引き当てられるようにするため。書き出したファイルは編集する側ではないため読み取り専用にする。
	/// </summary>
	/// <param name="contentId">内容を見分ける識別子。blob の SHA を渡す。</param>
	/// <param name="fileName">元のファイル名。拡張子を保つために用いる。</param>
	/// <param name="writeContent">ファイルがまだ無いときに内容を書き込む処理。</param>
	/// <returns>一時ファイルのフルパス。</returns>
	public string Materialize(string contentId, string fileName, Action<Stream> writeContent)
	{
		Directory.CreateDirectory(sessionRoot);

		var prefix = contentId.Length > ContentIdLength ? contentId[..ContentIdLength] : contentId;
		var path = Path.Combine(sessionRoot, $"{prefix}_{Sanitize(fileName)}");
		if (!File.Exists(path))
		{
			using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
			{
				writeContent(stream);
			}

			File.SetAttributes(path, FileAttributes.ReadOnly);
		}

		return path;
	}




	/// <summary>
	/// 過去のセッションが消し損ねた一時ファイルを一掃する。起動時に呼ぶ。持ち主のプロセスがまだ生きているフォルダー(別インスタンスの置き場)には触れない。プロセス ID は使い回されるため生きた別アプリと取り違えることもあるが、その場合もそのプロセスが去った後の起動で拾えるため実害はない。
	/// </summary>
	public void SweepStale()
	{
		try
		{
			if (!Directory.Exists(Root))
			{
				return;
			}

			foreach (var directory in Directory.EnumerateDirectories(Root))
			{
				if (string.Equals(directory, sessionRoot, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				if (int.TryParse(Path.GetFileName(directory), NumberStyles.None, CultureInfo.InvariantCulture, out int pid) && IsProcessAlive(pid))
				{
					continue;
				}

				DeleteDirectoryBestEffort(directory);
			}
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			// 掃除は失敗しても実害が無く、次回の起動でやり直せる。
		}
	}




	/// <summary>
	/// このプロセスの置き場をベストエフォートで片付ける。終了時に呼ぶ。比較アプリがまだ開いていて消せないファイルは黙って残し、次回起動時の一掃に任せる。
	/// </summary>
	public void CleanupSession()
	{
		DeleteDirectoryBestEffort(sessionRoot);
	}




	/// <summary>
	/// 指定のプロセス ID のプロセスが生きているかどうかを調べる。
	/// </summary>
	/// <param name="pid">調べるプロセス ID。</param>
	/// <returns>生きていれば true。</returns>
	private static bool IsProcessAlive(int pid)
	{
		try
		{
			using var process = Process.GetProcessById(pid);
			return true;
		}
		catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
		{
			return false;
		}
	}




	/// <summary>
	/// フォルダーとその中のファイルをベストエフォートで削除する。書き出したファイルは読み取り専用のため、属性を外してから消す。消せないファイルは黙って残す。
	/// </summary>
	/// <param name="directory">削除するフォルダーのフルパス。</param>
	private static void DeleteDirectoryBestEffort(string directory)
	{
		try
		{
			if (!Directory.Exists(directory))
			{
				return;
			}

			foreach (var file in Directory.EnumerateFiles(directory))
			{
				try
				{
					File.SetAttributes(file, FileAttributes.Normal);
					File.Delete(file);
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
				{
					// 開いている比較アプリに掴まれているなど、消せないファイルは次回起動時の一掃に任せる。
				}
			}

			Directory.Delete(directory);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			// ファイルが残ったフォルダーは消せないが、次回起動時の一掃で拾える。
		}
	}




	/// <summary>
	/// ファイル名から Windows のファイル名に使えない文字を除く。git 上のファイル名は別の OS で付けられた文字を含みうるため、そのまま使えないときはアンダースコアへ置き換える。
	/// </summary>
	/// <param name="fileName">元のファイル名。</param>
	/// <returns>一時ファイル名として安全なファイル名。</returns>
	private static string Sanitize(string fileName)
	{
		var invalid = Path.GetInvalidFileNameChars();
		if (fileName.IndexOfAny(invalid) < 0)
		{
			return fileName;
		}

		var characters = fileName.ToCharArray();
		for (int i = 0; i < characters.Length; i++)
		{
			if (Array.IndexOf(invalid, characters[i]) >= 0)
			{
				characters[i] = '_';
			}
		}

		return new string(characters);
	}
}
