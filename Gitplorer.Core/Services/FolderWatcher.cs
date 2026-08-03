// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Services;

/// <summary>
/// 現在地フォルダーと、そのフォルダーが属するリポジトリの .git ディレクトリを監視し、ファイルの増減やコミットの変化を検知して通知する。git 操作は .git 配下に多数のイベントを撒くため、連続する変化は一定時間まとめて 1 回の <see cref="Changed"/> に束ねる。監視対象は <see cref="Watch"/> で張り替える。
/// </summary>
public sealed class FolderWatcher : IDisposable
{
	/// <summary>
	/// 変化を検知してから通知を出すまでの待ち時間(ミリ秒)。この間に届いた変化は 1 回の通知にまとめる。
	/// </summary>
	private const int DebounceMilliseconds = 400;

	private readonly object gate = new();
	private readonly System.Threading.Timer debounce;

	private FileSystemWatcher? folderWatcher;
	private FileSystemWatcher? gitWatcher;
	private bool disposed;

	/// <summary>
	/// 監視対象に変化があったときに発生する。デバウンスを経て、UI スレッドとは限らないスレッドプール上で呼ばれる。
	/// </summary>
	public event Action? Changed;

	/// <summary>
	/// デバウンス用のタイマーを、発火しない状態で用意する。実際の起動は <see cref="Schedule"/> で行う。
	/// </summary>
	public FolderWatcher()
	{
		debounce = new System.Threading.Timer(_ => Fire(), null, System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
	}




	/// <summary>
	/// 監視対象を張り替える。既存の監視を止めてから、渡されたフォルダーと .git ディレクトリの監視を新たに始める。いずれも実在しない、または null のときは、その対象の監視を持たない。
	/// </summary>
	/// <param name="folderPath">監視する現在地フォルダー。直下の項目の増減を見るため非再帰で監視する。null なら監視しない。</param>
	/// <param name="gitPath">監視するリポジトリの .git ディレクトリ。HEAD・refs・index などコミットに関わる変化を見るため再帰で監視する。git 管理下でなければ null。</param>
	public void Watch(string? folderPath, string? gitPath)
	{
		lock (gate)
		{
			if (disposed)
			{
				return;
			}

			ResetWatchers();
			folderWatcher = CreateWatcher(folderPath, includeSubdirectories: false);
			gitWatcher = CreateWatcher(gitPath, includeSubdirectories: true);
		}
	}




	/// <summary>
	/// 指定パスを監視する <see cref="FileSystemWatcher"/> を生成して監視を開始する。パスが空、または実在しないときは null を返す。
	/// </summary>
	/// <param name="path">監視するディレクトリのパス。</param>
	/// <param name="includeSubdirectories">配下のサブディレクトリまで監視するなら true。</param>
	/// <returns>監視を開始したウォッチャー。監視できないときは null。</returns>
	private FileSystemWatcher? CreateWatcher(string? path, bool includeSubdirectories)
	{
		if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
		{
			return null;
		}

		var watcher = new FileSystemWatcher(path)
		{
			IncludeSubdirectories = includeSubdirectories,
			NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
		};

		watcher.Created += OnChanged;
		watcher.Deleted += OnChanged;
		watcher.Renamed += OnChanged;
		watcher.Changed += OnChanged;

		// バッファ溢れなどで個々の変化を取りこぼしたときも、まとめて読み直せば整合するため一律に更新契機として扱う。
		watcher.Error += OnError;

		watcher.EnableRaisingEvents = true;
		return watcher;
	}




	/// <summary>
	/// ファイルシステムの変化を受けて、デバウンス後の通知を予約する。
	/// </summary>
	private void OnChanged(object sender, FileSystemEventArgs e)
	{
		Schedule();
	}




	/// <summary>
	/// 監視のエラー(バッファ溢れなど)を受けて、取りこぼしを埋めるための更新を予約する。
	/// </summary>
	private void OnError(object sender, ErrorEventArgs e)
	{
		Schedule();
	}




	/// <summary>
	/// デバウンスのタイマーを起動しなおす。待ち時間の間に次の変化が届けば、通知はさらに先送りされて 1 回にまとまる。
	/// </summary>
	private void Schedule()
	{
		lock (gate)
		{
			if (disposed)
			{
				return;
			}

			debounce.Change(DebounceMilliseconds, System.Threading.Timeout.Infinite);
		}
	}




	/// <summary>
	/// デバウンスを終えて購読者へ変化を通知する。再入時のデッドロックを避けるため、ロックの外でイベントを発火する。
	/// </summary>
	private void Fire()
	{
		Changed?.Invoke();
	}




	/// <summary>
	/// 現在の監視をすべて止めて破棄する。
	/// </summary>
	private void ResetWatchers()
	{
		DisposeWatcher(ref folderWatcher);
		DisposeWatcher(ref gitWatcher);
	}




	/// <summary>
	/// ウォッチャーの発火を止めて破棄し、参照を null にする。
	/// </summary>
	/// <param name="watcher">破棄するウォッチャーへの参照。</param>
	private static void DisposeWatcher(ref FileSystemWatcher? watcher)
	{
		if (watcher is not null)
		{
			watcher.EnableRaisingEvents = false;
			watcher.Dispose();
			watcher = null;
		}
	}




	/// <summary>
	/// 監視を止め、デバウンスのタイマーとウォッチャーを破棄する。
	/// </summary>
	public void Dispose()
	{
		lock (gate)
		{
			if (disposed)
			{
				return;
			}

			disposed = true;
			ResetWatchers();
		}

		debounce.Dispose();
	}
}
