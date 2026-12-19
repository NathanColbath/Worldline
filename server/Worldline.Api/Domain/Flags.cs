using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Worldline.Api.Domain;

/// <summary>
/// Flags as small SVGs (viewBox 0 0 30 20). Well-known nations get simplified versions of their real flags;
/// every other nation, and every new nation or regime, gets a procedurally generated one. The AI can later
/// replace a generated flag with its own design (see FlagDesigner), which is sanitised here.
/// </summary>
public static partial class Flags
{
    private const string R = "#c8102e", W = "#ffffff", B = "#0b3d91", G = "#00843d", Y = "#ffcd00", K = "#111111", O = "#ff8200", S = "#4b9cd3";

    private static string Svg(string body) => $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 30 20\">{body}</svg>";
    private static string Rect(double x, double y, double w, double h, string c) =>
        $"<rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(w)}\" height=\"{F(h)}\" fill=\"{c}\"/>";
    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    private static string HStripes(params string[] c) => string.Concat(c.Select((col, i) => Rect(0, 20.0 * i / c.Length, 30, 20.0 / c.Length + 0.05, col)));
    private static string VStripes(params string[] c) => string.Concat(c.Select((col, i) => Rect(30.0 * i / c.Length, 0, 30.0 / c.Length + 0.05, 20, col)));
    private static string Disc(double cx, double cy, double r, string c) => $"<circle cx=\"{F(cx)}\" cy=\"{F(cy)}\" r=\"{F(r)}\" fill=\"{c}\"/>";
    private static string Star(double cx, double cy, double r, string c)
    {
        var pts = new StringBuilder();
        for (var i = 0; i < 10; i++)
        {
            var rr = i % 2 == 0 ? r : r * 0.4;
            var a = Math.PI / 5 * i - Math.PI / 2;
            pts.Append(F(cx + Math.Cos(a) * rr)).Append(',').Append(F(cy + Math.Sin(a) * rr)).Append(' ');
        }
        return $"<polygon points=\"{pts.ToString().Trim()}\" fill=\"{c}\"/>";
    }
    private static string NordicCross(string field, string cross, string? inner = null) =>
        Rect(0, 0, 30, 20, field) + Rect(8, 0, 4, 20, cross) + Rect(0, 8, 30, 4, cross) +
        (inner != null ? Rect(9, 0, 2, 20, inner) + Rect(0, 9, 30, 2, inner) : "");
    private static string Crescent(double cx, double cy, double r, string c, string bg) =>
        Disc(cx, cy, r, c) + Disc(cx + r * 0.3, cy, r * 0.8, bg);

    /// <summary>Simplified real flags for well-known nations.</summary>
    private static readonly Dictionary<string, string> Real = new()
    {
        ["FRA"] = Svg(VStripes("#002395", W, "#ed2939")), ["ITA"] = Svg(VStripes("#009246", W, "#ce2b37")),
        ["IRL"] = Svg(VStripes("#169b62", W, O)), ["BEL"] = Svg(VStripes(K, "#fdda24", "#ef3340")),
        ["ROU"] = Svg(VStripes("#002b7f", "#fcd116", "#ce1126")), ["MLI"] = Svg(VStripes("#14b53a", "#fcd116", "#ce1126")),
        ["NGA"] = Svg(VStripes("#008751", W, "#008751")), ["TCD"] = Svg(VStripes("#002664", "#fecb00", "#c60c30")),
        ["CIV"] = Svg(VStripes(O, W, "#009e60")), ["GIN"] = Svg(VStripes("#ce1126", "#fcd116", "#009460")),
        ["DEU"] = Svg(HStripes(K, "#dd0000", "#ffce00")), ["RUS"] = Svg(HStripes(W, "#0039a6", "#d52b1e")),
        ["NLD"] = Svg(HStripes("#ae1c28", W, "#21468b")), ["AUT"] = Svg(HStripes("#ed2939", W, "#ed2939")),
        ["HUN"] = Svg(HStripes("#cd2a3e", W, "#436f4d")), ["BGR"] = Svg(HStripes(W, "#00966e", "#d62612")),
        ["EST"] = Svg(HStripes("#0072ce", K, W)), ["LTU"] = Svg(HStripes("#fdb913", "#006a44", "#c1272d")),
        ["LVA"] = Svg(HStripes("#9e3039", "#9e3039", W, "#9e3039", "#9e3039")), ["UKR"] = Svg(HStripes("#0057b7", "#ffd700")),
        ["POL"] = Svg(HStripes(W, "#dc143c")), ["IDN"] = Svg(HStripes("#ce1126", W)), ["MCO"] = Svg(HStripes("#ce1126", W)),
        ["YEM"] = Svg(HStripes("#ce1126", W, K)), ["SLE"] = Svg(HStripes("#1eb53a", W, "#0072c6")), ["GAB"] = Svg(HStripes("#009e60", "#fcd116", "#3a75c4")),
        ["COL"] = Svg(Rect(0, 0, 30, 10, "#fcd116") + Rect(0, 10, 30, 5, "#003893") + Rect(0, 15, 30, 5, "#ce1126")),
        ["ARM"] = Svg(HStripes("#d90012", "#0033a0", "#f2a800")), ["SYR"] = Svg(HStripes("#ce1126", W, K) + Star(11, 10, 1.6, "#007a3d") + Star(19, 10, 1.6, "#007a3d")),
        ["EGY"] = Svg(HStripes("#ce1126", W, K) + Disc(15, 10, 1.8, "#c09300")), ["IRQ"] = Svg(HStripes("#ce1126", W, K)),
        ["IND"] = Svg(HStripes("#ff9933", W, "#138808") + $"<circle cx=\"15\" cy=\"10\" r=\"2.6\" fill=\"none\" stroke=\"#000080\" stroke-width=\"0.6\"/>"),
        ["IRN"] = Svg(HStripes("#239f40", W, "#da0000") + Disc(15, 10, 1.6, "#da0000")),
        ["JPN"] = Svg(Rect(0, 0, 30, 20, W) + Disc(15, 10, 6, "#bc002d")), ["BGD"] = Svg(Rect(0, 0, 30, 20, "#006a4e") + Disc(13.5, 10, 6, "#f42a41")),
        ["KOR"] = Svg(Rect(0, 0, 30, 20, W) + $"<path d=\"M10,10 a5,5 0 0,1 10,0 Z\" fill=\"#cd2e3a\"/><path d=\"M10,10 a5,5 0 0,0 10,0 Z\" fill=\"#0047a0\"/>"),
        ["CHN"] = Svg(Rect(0, 0, 30, 20, "#de2910") + Star(5, 5, 3, "#ffde00") + Star(10, 2, 1, "#ffde00") + Star(12, 4, 1, "#ffde00") + Star(12, 7, 1, "#ffde00") + Star(10, 9, 1, "#ffde00")),
        ["VNM"] = Svg(Rect(0, 0, 30, 20, "#da251d") + Star(15, 10, 6, "#ffff00")),
        ["TUR"] = Svg(Rect(0, 0, 30, 20, "#e30a17") + Crescent(11, 10, 5, W, "#e30a17") + Star(16.5, 10, 2.2, W)),
        ["TUN"] = Svg(Rect(0, 0, 30, 20, "#e70013") + Disc(15, 10, 5, W) + Crescent(15, 10, 3.6, "#e70013", W)),
        ["PAK"] = Svg(Rect(0, 0, 30, 20, "#01411c") + Rect(0, 0, 7.5, 20, W) + Crescent(18.5, 10, 5.5, W, "#01411c") + Star(21.5, 8, 1.8, W)),
        ["DZA"] = Svg(VStripes("#006233", W) + Crescent(15, 10, 5, "#d21034", W) + Star(17, 10, 1.8, "#d21034")),
        ["SAU"] = Svg(Rect(0, 0, 30, 20, "#006c35") + Rect(8, 13, 14, 1, W)),
        ["ISR"] = Svg(Rect(0, 0, 30, 20, W) + Rect(0, 2, 30, 3, "#0038b8") + Rect(0, 15, 30, 3, "#0038b8") +
            "<polygon points=\"15,6 18.5,12 11.5,12\" fill=\"none\" stroke=\"#0038b8\" stroke-width=\"0.8\"/><polygon points=\"15,14 18.5,8 11.5,8\" fill=\"none\" stroke=\"#0038b8\" stroke-width=\"0.8\"/>"),
        ["USA"] = Svg(string.Concat(Enumerable.Range(0, 13).Select(i => Rect(0, 20.0 * i / 13, 30, 20.0 / 13 + 0.05, i % 2 == 0 ? "#b22234" : W))) + Rect(0, 0, 12, 10.77, "#3c3b6e") +
            string.Concat(Enumerable.Range(0, 20).Select(i => Disc(1.2 + (i % 5) * 2.4, 1.2 + (i / 5) * 2.6, 0.45, W)))),
        ["GBR"] = Svg(Rect(0, 0, 30, 20, "#012169") + "<path d=\"M0,0 L30,20 M30,0 L0,20\" stroke=\"#fff\" stroke-width=\"4\"/><path d=\"M0,0 L30,20 M30,0 L0,20\" stroke=\"#c8102e\" stroke-width=\"1.6\"/>" +
            Rect(12, 0, 6, 20, W) + Rect(0, 7, 30, 6, W) + Rect(13, 0, 4, 20, "#c8102e") + Rect(0, 8, 30, 4, "#c8102e")),
        ["CAN"] = Svg(Rect(0, 0, 30, 20, W) + Rect(0, 0, 7.5, 20, "#d52b1e") + Rect(22.5, 0, 7.5, 20, "#d52b1e") +
            "<polygon points=\"15,4 16.2,7 18.5,6.2 17.6,10 19.5,9.6 15.6,13.2 15.6,16 14.4,16 14.4,13.2 10.5,9.6 12.4,10 11.5,6.2 13.8,7\" fill=\"#d52b1e\"/>"),
        ["AUS"] = Svg(Rect(0, 0, 30, 20, "#012169") + Star(7, 15, 2.4, W) + Star(22, 5, 1.2, W) + Star(25, 9, 1.2, W) + Star(19, 10, 1.2, W) + Star(22, 16, 1.2, W)),
        ["BRA"] = Svg(Rect(0, 0, 30, 20, "#009c3b") + "<polygon points=\"15,2.5 27,10 15,17.5 3,10\" fill=\"#ffdf00\"/>" + Disc(15, 10, 4.2, "#002776")),
        ["ARG"] = Svg(HStripes("#74acdf", W, "#74acdf") + Disc(15, 10, 1.8, "#f6b40e")),
        ["MEX"] = Svg(VStripes("#006847", W, "#ce1126") + Disc(15, 10, 2, "#8c5a2b")),
        ["ESP"] = Svg(Rect(0, 0, 30, 5, "#aa151b") + Rect(0, 5, 30, 10, "#f1bf00") + Rect(0, 15, 30, 5, "#aa151b")),
        ["PRT"] = Svg(Rect(0, 0, 12, 20, "#006600") + Rect(12, 0, 18, 20, "#ff0000") + Disc(12, 10, 3.2, "#ffcc00")),
        ["GRC"] = Svg(string.Concat(Enumerable.Range(0, 9).Select(i => Rect(0, 20.0 * i / 9, 30, 20.0 / 9 + 0.05, i % 2 == 0 ? "#0d5eaf" : W))) + Rect(0, 0, 11.1, 11.1, "#0d5eaf") + Rect(4.4, 0, 2.2, 11.1, W) + Rect(0, 4.4, 11.1, 2.2, W)),
        ["CHE"] = Svg(Rect(0, 0, 30, 20, "#da291c") + Rect(13, 4, 4, 12, W) + Rect(9, 8, 12, 4, W)),
        ["SWE"] = Svg(NordicCross("#006aa7", "#fecc00")), ["FIN"] = Svg(NordicCross(W, "#002f6c")),
        ["DNK"] = Svg(NordicCross("#c8102e", W)), ["NOR"] = Svg(NordicCross("#ba0c2f", W, "#00205b")), ["ISL"] = Svg(NordicCross("#02529c", W, "#dc1e35")),
        ["CZE"] = Svg(HStripes(W, "#d7141a") + "<polygon points=\"0,0 15,10 0,20\" fill=\"#11457e\"/>"),
        ["PHL"] = Svg(HStripes("#0038a8", "#ce1126") + "<polygon points=\"0,0 17,10 0,20\" fill=\"#fff\"/>" + Disc(5.5, 10, 2, "#fcd116")),
        ["CUB"] = Svg(string.Concat(Enumerable.Range(0, 5).Select(i => Rect(0, 4.0 * i, 30, 4.05, i % 2 == 0 ? "#002a8f" : W))) + "<polygon points=\"0,0 17,10 0,20\" fill=\"#cf142b\"/>" + Star(5.5, 10, 2.6, W)),
        ["ZAF"] = Svg(HStripes("#e03c31", "#e03c31", "#001489", "#001489") + "<path d=\"M0,0 L12,10 L0,20\" fill=\"none\" stroke=\"#007749\" stroke-width=\"6\"/><polygon points=\"0,3 8,10 0,17\" fill=\"#000\"/>"),
        ["KEN"] = Svg(HStripes(K, "#bb0000", "#006600") + Rect(0, 6.3, 30, 0.8, W) + Rect(0, 12.9, 30, 0.8, W)),
        ["ETH"] = Svg(HStripes("#078930", "#fcdd09", "#da121a") + Disc(15, 10, 3.5, "#0f47af") + Star(15, 10, 2.6, "#fcdd09")),
        ["PRK"] = Svg(Rect(0, 0, 30, 20, "#024fa2") + Rect(0, 3, 30, 14, W) + Rect(0, 4, 30, 12, "#ed1c27") + Disc(9.5, 10, 4, W) + Star(9.5, 10, 3.6, "#ed1c27")),
        ["TWN"] = Svg(Rect(0, 0, 30, 20, "#fe0000") + Rect(0, 0, 15, 10, "#000095") + Disc(7.5, 5, 2.6, W)),
        ["SRB"] = Svg(HStripes("#c6363c", "#0c4076", W)), ["HRV"] = Svg(HStripes("#ff0000", W, "#171796")), ["SVN"] = Svg(HStripes(W, "#0000ff", "#ff0000")),
        ["SVK"] = Svg(HStripes(W, "#0b4ea2", "#ee1c25")), ["BLR"] = Svg(Rect(0, 0, 30, 13.3, "#c8313e") + Rect(0, 13.3, 30, 6.7, "#4aa657")),
        ["KAZ"] = Svg(Rect(0, 0, 30, 20, "#00afca") + Disc(15, 9, 4, "#fec50c")), ["THA"] = Svg(HStripes("#a51931", W, "#2d2a4a", "#2d2a4a", W, "#a51931")),
        ["MYS"] = Svg(string.Concat(Enumerable.Range(0, 14).Select(i => Rect(0, 20.0 * i / 14, 30, 20.0 / 14 + 0.05, i % 2 == 0 ? "#cc0001" : W))) + Rect(0, 0, 15, 11.4, "#010066") + Crescent(6, 5.7, 3.6, "#fc0", "#010066") + Star(10.5, 5.7, 1.8, "#fc0")),
        ["NZL"] = Svg(Rect(0, 0, 30, 20, "#012169") + Star(22, 5, 1.2, "#c8102e") + Star(25, 9, 1.2, "#c8102e") + Star(19, 10, 1.2, "#c8102e") + Star(22, 16, 1.2, "#c8102e")),
    };

    private static readonly string[] Palette = [R, W, B, G, Y, K, O, S, "#7a1f3d", "#1f6f5c", "#d4a017", "#5b2a86"];

    /// <summary>A deterministic generated flag; variant changes the design (e.g. after a regime change).</summary>
    public static string Generated(string code, string government, int variant)
    {
        var seed = HashCode.Combine(code, variant, 4211);
        var rng = new Random(seed);
        string Pick(params string[] exclude) { while (true) { var c = Palette[rng.Next(Palette.Length)]; if (!exclude.Contains(c)) return c; } }
        var a = Pick(); var b = Pick(a); var c = Pick(a, b);
        var red = government.Contains("socialist", StringComparison.OrdinalIgnoreCase) || government.Contains("communist", StringComparison.OrdinalIgnoreCase);
        if (red) { a = R; b = Y; }
        var islamic = government.Contains("Islamic", StringComparison.OrdinalIgnoreCase);
        if (islamic) a = G;
        var emblem = rng.Next(5);
        string Emblem(double x, double y, double r, string col, string bg) => emblem switch
        {
            0 => Star(x, y, r, col), 1 => Disc(x, y, r * 0.8, col), 2 => Crescent(x, y, r * 0.8, col, bg),
            3 => Star(x - r * 0.6, y, r * 0.55, col) + Star(x + r * 0.6, y, r * 0.55, col), _ => "",
        };
        var layout = red ? 6 : rng.Next(9);
        var body = layout switch
        {
            0 => VStripes(a, b, c),
            1 => HStripes(a, b, c) + Emblem(15, 10, 2.6, a == W ? K : W, b),
            2 => HStripes(a, b),
            3 => NordicCross(a, b, rng.Next(2) == 0 ? c : null),
            4 => HStripes(b, c) + $"<polygon points=\"0,0 13,10 0,20\" fill=\"{a}\"/>" + Emblem(4.5, 10, 2.2, W == a ? K : W, a),
            5 => Rect(0, 0, 30, 20, a) + $"<polygon points=\"0,20 30,0 30,20\" fill=\"{b}\"/>" + Emblem(7, 6, 2.6, c, a),
            6 => Rect(0, 0, 30, 20, a) + Emblem(7, 6, 3.4, b, a) + (emblem == 4 ? Star(7, 6, 3.4, b) : ""),
            7 => HStripes(a, b, a) + Rect(0, 0, 12, 10, c) + Emblem(6, 5, 2.4, W == c ? K : W, c),
            _ => Rect(0, 0, 30, 20, a) + Disc(15, 10, 5.5, b) + Emblem(15, 10, 3.6, c, b),
        };
        return Svg(body);
    }

    /// <summary>The starting flag for a nation.</summary>
    public static string Initial(Nation n) => Real.TryGetValue(n.Code, out var svg) ? svg : Generated(n.Code, n.Government, 0);

    /// <summary>Accept only plain shape SVGs (no scripts, links, styles, text or external references).</summary>
    public static string? Sanitize(string raw)
    {
        var m = SvgRx().Match(raw);
        if (!m.Success) return null;
        var svg = m.Value;
        if (svg.Length > 12000) return null;
        if (ForbiddenRx().IsMatch(svg)) return null;
        foreach (Match tag in TagRx().Matches(svg))
            if (!Allowed.Contains(tag.Groups[1].Value.ToLowerInvariant())) return null;
        if (!svg.Contains("viewBox", StringComparison.Ordinal)) svg = svg.Replace("<svg", "<svg viewBox=\"0 0 30 20\"");
        if (!svg.Contains("xmlns=", StringComparison.Ordinal)) svg = svg.Replace("<svg", "<svg xmlns=\"http://www.w3.org/2000/svg\"");
        return svg;
    }

    private static readonly HashSet<string> Allowed = ["svg", "rect", "circle", "ellipse", "polygon", "polyline", "path", "g", "line", "defs", "lineargradient", "radialgradient", "stop"];
    [GeneratedRegex(@"<svg[\s\S]*?</svg>", RegexOptions.IgnoreCase)] private static partial Regex SvgRx();
    [GeneratedRegex(@"<\s*/?\s*([a-zA-Z]+)")] private static partial Regex TagRx();
    [GeneratedRegex(@"(script|on[a-z]+\s*=|href|javascript:|<\s*style|url\s*\(|<\s*image|<\s*text|<\s*foreignObject|@import)", RegexOptions.IgnoreCase)] private static partial Regex ForbiddenRx();

    /// <summary>Broad regime family, used to notice real regime changes.</summary>
    public static string RegimeFamily(string government)
    {
        var g = government.ToLowerInvariant();
        if (g.Contains("junta") || g.Contains("military")) return "military";
        if (g.Contains("islamic") || g.Contains("theocra")) return "theocracy";
        if (g.Contains("socialist") || g.Contains("communist") || g.Contains("one-party")) return "one-party";
        if (g.Contains("absolute monarchy") || g.Contains("emirate")) return "absolute";
        if (g.Contains("authoritarian") || g.Contains("totalitarian") || g.Contains("dictator")) return "authoritarian";
        if (g.Contains("provisional") || g.Contains("transitional") || g.Contains("divided")) return "provisional";
        return "constitutional";
    }
}
