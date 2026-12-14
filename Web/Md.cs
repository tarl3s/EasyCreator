using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;

namespace EasyCreator.Web;

/// <summary>The lessons' small Markdown subset (#, ##, ###, - lists, ``` blocks, **bold**, *italic*, `code`) as HTML.
/// Same rules as the desktop renderer (UI/Markdown.cs).</summary>
public static class Md
{
    public static MarkupString Html(string? md)
    {
        var sb = new StringBuilder();
        var lines = (md ?? "").Replace("\r\n", "\n").Split('\n');
        bool inList = false;
        void EndList() { if (inList) { sb.Append("</ul>"); inList = false; } }
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.TrimStart().StartsWith("```"))
            {
                EndList();
                var code = new List<string>();
                for (i++; i < lines.Length && !lines[i].TrimStart().StartsWith("```"); i++) code.Add(lines[i]);
                sb.Append("<pre class=\"md-code\">").Append(WebUtility.HtmlEncode(string.Join("\n", code))).Append("</pre>");
                continue;
            }
            if (string.IsNullOrWhiteSpace(line)) { EndList(); continue; }
            if (line.StartsWith("### ")) { EndList(); sb.Append("<h4>").Append(Inline(line[4..])).Append("</h4>"); }
            else if (line.StartsWith("## ")) { EndList(); sb.Append("<h3>").Append(Inline(line[3..])).Append("</h3>"); }
            else if (line.StartsWith("# ")) { EndList(); sb.Append("<h2>").Append(Inline(line[2..])).Append("</h2>"); }
            else if (Regex.IsMatch(line, @"^\s*[-*] "))
            {
                if (!inList) { sb.Append("<ul>"); inList = true; }
                sb.Append("<li>").Append(Inline(Regex.Replace(line, @"^\s*[-*] ", ""))).Append("</li>");
            }
            else { EndList(); sb.Append("<p>").Append(Inline(line)).Append("</p>"); }
        }
        EndList();
        return new MarkupString(sb.ToString());
    }

    static string Inline(string text)
    {
        var sb = new StringBuilder();
        foreach (var part in Regex.Split(text, @"(\*\*[^*]+\*\*|`[^`]+`|(?<![\w*])\*[^*\s](?:[^*]*[^*\s])?\*(?![\w*]))"))
        {
            if (part.Length == 0) continue;
            if (part.StartsWith("**") && part.EndsWith("**") && part.Length > 4)
                sb.Append("<strong>").Append(WebUtility.HtmlEncode(part[2..^2])).Append("</strong>");
            else if (part.StartsWith('`') && part.EndsWith('`') && part.Length > 2)
                sb.Append("<code>").Append(WebUtility.HtmlEncode(part[1..^1])).Append("</code>");
            else if (part.Length > 2 && part[0] == '*' && part[^1] == '*')
                sb.Append("<em>").Append(WebUtility.HtmlEncode(part[1..^1])).Append("</em>");
            else sb.Append(WebUtility.HtmlEncode(part));
        }
        return sb.ToString();
    }
}
