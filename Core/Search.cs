using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace LaunchBoard.Core;

/// <summary>
/// Normalises Arabic and Latin text so a search survives hamza, taa marbuta, alef variants,
/// diacritics, tatweel, Arabic-Indic digits and case. This is the part CLaunch does not do.
/// </summary>
public static class ArabicText
{
    public static string Normalize(string? input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (ch >= '\u064B' && ch <= '\u065F') continue;   // tashkeel
            if (ch == '\u0670' || ch == '\u0640') continue;   // superscript alef, tatweel
            if (ch >= '\u06D6' && ch <= '\u06ED') continue;   // quranic marks
            if (ch >= '\u0610' && ch <= '\u061A') continue;
            var c = ch switch
            {
                '\u0623' or '\u0625' or '\u0622' or '\u0671' or '\u0672' or '\u0673' => '\u0627',
                '\u0649' => '\u064A',
                '\u0629' => '\u0647',
                '\u0624' => '\u0648',
                '\u0626' => '\u064A',
                '\u06A9' => '\u0643',
                '\u06CC' => '\u064A',
                _ => ch
            };
            if (c >= '\u0660' && c <= '\u0669') c = (char)('0' + (c - '\u0660'));
            else if (c >= '\u06F0' && c <= '\u06F9') c = (char)('0' + (c - '\u06F0'));
            if (char.IsWhiteSpace(c)) { sb.Append(' '); continue; }
            sb.Append(char.ToLowerInvariant(c));
        }
        var collapsed = new StringBuilder(sb.Length);
        var lastSpace = false;
        foreach (var c in sb.ToString())
        {
            if (c == ' ') { if (!lastSpace) collapsed.Append(c); lastSpace = true; }
            else { collapsed.Append(c); lastSpace = false; }
        }
        return collapsed.ToString().Trim();
    }

    public static string[] Tokens(string? input) =>
        Normalize(input).Split(' ', StringSplitOptions.RemoveEmptyEntries);
}

public sealed record SearchHit(LauncherItem Item, string PageId, string PageName, string Path, int Score);

public static class SearchEngine
{
    /// <summary>Longest-prefix weighted match of one token inside one field. -1 means no match.</summary>
    public static int MatchToken(string token, string field)
    {
        if (token.Length == 0 || field.Length == 0) return -1;
        if (field == token) return 140;
        var words = field.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var best = -1;
        foreach (var w in words)
        {
            if (w == token) { best = Math.Max(best, 130); continue; }
            if (w.StartsWith(token, StringComparison.Ordinal)) { best = Math.Max(best, 110 - Math.Min(10, w.Length - token.Length)); continue; }
        }
        var idx = field.IndexOf(token, StringComparison.Ordinal);
        if (idx >= 0) best = Math.Max(best, 80 - Math.Min(20, idx));
        if (best < 0)
        {
            foreach (var w in words)
            {
                var s = Subsequence(token, w, 0);
                if (s > 0) best = Math.Max(best, s);
            }
        }
        if (best < 0) best = Subsequence(token, field, -10);
        return best;
    }

    /// <summary>Subsequence match with a gap penalty; 0 when the token is not a subsequence.</summary>
    private static int Subsequence(string token, string field, int penalty)
    {
        int i = 0, gaps = 0, lastHit = -2;
        for (var j = 0; j < field.Length && i < token.Length; j++)
        {
            if (field[j] != token[i]) continue;
            if (lastHit >= 0 && j - lastHit > 1) gaps += j - lastHit - 1;
            lastHit = j;
            i++;
        }
        if (i < token.Length) return 0;
        var score = 50 + penalty - gaps * 3;
        if (lastHit == token.Length - 1) score += 10; // contiguous from the start of the word
        return Math.Max(1, score);
    }

    public static int Score(string query, string name, string alias, int useCount)
    {
        var tokens = ArabicText.Tokens(query);
        if (tokens.Length == 0) return 0;
        var n = ArabicText.Normalize(name);
        var a = ArabicText.Normalize(alias);
        var total = 0;
        foreach (var t in tokens)
        {
            var best = Math.Max(MatchToken(t, n), MatchToken(t, a) - 5);
            if (best <= 0) return -1;
            total += best;
        }
        if (n.StartsWith(ArabicText.Normalize(query), StringComparison.Ordinal)) total += 40;
        total += Math.Min(useCount, 20);
        return total;
    }

    private static bool _tips = true;

    public static List<SearchHit> Search(Store store, string query, int limit = 60)
    {
        var hits = new List<SearchHit>();
        if (string.IsNullOrWhiteSpace(query)) return hits;
        _tips = store.Settings.SearchTooltips;
        foreach (var page in store.Pages)
        {
            Collect(hits, page, page.Items, query, new List<string>());
        }
        return hits
            .OrderByDescending(h => h.Score)
            .ThenByDescending(h => h.Item.UseCount)
            .ThenBy(h => h.Item.Name, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToList();
    }

    private static void Collect(List<SearchHit> hits, Page page, List<LauncherItem> items, string query, List<string> trail)
    {
        foreach (var item in items)
        {
            if (item.IsEmpty) continue;
            var extra = item.Alias + (_tips ? " " + item.Tooltip : "");
            var score = Score(query, item.Name, extra, item.UseCount);
            if (score > 0)
            {
                var path = trail.Count == 0 ? page.Name : page.Name + " \u203A " + string.Join(" \u203A ", trail);
                hits.Add(new SearchHit(item, page.Id, page.Name, path, score));
            }
            if (item.Children.Count > 0)
            {
                trail.Add(item.Name);
                Collect(hits, page, item.Children, query, trail);
                trail.RemoveAt(trail.Count - 1);
            }
        }
    }
}
