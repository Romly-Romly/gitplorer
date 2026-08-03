// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Romly

namespace Gitplorer.Core.Models;

/// <summary>
/// フォルダーを開く先として選べる外部アプリ。メニューやツールバーはこのカタログを回して「アプリで開く」の項目を組み立てる。この環境に見つからないアプリもカタログには残り、押せない項目として同じ位置に並ぶ。掲げる顔ぶれと並びが環境によって動かないため、操作する側は項目の位置を覚えたまま使える。
/// </summary>
/// <param name="Id">アプリを見分ける識別子。</param>
/// <param name="DisplayName">メニューに掲げる表示名。</param>
/// <param name="IsInstalled">この環境でアプリが見つかったかどうか。見つからなければ項目を押せない状態にする。</param>
/// <param name="IconSource">アプリのアイコンの在り処。文字列の形はガワ側の解釈に委ねる。見つからなければ null。</param>
public sealed record ExternalApp(string Id, string DisplayName, bool IsInstalled, string? IconSource);
