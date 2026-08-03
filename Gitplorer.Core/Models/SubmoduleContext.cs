// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// サブモジュールと、それを抱える親リポジトリとの関係。現在地のリポジトリがサブモジュールであることを、親の名前とともに画面へ示すために用いる。
/// </summary>
/// <param name="ParentName">親リポジトリのフォルダー名。表示用。</param>
/// <param name="ParentRoot">親リポジトリの作業ツリーの根のフルパス。</param>
/// <param name="PathInParent">親リポジトリの根から見たサブモジュールの相対パス。区切りは git の流儀に合わせた "/"。</param>
public sealed record SubmoduleContext(string ParentName, string ParentRoot, string PathInParent);
