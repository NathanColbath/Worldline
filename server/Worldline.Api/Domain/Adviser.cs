using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Worldline.Api.Domain;

/// <summary>The conversation with the player's chief adviser, shown in the Advisor tab.</summary>
public sealed class AdviserChat
{
    public List<AdviserLine> Lines { get; set; } = [];
    public int NextOrderId { get; set; } = 1;
}

public sealed class AdviserLine
{
    /// <summary>player | adviser</summary>
    public string Role { get; set; } = "";
    public string Text { get; set; } = "";
    public string Date { get; set; } = "";
    public int Turn { get; set; }
    public List<ChartSpec> Charts { get; set; } = [];
    public List<AdviserOrder> Orders { get; set; } = [];
}

public sealed class AdviserOrder
{
    public string Id { get; set; } = "";
    public string Summary { get; set; } = "";
    public WorldAction Action { get; set; } = new();
    /// <summary>offered | done | cancelled | failed</summary>
    public string Status { get; set; } = "offered";
    public string Result { get; set; } = "";
}

/// <summary>A chart built from real game data. Kind: line | bar | hbar | pie.</summary>
public sealed class ChartSpec
{
    public string Kind { get; set; } = "line";
    public string Title { get; set; } = "";
    public string Unit { get; set; } = "";
    public List<string> Labels { get; set; } = [];
    public List<ChartSeries> Series { get; set; } = [];
    public string Note { get; set; } = "";
}

public sealed class ChartSeries
{
    public string Name { get; set; } = "";
    public List<double> Values { get; set; } = [];
}

public static class Adviser
{
    public static readonly HashSet<string> OrderTypes =
    [
        .. Staff.OrderTypes, "create_institution", "change_institution", "direct_institution", "dissolve_institution", "set_tax", "set_spending", "set_tariff", "export_ban", "stockpile", "enact_policy", "repeal_policy", "research", "research_spending",
        "join_bloc", "leave_bloc", "propose_resolution", "build_network", "counter_intel", "spy_op", "grant_autonomy", "crackdown", "queue",
    ];

    /// <summary>Charts the adviser can draw, each from real game data.</summary>
    public static readonly (string Id, string Help)[] ChartKinds =
    [
        ("gdp", "Our GDP month by month."), ("treasury_debt", "Treasury and debt over time."), ("stability", "Stability over time."),
        ("growth", "Annual growth rate over time."), ("trade_history", "Our exports and imports over time."), ("military_history", "Troops and warships over time."),
        ("approval", "Government approval over time."), ("prices", "World prices of every good over time."),
        ("goods", "What we make versus use, by good."), ("budget", "This month's budget: income and spending lines."), ("spending_split", "Where the money goes (pie)."),
        ("partners", "Our biggest export and import partners."), ("parliament", "Seats in parliament by party (pie)."),
        ("compare_gdp", "GDP of chosen nations."), ("compare_troops", "Army size of chosen nations."), ("compare_navy", "Warships of chosen nations."),
        ("compare_air", "Air power of chosen nations."), ("compare_stability", "Stability of chosen nations."), ("compare_research", "Technologies of chosen nations."),
        ("relations", "How the world's major powers view us."), ("fronts", "Our troops versus the enemy's on each front."), ("sea_power", "Naval power in each sea."),
        ("army_mix", "Our army by unit type (pie)."), ("top_economies", "The world's largest economies."), ("terror", "Strength of militant groups."),
    ];

    // ---------------- knowledge ----------------

    public static string Context(GameState g)
    {
        var me = g.Nations[g.PlayerNation];
        var b = me.LastBudget;
        var sb = new StringBuilder();
        string M(double v) => Era.Money(g.Era, v);
        sb.AppendLine($"Date: {g.DateLabel}, turn {g.Turn}. Difficulty {g.Difficulty}.");
        sb.AppendLine($"## {me.Name} ({me.Government}, leader {me.Leader})");
        sb.AppendLine($"GDP {M(me.Gdp)} a year, growth {me.AnnualGrowth:0.0}%, population {me.Population:0.#}M, stability {me.Stability:0}, war support {me.WarSupport:0}.");
        sb.AppendLine($"Treasury {M(me.Treasury)}, debt {M(me.Debt)} ({me.Debt / Math.Max(1, me.Gdp) * 100:0}% of GDP). Tax {me.TaxRate:P0}, civil spending {me.CivilSpending:P0}.");
        sb.AppendLine($"Monthly budget: revenue {M(b.Revenue)}, trade income {M(b.Trade)}, civil {M(-b.Civil)}, military {M(-b.Military)}, interest {M(-b.Interest)}, policies {M(-b.Policies)}, research extra {M(-b.Research)}, investment {M(-b.Investment)}, balance {M(b.Net)}.");
        var t = me.Trade;
        sb.AppendLine($"Trade: exports {M(t.ExportValue)}/mo, imports {M(t.ImportValue)}/mo, tariff {t.Tariff:P0}. Shortages: {string.Join(", ", t.Goods.Where(x => x.Value.Fulfilment < 0.95).Select(x => $"{x.Key} {x.Value.Fulfilment:P0}").DefaultIfEmpty("none"))}.");
        sb.AppendLine($"Policies: {string.Join(", ", me.Policies.DefaultIfEmpty("none"))}. Research: {me.Research.Done.Count} techs, working on {(me.Research.Current == "" ? "nothing" : me.Research.Current)}, budget {me.Research.Spending:P1}.");
        if (me.Politics.Parties.Count > 0)
            sb.AppendLine($"Politics: approval {me.Politics.Approval:0}%, government {string.Join("+", me.Politics.Parties.Where(p => p.InGovernment).Select(p => $"{p.Name} {p.Seats:0}%"))}, election in {me.Politics.NextElection - g.Turn} months.");
        sb.AppendLine($"Bloc: {Assembly.BlocOf(g, me.Code)?.Name ?? "none"}. Projects under way: {g.Projects.Count(p => p.Nation == me.Code)}.");
        var wars = g.Wars.Where(w => w.Attackers.Contains(me.Code) || w.Defenders.Contains(me.Code)).Select(w => $"{w.Name} (score {(w.Attackers.Contains(me.Code) ? w.WarScore : -w.WarScore):0})");
        sb.AppendLine($"Wars: {string.Join("; ", wars.DefaultIfEmpty("none"))}.");
        var friends = g.Nations.Values.Where(n => n.Alive && n.Code != me.Code).OrderByDescending(n => g.Opinion(me.Code, n.Code)).Take(4).Select(n => $"{n.Name} {g.Opinion(me.Code, n.Code)}");
        var foes = g.Nations.Values.Where(n => n.Alive && n.Code != me.Code).OrderBy(n => g.Opinion(me.Code, n.Code)).Take(4).Select(n => $"{n.Name} {g.Opinion(me.Code, n.Code)}");
        sb.AppendLine($"Best relations: {string.Join(", ", friends)}. Worst: {string.Join(", ", foes)}.");
        var pending = g.Choices.FirstOrDefault(c => !c.Resolved);
        if (pending != null) sb.AppendLine($"Decision waiting: {pending.Title}: {pending.Text}");
        var last = g.History.LastOrDefault();
        if (last != null) sb.AppendLine($"Last month ({last.Date}): {last.Headline}. Events: {string.Join("; ", last.Events.Take(8).Select(e => e.Title))}.");
        sb.AppendLine();
        sb.AppendLine("## Staff picture");
        foreach (var br in HighCommand.Brief(g).Take(10)) sb.AppendLine($"- [{br.Area}/{br.Level}] {br.Title}: {br.Text}");
        return sb.ToString();
    }

    /// <summary>Short explanations of the game's systems, for "how does X work" questions.</summary>
    public static readonly (string[] Keys, string Text)[] Rules =
    [
        (["trade", "export", "import", "tariff", "price"], "Seven goods are made province by province and traded on one world market. Prices rise with scarcity and blocked shipping. Exporters earn levies; shortages hit stability (food), growth (energy, tech, metals) and supply (arms). You control tariffs, export bans and strategic reserves in the Trade tab."),
        (["chokepoint", "strait", "hormuz", "suez", "malacca"], "Trade sails through sea basins linked by nine chokepoints. A strait closes to you if its owner is at war with you, sanctions you or closes it outright; ships then detour or stop."),
        (["supply", "attrition", "depot", "encircl"], "Armies draw supply from home, the capital and depots, through friendly land and ports. Each province crossed thins it, more in mountains and jungle. Short supply means losses and weaker attacks; encircled armies may surrender. Build depots near the front."),
        (["navy", "fleet", "ship", "blockade", "sea control"], "Fleets sit in nine seas. The stronger side controls a sea: it can blockade enemy trade, stop landings and cut sea supply. Missions: patrol, blockade, raid (submarines), escort. Design ships in the Navy section."),
        (["air", "squadron", "airbase", "strike", "bomb"], "Squadrons fly from airbases. Fighters on air superiority or patrol win the air war, which gives your troops up to +20%. Strike and support squadrons hit provinces within their combat radius; rebase them to reach targets."),
        (["nuclear", "warhead", "deterr"], "Nuclear powers deter attacks. You can raise the alert, threaten, or strike; any nuclear-armed enemy or ally retaliates against your largest cities."),
        (["institution", "council", "guild", "assembly", "tribunal", "secret court", "board"], "Institutions are bodies you found in the People tab: councils, guilds, courts, assemblies, boards. Each has seats split into loyal, independent and opposed members, powers that act every month (planning, tax collection, oversight, propaganda, tribunals and more), written rules, a budget, influence and public trust. Two powers bind you: policy veto (new policies need its vote, or a costly decree) and war consent (no war without its vote). You can instruct one in writing, pack it with loyalists, purge opponents, suspend or dissolve it, each at a cost in trust and approval."),
        (["policy", "policies", "decree", "parliament"], "Policies change the economy, army and society, and cost upkeep. In a democracy a policy needs 50% of parliament; you can force it by decree, which costs approval and stability."),
        (["election", "approval", "party", "parties"], "Approval follows stability, growth, shortages and war support. Every four years an election swaps the government if approval is low; the new majority repeals policies it hates."),
        (["research", "tech", "technology"], "Research points come from GDP and the research budget. Technologies boost output, strike power, energy use and more, and unlock ship modules."),
        (["spy", "intel", "espionage", "network", "sabotage"], "Build spy networks in a country, then run operations: steal technology, sabotage, incite unrest, interfere in politics, smear. Failures can expose your agents."),
        (["terror", "militant", "counter"], "Militant groups grow where states are weak and when foreign governments fund them. Invest in counter-terrorism to foil plots, and raid or strike their bases."),
        (["assembly", "resolution", "un", "veto", "bloc", "eu"], "The World Assembly sits every three months. Resolutions pass on a majority; the five permanent members can veto sanctions, ceasefires and arms embargoes. Trade blocs ease trade among members."),
        (["construction", "factory", "build", "mine", "farm"], "Construction takes months: factories, chip fabs, mines, energy fields, farms, infrastructure, forts, depots, shipyards and airbases. Pick a province and use the Province tab."),
        (["talk", "summit", "envoy", "deal"], "Talks lets you speak with leaders and officers. Treaties they agree appear as cards you sign. Summits bring several nations to one table."),
        (["high command", "delegate", "autopilot", "posture"], "Hand the army, navy or air force to high command and pick a posture; your chiefs then plan each month and log what they do."),
        (["jump", "intervene", "month", "turn"], "Play one to twelve months at a time or until something happens; Intervene stops after the current month. Decisions pause the clock."),
    ];

    // ---------------- charts ----------------

    private static readonly string[] MonthAbbr = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
    private static string Short(string date)
    {
        var parts = date.Split(' ');
        if (parts.Length != 2) return date;
        var i = Array.FindIndex(CultureInfo.InvariantCulture.DateTimeFormat.MonthNames, m => m == parts[0]);
        return (i >= 0 ? MonthAbbr[i] : parts[0][..Math.Min(3, parts[0].Length)]) + " " + parts[1][^2..];
    }

    public static ChartSpec? Build(GameState g, string kind, IReadOnlyList<string> nationKeys)
    {
        var me = g.Nations[g.PlayerNation];
        var s = g.Series;
        var labels = s.Select(x => Short(x.Date)).ToList();
        ChartSpec Line(string title, string unit, params (string Name, IEnumerable<double> V)[] series) =>
            new() { Kind = "line", Title = title, Unit = unit, Labels = labels, Series = series.Select(x => new ChartSeries { Name = x.Name, Values = x.V.Select(v => Math.Round(v, 2)).ToList() }).ToList(), Note = s.Count < 2 ? "Play a few months for a trend." : "" };
        List<Nation> Chosen()
        {
            var list = nationKeys.Select(k => g.FindNation(k)).Where(n => n != null && n.Alive).Select(n => n!).ToList();
            if (!list.Any(n => n.Code == me.Code)) list.Insert(0, me);
            if (list.Count < 3)
                list.AddRange(g.Nations.Values.Where(n => n.Alive && !list.Contains(n)).OrderByDescending(n => g.AtWar(me.Code, n.Code) ? 1e9 : Diplomacy.IsNeighbour(g, me.Code, n.Code) ? n.Gdp * 10 : n.Gdp).Take(5 - list.Count));
            return list.Take(8).ToList();
        }
        ChartSpec Compare(string title, string unit, Func<Nation, double> f)
        {
            var list = Chosen();
            return new() { Kind = "bar", Title = title, Unit = unit, Labels = list.Select(n => n.Name).ToList(), Series = [new() { Name = title, Values = list.Select(n => Math.Round(f(n), 1)).ToList() }] };
        }
        switch (kind)
        {
            case "gdp": return Line($"{me.Name} {(g.IsMedieval() ? "wealth" : "GDP")}", Unit(g) + " a year", ("GDP", s.Select(x => x.Gdp)));
            case "treasury_debt": return Line("Treasury and debt", Unit(g), ("Treasury", s.Select(x => x.Treasury)), ("Debt", s.Select(x => x.Debt)));
            case "stability": return Line("Stability", "0-100", ("Stability", s.Select(x => x.Stability)));
            case "growth": return Line("Annual growth", "%", ("Growth", s.Select(x => x.Growth)));
            case "trade_history": return Line("Exports and imports", Unit(g) + " a month", ("Exports", s.Select(x => x.Exports)), ("Imports", s.Select(x => x.Imports)));
            case "military_history": return Line("Army size", "thousand troops", ("Troops", s.Select(x => x.Troops)));
            case "approval":
            {
                var h = me.Politics.ApprovalHistory;
                return new() { Kind = "line", Title = "Government approval", Unit = "%", Labels = h.Select((_, i) => $"-{h.Count - 1 - i}m").ToList(), Series = [new() { Name = "Approval", Values = h.ToList() }] };
            }
            case "prices":
            {
                var m = g.Market;
                if (m == null) return null;
                var n = m.Goods.Values.Max(x => x.History.Count);
                var hist = g.History.TakeLast(n).Select(r => Short(r.Date)).ToList();
                while (hist.Count < n) hist.Insert(0, "");
                return new() { Kind = "line", Title = "World prices (1 = start)", Unit = "index", Labels = hist,
                    Series = m.Goods.Select(kv => new ChartSeries { Name = Trade.NameOf(g.Era, kv.Key), Values = kv.Value.History.Select(v => Math.Round(v, 3)).ToList() }).ToList() };
            }
            case "goods":
            {
                var goods = me.Trade.Goods;
                return new() { Kind = "hbar", Title = "What we make and use", Unit = Unit(g) + " a month", Labels = goods.Keys.Select(k => Trade.NameOf(g.Era, k)).ToList(),
                    Series = [new() { Name = "Made", Values = goods.Values.Select(v => Math.Round(v.Prod, 2)).ToList() }, new() { Name = "Used", Values = goods.Values.Select(v => Math.Round(v.Cons, 2)).ToList() }] };
            }
            case "budget":
            {
                var b = me.LastBudget;
                var items = new (string, double)[] { ("Taxes", b.Revenue), ("Trade", b.Trade), ("Civil", -b.Civil), ("Military", -b.Military), ("Interest", -b.Interest), ("Policies", -b.Policies), ("Research", -b.Research), ("Investment", -b.Investment), ("Balance", b.Net) };
                return new() { Kind = "hbar", Title = "Monthly budget", Unit = Unit(g), Labels = items.Select(i => i.Item1).ToList(), Series = [new() { Name = "Amount", Values = items.Select(i => Math.Round(i.Item2, 2)).ToList() }] };
            }
            case "spending_split":
            {
                var b = me.LastBudget;
                var items = new (string, double)[] { ("Civil", b.Civil), ("Military", b.Military), ("Interest", b.Interest), ("Policies", b.Policies), ("Research", Math.Max(0, b.Research)), ("Investment", b.Investment) }.Where(i => i.Item2 > 0.001).ToList();
                return new() { Kind = "pie", Title = "Where the money goes", Unit = Unit(g) + " a month", Labels = items.Select(i => i.Item1).ToList(), Series = [new() { Name = "Spending", Values = items.Select(i => Math.Round(i.Item2, 2)).ToList() }] };
            }
            case "partners":
            {
                var ex = me.Trade.TopExports.Take(5).ToList(); var im = me.Trade.TopImports.Take(5).ToList();
                var names = ex.Select(p => p.Nation).Concat(im.Select(p => p.Nation)).Distinct().Take(8).ToList();
                return new() { Kind = "hbar", Title = "Trade partners", Unit = Unit(g) + " a month", Labels = names.Select(c => g.Nations[c].Name).ToList(),
                    Series = [new() { Name = "Exports to", Values = names.Select(c => Math.Round(ex.FirstOrDefault(p => p.Nation == c)?.Value ?? 0, 2)).ToList() },
                              new() { Name = "Imports from", Values = names.Select(c => Math.Round(im.FirstOrDefault(p => p.Nation == c)?.Value ?? 0, 2)).ToList() }] };
            }
            case "parliament":
            {
                var ps = me.Politics.Parties;
                if (ps.Count == 0) return null;
                return new() { Kind = "pie", Title = "Seats in parliament", Unit = "% of seats", Labels = ps.Select(p => p.Name + (p.InGovernment ? " (gov)" : "")).ToList(), Series = [new() { Name = "Seats", Values = ps.Select(p => p.Seats).ToList() }] };
            }
            case "compare_gdp": return Compare("GDP", Unit(g) + " a year", n => n.Gdp);
            case "compare_troops": return Compare("Army", "thousand troops", n => g.ArmyStrength(n.Code));
            case "compare_navy": return Compare("Warships", "ships", n => g.Fleets.Where(f => f.Owner == n.Code).Sum(f => f.Groups.Sum(x => x.Count)));
            case "compare_air": return Compare("Air power", "index", n => AirUnits.AirPower(g, n));
            case "compare_stability": return Compare("Stability", "0-100", n => n.Stability);
            case "compare_research": return Compare("Technologies", "researched", n => n.Research.Done.Count);
            case "relations":
            {
                var big = g.Nations.Values.Where(n => n.Alive && n.Code != me.Code).OrderByDescending(n => n.Gdp).Take(10).OrderByDescending(n => g.Opinion(me.Code, n.Code)).ToList();
                return new() { Kind = "hbar", Title = "How the major powers view us", Unit = "opinion -100..100", Labels = big.Select(n => n.Name).ToList(), Series = [new() { Name = "Opinion", Values = big.Select(n => (double)g.Opinion(me.Code, n.Code)).ToList() }] };
            }
            case "fronts":
            {
                var enemies = g.Enemies(me.Code).Select(e => g.Nations[e]).ToList();
                if (enemies.Count == 0) return null;
                return new() { Kind = "bar", Title = "Troops on each front", Unit = "thousand troops", Labels = enemies.Select(e => e.Name).ToList(),
                    Series = [new() { Name = "Ours", Values = enemies.Select(e => Math.Round(g.Armies.Where(a => a.Owner == me.Code && Near(g, a.Province, e.Code)).Sum(a => a.Strength), 0)).ToList() },
                              new() { Name = "Theirs", Values = enemies.Select(e => Math.Round(g.Armies.Where(a => a.Owner == e.Code && Near(g, a.Province, me.Code)).Sum(a => a.Strength), 0)).ToList() }] };
            }
            case "sea_power":
            {
                var zones = Navy.Zones;
                var rivals = g.Fleets.GroupBy(f => f.Owner).Select(x => (x.Key, P: x.Sum(f => Navy.FleetPower(g, f).Control))).Where(x => x.Key != me.Code).OrderByDescending(x => x.P).Take(2).Select(x => x.Key).ToList();
                var who = new[] { me.Code }.Concat(rivals).ToList();
                return new() { Kind = "bar", Title = "Naval power by sea", Unit = "power", Labels = zones.Select(z => z.Name).ToList(),
                    Series = who.Select(c => new ChartSeries { Name = g.Nations[c].Name, Values = zones.Select(z => Math.Round(g.Fleets.Where(f => f.Owner == c && f.Zone == z.Id).Sum(f => Navy.FleetPower(g, f).Control), 0)).ToList() }).ToList() };
            }
            case "army_mix":
            {
                var mix = new Dictionary<string, double>();
                foreach (var a in g.Armies.Where(a => a.Owner == me.Code))
                    foreach (var f in a.Formations) mix[f.Type] = mix.GetValueOrDefault(f.Type) + f.Share * a.Strength;
                if (mix.Count == 0) return null;
                return new() { Kind = "pie", Title = "Our army by unit type", Unit = "thousand troops", Labels = mix.Keys.ToList(), Series = [new() { Name = "Troops", Values = mix.Values.Select(v => Math.Round(v, 0)).ToList() }] };
            }
            case "top_economies":
            {
                var top = g.Nations.Values.Where(n => n.Alive).OrderByDescending(n => n.Gdp).Take(10).ToList();
                if (!top.Contains(me)) top[^1] = me;
                return new() { Kind = "hbar", Title = "Largest economies", Unit = Unit(g) + " a year", Labels = top.Select(n => n.Name).ToList(), Series = [new() { Name = "GDP", Values = top.Select(n => Math.Round(n.Gdp, 0)).ToList() }] };
            }
            case "terror":
            {
                var gs = g.TerrorGroups.Where(t => !t.Destroyed).OrderByDescending(t => t.Strength).Take(10).ToList();
                if (gs.Count == 0) return null;
                return new() { Kind = "hbar", Title = "Militant groups", Unit = "strength 0-100", Labels = gs.Select(t => t.Name).ToList(), Series = [new() { Name = "Strength", Values = gs.Select(t => t.Strength).ToList() }] };
            }
        }
        return null;
    }

    private static bool Near(GameState g, string provinceId, string nation) =>
        g.Provinces.TryGetValue(provinceId, out var p) && (p.Controller == nation || p.Neighbors.Any(id => g.Provinces.TryGetValue(id, out var q) && q.Controller == nation));

    // ---------------- offline voice ----------------

    private static string SpendingLine(Nation me)
    {
        var b = me.LastBudget;
        var items = new (string, double)[] { ("civil spending", b.Civil), ("the military", b.Military), ("interest", b.Interest), ("policies", b.Policies), ("research", Math.Max(0, b.Research)), ("investment", b.Investment) };
        var total = items.Sum(i => i.Item2);
        var top = items.OrderByDescending(i => i.Item2).First();
        return $"We spend {Era.Money(me.Era, total)} a month; {top.Item1} takes the largest share ({top.Item2 / Math.Max(0.001, total):P0}).";
    }

    /// <summary>
    /// Reads an adviser reply from a model. Tolerant: charts may be names or objects, stray fields are ignored, and if
    /// the JSON is broken the reply text is still pulled out. Returns null if there is no JSON at all.
    /// </summary>
    public static Answer? ParseAi(string text)
    {
        var json = text.Trim();
        var start = json.IndexOf('{'); var end = json.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        json = json[start..(end + 1)];
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            var charts = new List<(string, List<string>)>();
            foreach (var c in Arr(root, "charts"))
            {
                if (c.ValueKind == JsonValueKind.String) charts.Add((c.GetString() ?? "", []));
                else if (c.ValueKind == JsonValueKind.Object)
                {
                    var ns = new List<string>();
                    if (c.TryGetProperty("nations", out var nv))
                    {
                        if (nv.ValueKind == JsonValueKind.Array) ns = nv.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString() ?? "").ToList();
                        else if (nv.ValueKind == JsonValueKind.String) ns = (nv.GetString() ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                    }
                    charts.Add((Str(c, "kind"), ns));
                }
            }
            var orders = new List<(WorldAction, string)>();
            foreach (var o in Arr(root, "orders"))
            {
                if (o.ValueKind != JsonValueKind.Object) continue;
                orders.Add((new WorldAction { Type = Str(o, "type"), Army = Str(o, "army"), Province = Str(o, "province"), Target = Str(o, "target"), Text = Str(o, "text"), Amount = Num(o, "amount") }, Str(o, "summary")));
            }
            return new Answer(Str(root, "reply"), charts, orders);
        }
        catch (JsonException)
        {
            // Broken JSON: rescue the reply text.
            var m = Regex.Match(json, "\"reply\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Singleline);
            if (!m.Success) return null;
            try { return new Answer(JsonSerializer.Deserialize<string>("\"" + m.Groups[1].Value + "\"") ?? "", [], []); }
            catch (JsonException) { return new Answer(m.Groups[1].Value.Replace("\\n", "\n"), [], []); }
        }
    }

    public static string Str(JsonElement e, string k) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? v.ValueKind switch
        {
            JsonValueKind.String => v.GetString() ?? "",
            JsonValueKind.Number => v.GetRawText(),
            _ => "",
        } : "";

    public static double Num(JsonElement e, string k) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v)
            ? v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d
            : v.ValueKind == JsonValueKind.String && double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d2) ? d2 : 0
            : 0;

    public static IEnumerable<JsonElement> Arr(JsonElement e, string k) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().ToList() : [];

    /// <summary>Fixes adviser messages saved as raw JSON by an earlier version: text, charts and orders are restored.</summary>
    public static bool Repair(GameState g)
    {
        var changed = false;
        foreach (var l in g.Adviser.Lines.Where(l => l.Role == "adviser" && l.Text.TrimStart().StartsWith('{') && l.Text.Contains("\"reply\"")))
        {
            var a = ParseAi(l.Text);
            if (a == null) continue;
            l.Text = a.Text;
            foreach (var (kind, nations) in a.Charts.Take(3))
                if (Build(g, kind, nations) is { } chart) l.Charts.Add(chart);
            changed = true;
        }
        return changed;
    }

    public sealed record Answer(string Text, List<(string Kind, List<string> Nations)> Charts, List<(WorldAction Order, string Summary)> Orders);

    public static Answer Offline(GameState g, string message, Random rng)
    {
        var m = message.ToLowerInvariant();
        var me = g.Nations[g.PlayerNation];
        bool Has(params string[] w) => w.Any(m.Contains);
        var nations = g.Nations.Values.Where(n => n.Alive && n.Name.Length > 3 && m.Contains(n.Name.ToLowerInvariant())).Select(n => n.Code).ToList();
        var charts = new List<(string, List<string>)>();
        var wantsChart = Has("chart", "graph", "plot", "show", "visual", "compare", "trend", "over time", "breakdown", "pie", "moving", "history", "where the money");

        if (wantsChart || Has("compare"))
        {
            string? kind =
                Has("price") ? "prices" :
                Has("parliament", "seats") ? "parliament" :
                Has("approval") ? "approval" :
                Has("partner") ? "partners" :
                Has("make", "produce", "production", "use", "consum", "goods") ? "goods" :
                Has("where the money", "spending split", "pie") || Has("spend") && Has("pie", "split", "where") ? "spending_split" :
                Has("budget") ? "budget" :
                Has("export", "import", "trade") ? "trade_history" :
                Has("front") ? "fronts" :
                Has("sea", "naval power") ? "sea_power" :
                Has("army mix", "unit type", "composition") ? "army_mix" :
                Has("relation", "opinion", "view us") ? "relations" :
                Has("largest econom", "top econom", "biggest econom") ? "top_economies" :
                Has("terror", "militant") ? "terror" :
                Has("debt", "treasury") ? "treasury_debt" :
                Has("growth") ? "growth" :
                Has("stability") && (nations.Count > 0 || Has("compare")) ? "compare_stability" :
                Has("stability") ? "stability" :
                Has("navy", "ships", "warship", "fleet") ? "compare_navy" :
                Has("air") ? "compare_air" :
                Has("research", "tech") ? "compare_research" :
                Has("army", "troops", "military") ? (nations.Count > 0 || Has("compare") ? "compare_troops" : "military_history") :
                Has("gdp", "economy", "econom") ? (nations.Count > 0 || Has("compare") ? "compare_gdp" : "gdp") : null;
            if (kind != null) charts.Add((kind, nations));
        }

        var orders = new List<(WorldAction, string)>();
        var (staffText, staffOrders) = Staff.Offline(g, Characters.Holder(g, me.Code, "chief_of_staff") ?? new Character { Nation = me.Code, Role = "chief_of_staff" }, message, rng);
        orders.AddRange(staffOrders);
        var pct = Regex.Match(m, @"(\d{1,2}(?:\.\d+)?)\s*%");
        if (Has("tax") && pct.Success && Has("set", "raise", "lower", "cut", "increase", "to "))
            orders.Add((new WorldAction { Type = "set_tax", Amount = double.Parse(pct.Groups[1].Value, CultureInfo.InvariantCulture) / 100 }, $"Taxes to {pct.Groups[1].Value}%"));
        if (Has("tariff") && pct.Success)
            orders.Add((new WorldAction { Type = "set_tariff", Amount = double.Parse(pct.Groups[1].Value, CultureInfo.InvariantCulture) / 100 }, $"Tariff to {pct.Groups[1].Value}%"));
        foreach (var p in Policies.All.Where(p => m.Contains(p.Name.ToLowerInvariant()) || m.Contains(p.Id.Replace('_', ' '))))
            orders.Add((new WorldAction { Type = Has("repeal", "scrap", "end ", "drop") ? "repeal_policy" : "enact_policy", Text = p.Id }, $"{(Has("repeal", "scrap", "end ", "drop") ? "Repeal" : "Enact")} {p.Name}"));
        foreach (var t in Tech.All.Where(t => m.Contains(t.Name.ToLowerInvariant())).Take(1))
            orders.Add((new WorldAction { Type = "research", Text = t.Id }, $"Research {t.Name}"));
        // Institutions: found one from a template, dissolve one, or instruct one.
        if (Has("found", "create", "set up", "establish", "form a", "form an") && !Has("minister", "office of"))
        {
            var tid = Has("war council") ? "war_council" : Has("guild") ? "guild" : Has("secret court", "tribunal", "court") ? "court"
                : Has("assembly") ? "assembly" : Has("technocrat", "board") ? "board" : Has("council") ? "council" : null;
            if (tid != null && Bodies.Templates.First(t => t.Id == tid) is var tpl && !me.Bodies.Any(b => b.Name == tpl.Name))
                orders.Add((new WorldAction { Type = "create_institution", Target = tpl.Name, Text = $"template={tpl.Id}" }, $"Found the {tpl.Name} ({string.Join(", ", tpl.Powers.Select(Bodies.PowerLabel))})"));
        }
        foreach (var b in me.Bodies.Where(b => m.Contains(b.Name.ToLowerInvariant())))
        {
            if (Has("dissolve", "abolish", "disband", "shut down"))
                orders.Add((new WorldAction { Type = "dissolve_institution", Target = b.Id }, $"Dissolve the {b.Name}"));
            else if (Regex.Match(message, @"(?:tell|instruct|order|ask|direct)\s+(?:the\s+)?" + Regex.Escape(b.Name) + @"\s+to\s+(.+)$", RegexOptions.IgnoreCase) is { Success: true } di)
                orders.Add((new WorldAction { Type = "direct_institution", Target = b.Id, Text = di.Groups[1].Value.Trim().TrimEnd('.') }, $"Instruct the {b.Name}: {di.Groups[1].Value.Trim().TrimEnd('.')}"));
        }
        var q = Regex.Match(message, @"(?:queue|write an order|draft an order)\s*[:\-]?\s*(.+)$", RegexOptions.IgnoreCase);
        if (q.Success) orders.Add((new WorldAction { Type = "queue", Text = q.Groups[1].Value.Trim() }, q.Groups[1].Value.Trim()));

        string text;
        var rule = Rules.FirstOrDefault(r => Has("how", "what is", "what are", "explain", "why") && r.Keys.Any(k => m.Contains(k)));
        if (orders.Count > 0) text = "Understood. I've drawn that up below; confirm and it takes effect.";
        else if (rule.Text != null && charts.Count == 0) text = rule.Text;
        else if (charts.Count > 0) text = charts[0].Item1 switch
        {
            "gdp" => $"Here is our economy over time. We stand at {Era.Money(g.Era, me.Gdp)}, growing {me.AnnualGrowth:0.0}% a year.",
            "budget" => $"This month we run a {(me.LastBudget.Net >= 0 ? "surplus" : "deficit")} of {Era.Money(g.Era, Math.Abs(me.LastBudget.Net))}.",
            "prices" => "World prices, indexed to where they started (1 = the start of the game). " + string.Join(", ", (g.Market?.Goods ?? []).Select(kv => $"{Trade.NameOf(g.Era, kv.Key).ToLowerInvariant()} \u00d7{kv.Value.Price:0.00}")) + ".",
            "spending_split" => SpendingLine(me),
            var k when k.StartsWith("compare_") && Build(g, k, charts[0].Item2) is { } cmp =>
                string.Join(", ", cmp.Labels.Select((l, i) => $"{l} {cmp.Series[0].Values[i].ToString(cmp.Series[0].Values[i] >= 100 ? "N0" : "0.#", CultureInfo.InvariantCulture)}")) + $" ({cmp.Unit}).",
            _ => "Here you are.",
        };
        else if (Has("summary", "how are we", "situation", "overview", "status", "report", "brief"))
        {
            var deficit = me.LastBudget.Net < 0;
            text = $"In short:\n- {(g.IsMedieval() ? "Wealth" : "GDP")} {Era.Money(g.Era, me.Gdp)}, growing {me.AnnualGrowth:0.0}% a year\n- Stability {me.Stability:0}" +
                   (me.Politics.Parties.Count > 0 ? $", approval {me.Politics.Approval:0}%" : "") +
                   $"\n- A {(deficit ? "deficit" : "surplus")} of {Era.Money(g.Era, Math.Abs(me.LastBudget.Net))} a month; debt at {me.Debt / Math.Max(1, me.Gdp) * 100:0}% of GDP\n\n" +
                   (g.Enemies(me.Code).Any() ? staffText : "We are at peace.");
            charts.Add(("budget", []));
        }
        else if (Has("econom", "budget", "deficit", "money", "debt"))
        {
            var b = me.LastBudget;
            text = $"Revenue {Era.Money(g.Era, b.Revenue + b.Trade)} a month against spending {Era.Money(g.Era, b.Civil + b.Military + b.Interest + b.Policies + Math.Max(0, b.Research) + b.Investment)}. " +
                   (b.Net < 0 ? "We are borrowing: raise taxes a little, trim civil spending, or drop costly policies." : "We have room to invest: factories or infrastructure would compound growth.");
            charts.Add(("budget", []));
        }
        else if (Has("war", "army", "front", "military", "navy", "air")) text = staffText;
        else text = rng.NextDouble() < 0.5
            ? "Ask me for a summary, an explanation of any system, a chart (\"chart our GDP\", \"compare our army with Russia\"), or tell me what to do and I'll draft the orders."
            : "At your service. I can brief you, explain how things work, draw charts, or prepare orders for your signature.";
        return new Answer(text, charts, orders);
    }

    private static string Unit(GameState g) => g.IsMedieval() ? "M ducats" : "$bn";
}
