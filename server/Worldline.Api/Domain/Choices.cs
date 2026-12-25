using System.Globalization;

namespace Worldline.Api.Domain;

/// <summary>A short crisis that waits for the player's decision.</summary>
public sealed class Choice
{
    public string Id { get; set; } = "";
    public string Template { get; set; } = "";
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public List<ChoiceOption> Options { get; set; } = [];
    public string Target { get; set; } = "";
    public string Province { get; set; } = "";
    public string Character { get; set; } = "";
    public double Amount { get; set; }
    public int Turn { get; set; }
    public int Deadline { get; set; }
    /// <summary>The option taken if the player lets the deadline pass.</summary>
    public string Default { get; set; } = "";
    public string Outcome { get; set; } = "";
    public bool Resolved { get; set; }
}

public sealed class ChoiceOption
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Detail { get; set; } = "";
}

public static class Choices
{
    private static string Money(double v) => "$" + v.ToString(v < 10 ? "0.#" : "0", CultureInfo.InvariantCulture) + "bn";

    /// <summary>Roll for a new crisis; settle any the player ignored.</summary>
    public static void Run(GameState g, TurnReport report, Random rng)
    {
        foreach (var c in g.Choices.Where(c => !c.Resolved && g.Turn > c.Deadline).ToList())
        {
            var outcome = Resolve(g, c, c.Default, rng);
            report.Applied.Add($"No decision on \"{c.Title}\": {outcome}");
        }
        g.Choices.RemoveAll(c => c.Resolved && g.Turn - c.Turn > 12);
        if (g.Choices.Any(c => !c.Resolved)) return;
        var chance = g.Difficulty switch { "easy" => 0.3, "hard" => 0.5, "brutal" => 0.6, _ => 0.4 };
        if (rng.NextDouble() > chance) return;
        var made = g.IsMedieval() ? MedievalChoices.Generate(g, rng) : Generate(g, rng);
        if (made == null) return;
        g.Choices.Add(made);
        report.Events.Add(new WorldEvent
        {
            Title = made.Title, Description = made.Text + " A decision is needed.", Kind = "decision", Nations = new List<string> { g.PlayerNation, made.Target }.Where(x => x != "").ToList(),
            Location = made.Province != "" ? made.Province : g.Nations[g.PlayerNation].CapitalProvince ?? "", Province = made.Province, Source = "world", Day = rng.Next(5, 25),
        });
    }

    private static Choice? Generate(GameState g, Random rng)
    {
        var me = g.Nations[g.PlayerNation];
        var others = g.Nations.Values.Where(n => n.Alive && n.Code != me.Code).ToList();
        Nation? Pick(Func<Nation, bool> pred) { var l = others.Where(pred).ToList(); return l.Count == 0 ? null : l[rng.Next(l.Count)]; }
        var rivals = others.Where(n => g.Opinion(me.Code, n.Code) < -10).ToList();
        var friends = others.Where(n => g.Opinion(me.Code, n.Code) > 25).ToList();
        var neighbours = others.Where(n => Diplomacy.IsNeighbour(g, me.Code, n.Code)).ToList();
        var mine = g.ProvincesOf(me.Code).Where(p => p.Controller == me.Code).ToList();
        if (mine.Count == 0) return null;

        var options = new List<Func<Choice?>>
        {
            () => { var p = mine.Where(p => p.Minority != "" && p.Separatism > 65).OrderByDescending(p => p.Separatism).FirstOrDefault(); return p == null ? null : Make(g, "separatists", $"{p.Minority} separatists demand a vote",
                $"Separatist support in {p.Name} has reached {p.Separatism:0}%. Leaders are calling for an independence referendum.", null, p.Id,
                ("autonomy", "Offer autonomy", "Separatism -15, unrest falls; some at home call it weakness."),
                ("referendum", "Allow a referendum", "The region may vote to leave."),
                ("crackdown", "Crack down", "Separatism -12, unrest +15; democracies object."),
                ("ignore", "Ignore them", "Separatism keeps rising.")); },
            () => { var x = Pick(n => g.Opinion(me.Code, n.Code) < -20 && n.Gdp > 20); return x == null ? null : Make(g, "embassy", $"Mob storms our embassy in {x.Name}",
                $"Protesters have broken into the {me.Name} embassy in {x.Name}'s capital. Staff are barricaded inside.", x, "",
                ("evacuate", "Evacuate quietly", "Staff come home. Looks weak at home (stability -2)."),
                ("protest", "Protest and sanction", $"Sanctions on {x.Name}. Relations -15, stability +3, war support +5."),
                ("rescue", "Send special forces", "60% chance of a clean rescue (stability +6); failure is a humiliation (stability -6). Relations -25.")); },
            () => { var x = rivals.Count > 0 ? rivals[rng.Next(rivals.Count)] : null; return x == null ? null : Make(g, "defector", $"A defector from {x.Name}",
                $"A senior {x.Name} official has walked into our embassy asking for asylum, with files on their military.", x, "",
                ("accept", "Grant asylum and debrief", $"Our forces learn from the files (army quality +3%). {x.Name} is furious (relations -20)."),
                ("return", "Hand them back", $"Goodwill in {x.Name} (relations +10); our intelligence chief is unhappy."),
                ("trade", "Trade them for concessions", $"{x.Name} pays to get them back quietly. Relations -5.")); },
            () => Make(g, "crash", "Stock market crash",
                $"Share prices in {me.Name} have fallen 18% in two days. Banks are wobbling.", null, "",
                ("bailout", "Bail out the banks", $"Costs {Money(me.Gdp * 0.015)}; the economy takes a small hit (-1%)."),
                ("let_fail", "Let the market correct", "No cost, but output falls 4% and stability -4."),
                ("stimulus", "Launch a stimulus", "Enacts the Economic stimulus policy: growth now, debt later.")),
            () => { var p = mine.Where(p => p.Industry >= 3).OrderBy(_ => rng.Next()).FirstOrDefault(); return p == null ? null : Make(g, "strike", $"General strike in {p.Name}",
                $"Workers in {p.Name} have walked out over pay and prices. Factories are idle.", null, p.Id,
                ("concede", "Raise wages", $"Costs {Money(me.Gdp * 0.003)}; stability +3."),
                ("break", "Break the strike", $"Production resumes; unrest in {p.Name} +20, stability -2."),
                ("wait", "Wait it out", "Output -1.5% and unrest +8 while it drags on.")); },
            () => { var x = friends.Count > 0 ? friends[rng.Next(friends.Count)] : null; return x == null ? null : Make(g, "disaster_abroad", $"Earthquake in {x.Name}",
                $"A powerful earthquake has struck {x.Name}. Thousands are missing and their government asks for help.", x, "",
                ("aid", "Send aid", $"{Money(Math.Clamp(me.Gdp * 0.001, 0.2, 5))} in aid; relations +12."),
                ("condolences", "Send condolences", "Relations +2."),
                ("ignore", "Stay out", "Relations -3.")); },
            () => { var x = rivals.Where(n => n.Gdp > 100).OrderBy(_ => rng.Next()).FirstOrDefault(); return x == null ? null : Make(g, "cyber", "Cyber attack on our power grid",
                $"Hackers knocked out power to millions. The trail leads to {x.Name}.", x, "",
                ("retaliate", "Hack back", $"Their economy -1%, relations -20."),
                ("sanction", "Sanction them", $"Sanctions on {x.Name}."),
                ("harden", "Quietly harden our networks", $"Costs {Money(me.Gdp * 0.001)}; no escalation.")); },
            () => { var x = neighbours.FirstOrDefault(n => g.Enemies(n.Code).Any()); return x == null ? null : Make(g, "refugees", $"Refugees from {x.Name}",
                $"Tens of thousands fleeing the fighting in {x.Name} are massing at our border.", x, "",
                ("accept", "Open the border", $"Population grows; stability -3; relations with {x.Name} +15."),
                ("close", "Close the border", "Stability +1; relations -10; a humanitarian outcry."),
                ("camps", "Fund camps abroad", $"Costs {Money(Math.Clamp(me.Gdp * 0.002, 0.2, 4))}; relations +6.")); },
            () => { var c = g.Characters.Where(c => c.Nation == me.Code && c.Alive && c.Active && c.Role is "finance" or "defence" or "foreign" or "intelligence").OrderBy(_ => rng.Next()).FirstOrDefault();
                if (c == null) return null; var ch = Make(g, "scandal", $"Scandal: {c.Title} {c.Name}",
                $"Leaked messages suggest {c.Name} steered contracts to friends.", null, "",
                ("fire", "Sack them", "A successor takes over; stability +2."),
                ("defend", "Stand by them", "Stability -4, but they will be loyal."),
                ("inquiry", "Open an inquiry", "Stability -1; the matter fades.")); if (ch != null) ch.Character = c.Id; return ch; },
            () => { var x = Pick(n => g.Opinion(me.Code, n.Code) > 0 && !g.AtWar(me.Code, n.Code) && n.Gdp > 15); var rival = x == null ? null : others.Where(o => g.Opinion(x.Code, o.Code) < -30).OrderBy(o => g.Opinion(x.Code, o.Code)).FirstOrDefault();
                return x == null ? null : Make(g, "arms_sale", $"{x.Name} wants to buy our weapons",
                $"{x.Name} has asked to buy air-defence systems and armoured vehicles.{(rival != null ? $" {rival.Name} will not like it." : "")}", x, "",
                ("sell", "Sell", $"Earn {Money(Math.Clamp(x.Gdp * 0.004, 0.3, 8))}; relations +10{(rival != null ? $", {rival.Name} -8" : "")}."),
                ("refuse", "Refuse", "Relations -4.")); },
            () => { var p = mine.Where(p => p.Resource == "none" || p.Resource == "timber").OrderBy(_ => rng.Next()).FirstOrDefault(); return p == null ? null : Make(g, "find", $"Deposit found in {p.Name}",
                $"Geologists have found a large mineral deposit in {p.Name}. Foreign firms are already calling.", null, p.Id,
                ("auction", "Auction the rights", $"{Money(Math.Clamp(me.Gdp * 0.004, 0.5, 20))} now; a foreign-run mine adds some metals output."),
                ("state", "Develop it ourselves", $"A state mine project ({Money(Math.Clamp(me.Gdp * 0.003, 0.5, 10))}) with more output later."),
                ("protect", "Protect the land", "Leave it in the ground; stability +2.")); },
            () => { var x = neighbours.Where(n => g.Opinion(me.Code, n.Code) < 0 && !g.AtWar(me.Code, n.Code)).OrderBy(_ => rng.Next()).FirstOrDefault(); return x == null ? null : Make(g, "border", $"Border clash with {x.Name}",
                $"Shots were exchanged between our border guards and {x.Name}'s. Two soldiers are dead.", x, "",
                ("apologise", "Seek calm", "Relations +5; war support -3."),
                ("demand", "Demand an apology", "Relations -8; war support +5."),
                ("mobilise", "Mobilise the border", $"Raise 20k troops; relations -15.")); },
            () => { var x = others.Where(n => n.Government.Contains("democra", StringComparison.OrdinalIgnoreCase) || n.Government.Contains("republic", StringComparison.OrdinalIgnoreCase)).Where(n => n.Gdp > 30).OrderBy(_ => rng.Next()).FirstOrDefault();
                return x == null ? null : Make(g, "election", $"An election in {x.Name}",
                $"A party friendly to us is close to winning in {x.Name}. Their people ask quietly for money.", x, "",
                ("fund", "Fund them covertly", $"Costs {Money(Math.Clamp(me.Gdp * 0.0005, 0.1, 2))}: 50% relations +20; 25% exposed, relations -30."),
                ("stay", "Stay out", "Nothing happens.")); },
        };
        foreach (var f in options.OrderBy(_ => rng.Next()))
            if (f() is { } c) return c;
        return null;
    }

    internal static Choice? Make(GameState g, string template, string title, string text, Nation? target, string province, params (string Id, string Label, string Detail)[] opts) =>
        new()
        {
            Id = $"X{g.NextChoiceId++}", Template = template, Title = title, Text = text, Target = target?.Code ?? "", Province = province,
            Turn = g.Turn, Deadline = g.Turn + 2, Default = opts[^1].Id,
            Options = opts.Select(o => new ChoiceOption { Id = o.Id, Label = o.Label, Detail = o.Detail }).ToList(),
        };

    /// <summary>Applies the chosen option. Returns what happened.</summary>
    public static string Resolve(GameState g, Choice c, string option, Random rng)
    {
        if (c.Resolved) throw new ActionException("Already decided.");
        if (c.Options.All(o => o.Id != option)) throw new ActionException("Unknown option.");
        var me = g.Nations[g.PlayerNation];
        var x = c.Target != "" && g.Nations.TryGetValue(c.Target, out var t) ? t : null;
        var p = c.Province != "" && g.Provinces.TryGetValue(c.Province, out var pp) ? pp : null;
        void Do(string type, double amount = 0, string target = "", string province = "", string text = "", string actor = "")
        {
            try { ActionApplier.Apply(g, new WorldAction { Type = type, Actor = actor == "" ? me.Code : actor, Target = target, Province = province, Amount = amount, Text = text }, rng); }
            catch (ActionException) { }
        }
        void Pay(double bn) { me.Treasury -= bn; if (me.Treasury < 0) { me.Debt -= me.Treasury; me.Treasury = 0; } }
        string result;
        if (Fate.ApplyChoice(g, c, option, rng) is { } fate) result = fate;
        else if (Banking.ApplyChoice(g, c, option, rng) is { } bank) result = bank;
        else if (Corporations.ApplyChoice(g, c, option, rng) is { } corp) result = corp;
        else if (Factions.ApplyChoice(g, c, option, rng) is { } fac) result = fac;
        else if (WarAftermath.ApplyChoice(g, c, option, rng) is { } war) result = war;
        else if (Arcs.ApplyChoice(g, c, option, rng) is { } arc) result = arc;
        else if (WorldDirector.ApplyStrifeChoice(g, c, option, rng) is { } strife) result = strife;
        else if (Sanctions.ApplyChoice(g, c, option, rng) is { } sanc) result = sanc;
        else if (MedievalChoices.Apply(g, c, option, rng) is { } medieval) result = medieval;
        else switch (c.Template + ":" + option)
        {
            case "embassy:evacuate": Do("adjust_stability", -2); result = "Our diplomats are home; critics call it a retreat."; break;
            case "embassy:protest": Do("sanction", 0, x!.Code); Do("change_opinion", -15, x.Code); Do("adjust_stability", 3); me.WarSupport = Math.Min(100, me.WarSupport + 5); result = $"Sanctions imposed on {x.Name}."; break;
            case "embassy:rescue":
                Do("change_opinion", -25, x!.Code);
                if (rng.NextDouble() < 0.6) { Do("adjust_stability", 6); result = "The rescue succeeded without loss. The nation cheers."; }
                else { Do("adjust_stability", -6); result = "The raid went wrong; commandos were captured. A humiliation."; }
                break;
            case "defector:accept": me.MilitaryQuality = Math.Round(me.MilitaryQuality * 1.03, 3); Do("change_opinion", -20, x!.Code); Characters.Remember(g, Characters.Holder(g, x.Code, "intelligence"), $"{me.Name} sheltered one of our defectors"); result = "The files reveal useful secrets about their forces."; break;
            case "defector:return": Do("change_opinion", 10, x!.Code); Characters.Remember(g, Characters.Holder(g, me.Code, "intelligence"), "Was overruled and had to return a defector"); result = $"{x.Name} thanks us privately."; break;
            case "defector:trade": var ransom = Math.Clamp(x!.Gdp * 0.002, 0.2, 5); x.Treasury -= ransom; me.Treasury += ransom; Do("change_opinion", -5, x.Code); result = $"{x.Name} paid {Money(ransom)} for their return."; break;
            case "crash:bailout": Pay(me.Gdp * 0.015); Do("adjust_economy", -1); result = "The banks are saved; the market steadies."; break;
            case "crash:let_fail": Do("adjust_economy", -4); Do("adjust_stability", -4); result = "Weak firms fail; output falls."; break;
            case "crash:stimulus": Policies.Enact(g, me, "stimulus", "response to market crash"); Do("adjust_economy", -1.5); result = "Stimulus spending props up demand."; break;
            case "strike:concede": Pay(me.Gdp * 0.003); Do("adjust_stability", 3); result = "Workers return with a pay rise."; break;
            case "strike:break": if (p != null) p.Unrest = Math.Min(100, p.Unrest + 20); Do("adjust_stability", -2); result = "Police cleared the picket lines. Anger simmers."; break;
            case "strike:wait": Do("adjust_economy", -1.5); if (p != null) p.Unrest = Math.Min(100, p.Unrest + 8); result = "The strike drags on for weeks."; break;
            case "disaster_abroad:aid": var aid = Math.Clamp(me.Gdp * 0.001, 0.2, 5); Pay(aid); x!.Treasury += aid; Do("change_opinion", 12, x.Code); result = $"Aid worth {Money(aid)} is on its way."; break;
            case "disaster_abroad:condolences": Do("change_opinion", 2, x!.Code); result = "A message of sympathy was sent."; break;
            case "disaster_abroad:ignore": Do("change_opinion", -3, x!.Code); result = "Our silence was noticed."; break;
            case "cyber:retaliate": Do("adjust_economy", -1, "", "", "", x!.Code); Do("change_opinion", -20, x.Code); result = $"Our hackers blacked out parts of {x.Name}."; break;
            case "cyber:sanction": Do("sanction", 0, x!.Code); result = $"Sanctions imposed on {x.Name}."; break;
            case "cyber:harden": Pay(me.Gdp * 0.001); result = "Our grid is better protected now."; break;
            case "refugees:accept":
                foreach (var prov in g.ProvincesOf(me.Code).Where(q => q.Controller == me.Code).Take(3)) prov.Population = Math.Round(prov.Population * 1.01, 4);
                Do("adjust_stability", -3); Do("change_opinion", 15, x!.Code); result = "Refugees are being housed across the country."; break;
            case "refugees:close": Do("adjust_stability", 1); Do("change_opinion", -10, x!.Code); result = "The border is sealed."; break;
            case "refugees:camps": var camps = Math.Clamp(me.Gdp * 0.002, 0.2, 4); Pay(camps); Do("change_opinion", 6, x!.Code); result = $"We fund camps across the border ({Money(camps)})."; break;
            case "scandal:fire": Do("dismiss", 0, c.Character); Do("adjust_stability", 2); result = "The minister is gone; a successor is appointed."; break;
            case "scandal:defend": Do("adjust_stability", -4); if (Characters.Find(g, c.Character) is { } ch) { ch.Loyalty = Math.Min(100, ch.Loyalty + 20); Characters.Remember(g, ch, "The government stood by me in the scandal"); } result = "The government stands firm; the press is unforgiving."; break;
            case "scandal:inquiry": Do("adjust_stability", -1); result = "An inquiry will report next year."; break;
            case "arms_sale:sell":
                var price = Math.Clamp(x!.Gdp * 0.004, 0.3, 8); x.Treasury -= price; me.Treasury += price; Do("change_opinion", 10, x.Code);
                var rival = g.Nations.Values.Where(o => o.Alive && o.Code != me.Code && o.Code != x.Code && g.Opinion(x.Code, o.Code) < -30).OrderBy(o => g.Opinion(x.Code, o.Code)).FirstOrDefault();
                if (rival != null) Do("change_opinion", -8, rival.Code);
                result = $"The deal is signed: {Money(price)}."; break;
            case "arms_sale:refuse": Do("change_opinion", -4, x!.Code); result = "We declined politely."; break;
            case "find:auction": var fee = Math.Clamp(me.Gdp * 0.004, 0.5, 20); me.Treasury += fee; if (p != null) { p.Capacity ??= []; p.Capacity["metals"] = Math.Round(p.Capacity.GetValueOrDefault("metals") + fee * 0.02, 4); p.Resource = "copper"; } result = $"Rights sold for {Money(fee)}."; break;
            case "find:state": if (p != null) { p.Resource = "copper"; try { Construction.Start(g, me, p, "mine metals", Math.Clamp(me.Gdp * 0.003, 0.5, 10)); } catch (ActionException) { } } result = "A state mine is under construction."; break;
            case "find:protect": Do("adjust_stability", 2); result = "The land stays as it is."; break;
            case "border:apologise": Do("change_opinion", 5, x!.Code); me.WarSupport = Math.Max(0, me.WarSupport - 3); result = "Tensions ease."; break;
            case "border:demand": Do("change_opinion", -8, x!.Code); me.WarSupport = Math.Min(100, me.WarSupport + 5); result = $"{x.Name} refuses to apologise."; break;
            case "border:mobilise":
                var border = g.ProvincesOf(me.Code).FirstOrDefault(q => q.Controller == me.Code && q.Neighbors.Any(n => g.Provinces.TryGetValue(n, out var nq) && nq.Controller == x!.Code));
                if (border != null) Do("recruit", 20, "", border.Id, "infantry");
                Do("change_opinion", -15, x!.Code); result = "Troops are moving to the border."; break;
            case "election:fund":
                Pay(Math.Clamp(me.Gdp * 0.0005, 0.1, 2));
                var roll = rng.NextDouble();
                if (roll < 0.5) { Do("change_opinion", 20, x!.Code); result = $"Our friends won in {x.Name}."; }
                else if (roll < 0.75) { Do("change_opinion", -30, x!.Code); result = $"The scheme was exposed. {x.Name} expels our diplomats."; }
                else result = "The money made no difference.";
                break;
            case "separatists:autonomy": result = Population.Autonomy(g, me, p!); break;
            case "separatists:referendum": result = Population.Referendum(g, me, p!, rng); break;
            case "separatists:crackdown": result = Population.Crackdown(g, me, p!); break;
            case "separatists:ignore": p!.Separatism = Math.Min(100, p.Separatism + 5); result = "The movement grows bolder."; break;
            default: result = "Nothing happened."; break;
        }
        c.Resolved = true;
        c.Outcome = $"{c.Options.First(o => o.Id == option).Label}: {result}";
        g.PendingNotes.Add($"Decision on \"{c.Title}\": {c.Outcome}");
        return c.Outcome;
    }
}
