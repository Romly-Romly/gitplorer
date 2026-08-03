// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Gitplorer.Core.Services;

namespace Gitplorer.Core.ViewModels;

/// <summary>
/// ディレクトリツリー上の 1 つのフォルダー(またはドライブ)を表すノード。子フォルダーは初回展開時にまとめて読み込む遅延読み込み方式をとる。
/// </summary>
public partial class DirectoryNodeViewModel : ObservableObject
{
	private readonly FileSystemService? fileSystem;
	private bool childrenLoaded;

	/// <summary>
	/// ツリーに表示する名前。
	/// </summary>
	public string Name { get; }

	/// <summary>
	/// フォルダーのフルパス。
	/// </summary>
	public string FullPath { get; }

	/// <summary>
	/// 展開用のシェブロンを出すためだけに置かれた仮ノードかどうか。実体の子を読み込む前の状態でのみ true になる。
	/// </summary>
	public bool IsPlaceholder { get; }

	/// <summary>
	/// このフォルダーに隠し属性が付いているかどうか。隠しフォルダーの表示を有効にしているときにのみツリーへ現れ、true のノードはツリーで半透明にして隠しであることを示す。
	/// </summary>
	public bool IsHidden { get; }

	/// <summary>
	/// 子フォルダーのノード。展開可能な場合は初期状態でプレースホルダーを 1 つ持ち、初回展開時に実体へ置き換わる。
	/// </summary>
	public ObservableCollection<DirectoryNodeViewModel> Children { get; } = new();

	/// <summary>
	/// このノードが展開されているかどうか。
	/// </summary>
	[ObservableProperty]
	public partial bool IsExpanded { get; set; }

	/// <summary>
	/// フォルダーを表すノードを生成する。
	/// </summary>
	/// <param name="fileSystem">子フォルダーの読み込みに用いるサービス。</param>
	/// <param name="name">表示名。</param>
	/// <param name="fullPath">フォルダーのフルパス。</param>
	/// <param name="hasChildren">展開可能なサブフォルダーを持つかどうか。true のときプレースホルダーを 1 つ追加する。</param>
	/// <param name="isHidden">このフォルダーに隠し属性が付いているなら true。</param>
	public DirectoryNodeViewModel(FileSystemService fileSystem, string name, string fullPath, bool hasChildren, bool isHidden)
	{
		this.fileSystem = fileSystem;
		Name = name;
		FullPath = fullPath;
		IsHidden = isHidden;
		if (hasChildren)
		{
			Children.Add(new DirectoryNodeViewModel());
		}
	}










	/// <summary>
	/// 展開用シェブロンを表示するためのプレースホルダーノードを生成する。
	/// </summary>
	private DirectoryNodeViewModel()
	{
		Name = string.Empty;
		FullPath = string.Empty;
		IsPlaceholder = true;
	}










	/// <summary>
	/// 子フォルダーを実体として読み込む。初回呼び出し時のみ列挙を行い、プレースホルダーを実際のサブフォルダーで置き換える。2 回目以降は何もしない。
	/// </summary>
	public void LoadChildren()
	{
		if (childrenLoaded || fileSystem is null)
		{
			return;
		}

		childrenLoaded = true;
		Children.Clear();
		foreach (var entry in fileSystem.GetSubDirectories(FullPath))
		{
			Children.Add(new DirectoryNodeViewModel(fileSystem, entry.Name, entry.FullPath, fileSystem.HasSubDirectories(entry.FullPath), entry.IsHidden));
		}
	}




	/// <summary>
	/// 子フォルダーを現在のフィルター設定で並べ直し、隠しフォルダーの表示切り替えを反映する。既に子を読み込み済みのノードは、加わったフォルダーを名前順の位置へ差し込み、外れたフォルダーを取り除き、残ったフォルダーへは再帰して配下も同じ規則で整える。ノードの実体を使い回すため展開状態は保たれる。まだ子を読み込んでいないノードは、展開シェブロン用のプレースホルダーの有無だけを設定に合わせ、実体の読み込みは次の展開に委ねる。
	/// </summary>
	public void ReloadChildren()
	{
		if (fileSystem is null)
		{
			return;
		}

		if (!childrenLoaded)
		{
			RefreshPlaceholder();
			return;
		}

		var desired = fileSystem.GetSubDirectories(FullPath);

		var desiredPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var entry in desired)
		{
			desiredPaths.Add(entry.FullPath);
		}

		// 現在の設定で列挙されなくなったフォルダー(隠し表示を切ったことで除外されたもの等)を取り除く。
		for (int i = Children.Count - 1; i >= 0; i--)
		{
			if (!desiredPaths.Contains(Children[i].FullPath))
			{
				Children.RemoveAt(i);
			}
		}

		// 残ったフォルダーはパスで引けるようにし、配下も同じ規則で読み直す。
		var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var child in Children)
		{
			existing.Add(child.FullPath);
			child.ReloadChildren();
		}

		// 目的の一覧に沿って走査し、新しく現れたフォルダーだけを名前順の正しい位置へ差し込む。残ったフォルダーは名前順を保っているため、目的の並びでの添字がそのまま挿入位置になる。
		for (int i = 0; i < desired.Count; i++)
		{
			var entry = desired[i];
			if (!existing.Contains(entry.FullPath))
			{
				Children.Insert(i, new DirectoryNodeViewModel(fileSystem, entry.Name, entry.FullPath, fileSystem.HasSubDirectories(entry.FullPath), entry.IsHidden));
			}
		}
	}




	/// <summary>
	/// まだ子を読み込んでいないノードについて、展開シェブロン用のプレースホルダーの有無を現在のフィルター設定に合わせる。表示対象のサブフォルダーが生じたのに葉のままなら、プレースホルダーを 1 つ置いて展開できるようにする。逆に表示対象のサブフォルダーが無くなったのにプレースホルダーが残っていれば、外して葉に戻す。
	/// </summary>
	private void RefreshPlaceholder()
	{
		if (fileSystem is null)
		{
			return;
		}

		var hasChildren = fileSystem.HasSubDirectories(FullPath);
		var hasPlaceholder = Children.Count == 1 && Children[0].IsPlaceholder;

		if (hasChildren && Children.Count == 0)
		{
			Children.Add(new DirectoryNodeViewModel());
		}
		else if (!hasChildren && hasPlaceholder)
		{
			Children.Clear();
		}
	}
}
