using System.Text.RegularExpressions;
using Worldline.Api.Ai;
using Worldline.Api.Domain;

namespace Worldline.Api.Services;

/// <summary>A quick read on a written order before it is queued: how likely it is to work, and what could go wrong.</summary>
public sealed record OrderPreview(int Score, string Likelihood, string Summary, List<string> Risks, List<string> Tips, List<string> Nations);

/// <summary>A key number before and after the month.</summary>
public sealed class StatChange
{
    public string Key { get; set; } = "";
    public string Label { get; set; } = "";
    public double Before { get; set; }
    public double After { get; set; }
    /// <summary>money | pct | troops | count | points</summary>
    public string Unit { get; set; } = "points";
    /// <summary>True when going up is good for the player.</summary>
    public bool UpIsGood { get; set; } = true;
}

public static class OrderAdvice
{
    private static bool Has(string m, params string[] w) => w.Any(m.Contains);

    public static OrderPreview Preview(GameState g, string text)
    {
        var me = g.Nations[g.PlayerNation];
        var m = " " + text.ToLowerInvariant() + " ";
        var nations = g.Nations.Values.Where(n => n.Alive && n.Code != me.Code && (m.Contains(" " + n.Name.ToLowerInvariant()) || Regex.IsMatch(text, $@"\b{n.Code}\b")))
            .OrderByDescending(n => n.Name.Length).Take(3).ToList();
        var t = nations.FirstOrDefault();
        var risks = new List<string>(); var tips = new List<string>();
        var score = 60.0; string summary;
        Fate.EnsureBaseline(g);
        if (g.Fate.Status == "exile") { risks.Add("You are in exile: you no longer command the state. Orders act as an exile's: rallying, lobbying, plotting."); score -= 15; }

        if (Has(m, "declare war", "invade", "attack", "war on", "conquer", "annex", "offensive", "retake", "recapture", "liberate", "push back", "strike at", "assault"))
        {
            if (t == null) { summary = "A war order, but no target nation is named."; score = 30; tips.Add("Name the country you want to attack."); }
            else
            {
                var mine = g.ArmyStrength(me.Code);
                var known = g.Fog && g.Intel.TryGetValue(t.Code, out var iv) ? iv.Troops : g.ArmyStrength(t.Code);
                var allies = g.Treaties.Count(x => x.Type == "alliance" && (x.A == t.Code || x.B == t.Code) && x.A != me.Code && x.B != me.Code && !g.HiddenTreaties.Contains($"{x.Type}:{x.A}:{x.B}"));
                var ratio = mine / Math.Max(1, known);
                score = Math.Clamp(35 + (ratio - 1) * 30 - allies * 8 + (me.WarSupport - 50) / 3, 5, 90);
                summary = g.AtWar(me.Code, t.Code) ? $"An offensive against {t.Name}: about {mine:0}k of your troops against an estimated {known:0}k." : $"War on {t.Name}: you field about {mine:0}k troops against an estimated {known:0}k.";
                if (g.HasTreaty("alliance", me.Code, t.Code)) { risks.Add($"{t.Name} is your ally: attacking breaks the alliance and shocks every other partner."); score -= 25; }
                if (allies > 0) risks.Add(g.AtWar(me.Code, t.Code) ? $"{t.Name} has {allies} known all{(allies == 1 ? "y" : "ies")} who may reinforce it." : $"{t.Name} has {allies} known all{(allies == 1 ? "y" : "ies")} who will join the war.");
                if (g.Fog && g.Intel.TryGetValue(t.Code, out var iv2) && iv2.Level < 40) risks.Add($"Your intelligence on {t.Name} is poor: their real strength and secret pacts are unknown.");
                if (me.WarSupport < 45) risks.Add($"Only {me.WarSupport:0}% of the public supports war: expect protests.");
                foreach (var b in me.Bodies.Where(b => Bodies.Has(b, "war_consent"))) risks.Add($"The {b.Name} must consent, and may refuse.");
                if (ratio < 0.8) risks.Add("You are outnumbered.");
                tips.Add("Say which armies attack where, and what you want to take.");
            }
        }
        else if (Has(m, "enact", "pass ", "introduce", "policy", "law"))
        {
            var pol = Policies.For(me.Era).FirstOrDefault(p => m.Contains(p.Name.ToLowerInvariant()) || m.Contains(p.Id.Replace('_', ' ')));
            summary = pol != null ? $"A policy: {pol.Name}." : "A new law or policy.";
            if (pol != null && me.Politics.Parties.Count > 0)
            {
                var sup = Politics.Support(me, pol.Id);
                score = Math.Clamp(sup + 15, 10, 95);
                if (sup < 50) risks.Add($"Only {sup:0}% of parliament backs it: you may need a decree (approval -8, stability -3).");
            }
            foreach (var b in me.Bodies.Where(b => Bodies.Has(b, "veto_policy"))) risks.Add($"The {b.Name} votes on new policies and can block it.");
            if (pol == null) tips.Add("Policies in the Policy tab take effect at once and have known effects.");
        }
        else if (Has(m, "alliance", "ally with", "pact", "treaty", "trade deal", "trade agreement"))
        {
            if (t == null) { summary = "A treaty, but no partner is named."; score = 35; tips.Add("Name the country."); }
            else
            {
                var op = g.Opinion(t.Code, me.Code);
                score = Math.Clamp(50 + op * 0.6, 5, 95);
                summary = $"A deal with {t.Name}, whose opinion of you is {op:+0;-0;0}.";
                if (op < 0) risks.Add($"{t.Name} does not like you; expect refusal or a high price.");
                if (g.AtWar(me.Code, t.Code)) { risks.Add("You are at war with them."); score = 10; }
                tips.Add("Offer something in return: trade access, money, or support against a shared rival.");
            }
        }
        else if (Has(m, "sanction", "embargo"))
        {
            summary = t != null ? $"Sanctions on {t.Name}." : "Sanctions.";
            score = 80;
            if (t != null && g.HasTreaty("trade", me.Code, t.Code)) risks.Add($"You trade with {t.Name}: your own exports will suffer.");
            if (t != null && t.Gdp > me.Gdp) risks.Add($"{t.Name}'s economy is bigger than yours; expect retaliation.");
        }
        else if (Has(m, "tax"))
        {
            summary = "A tax change."; score = 85;
            if (Has(m, "raise", "increase", "hike")) risks.Add("Higher taxes cost approval and slow growth.");
            tips.Add("Taxes can be set directly in the Nation tab.");
        }
        else if (Has(m, "arrest", "crack down", "crackdown", "martial law", "ban ", "purge"))
        {
            summary = "A crackdown at home."; score = 70;
            risks.Add("Repression lowers approval, and can harden the opposition.");
            if (me.Strife.Stage is "crisis") risks.Add("In a crisis, the army's loyalty decides whether it obeys.");
        }
        else if (Has(m, "build", "invest", "construct", "develop", "fund"))
        {
            summary = "An investment."; score = 75;
            if (me.Treasury < me.Gdp * 0.005) risks.Add("The treasury is thin: this will be paid with debt.");
            tips.Add("Name the province and the amount.");
        }
        else if (Has(m, "assassinate", "coup in", "overthrow", "sabotage", "spy", "steal"))
        {
            summary = t != null ? $"A covert operation against {t.Name}." : "A covert operation.";
            var net = t != null ? Espionage.Network(me, t.Code) : 0;
            score = Math.Clamp(20 + net * 0.6, 5, 85);
            if (net < 30) risks.Add(t != null ? $"Your spy network in {t.Name} is weak ({net:0}/100): build it first in the Intel tab." : "Name the target country.");
            risks.Add("If exposed, relations crash and your intelligence chief may be blamed.");
        }
        else
        {
            summary = "The game master will interpret this order."; score = 55;
        }
        if (Opinion.Comment(g, text) is { } poll) (g.Polls.Any(p => poll.Contains($"{p.Approve:0}%") && p.Approve < 40) ? risks : tips).Add(poll);
        if (text.Trim().Length < 20) { tips.Add("Short orders are vague: say who, what, where and how much."); score -= 5; }
        if (text.Trim().Length > 400) tips.Add("Very long orders may be only partly carried out; split them up.");
        var s = (int)Math.Round(Math.Clamp(score, 3, 97));
        return new OrderPreview(s, s >= 70 ? "likely" : s >= 40 ? "uncertain" : "unlikely", summary, risks, tips, nations.Select(n => n.Code).ToList());
    }

    /// <summary>Rewrites a vague order into a clear one. Uses the AI if one is available, else a simple clean-up.</summary>
    public static async Task<string> EnhanceAsync(GameState g, string text, IWorldAi? ai, CancellationToken ct)
    {
        var me = g.Nations[g.PlayerNation];
        if (ai != null && ai.Id != "offline")
        {
            try
            {
                var neighbours = g.Nations.Values.Where(n => n.Alive && n.Code != me.Code && Diplomacy.IsNeighbour(g, n.Code, me.Code)).Select(n => n.Name).Take(10);
                var armies = g.Armies.Where(a => a.Owner == me.Code).Take(8).Select(a => $"{a.Name} ({a.Strength:0}k at {g.Provinces.GetValueOrDefault(a.Province)?.Name})");
                var system = "You rewrite a player's order in a grand-strategy game into one clear, specific order the game master can carry out. " +
                             "Keep the player's intent and voice; add who, what, where and how much where they are implied; name real armies, provinces and nations from the context. " +
                             "Do not add new goals. One to three sentences. Reply with the rewritten order only, no preamble or quotes.";
                var prompt = $"The player leads {me.Name} ({g.DateLabel}). Neighbours: {string.Join(", ", neighbours)}. Armies: {string.Join("; ", armies)}. Treasury {Era.Money(g, me.Treasury)}.\n\nOrder: {text}";
                var r = (await ai.CompleteAsync(system, prompt, 300, ct)).Trim().Trim('"');
                if (r.Length > 0 && !r.StartsWith('{')) return r;
            }
            catch (Exception) when (!ct.IsCancellationRequested) { }
        }
        // Offline: tidy, expand codes into names, and nudge towards specifics.
        var s = Regex.Replace(text.Trim(), @"\b([A-Z]{3})\b", m => g.Nations.TryGetValue(m.Value, out var n) ? n.Name : m.Value);
        if (s.Length > 0) s = char.ToUpperInvariant(s[0]) + s[1..];
        if (!s.EndsWith('.') && !s.EndsWith('!') && !s.EndsWith('?')) s += ".";
        var lower = s.ToLowerInvariant();
        if (Regex.IsMatch(lower, @"\b(attack|invade|war)\b") && !lower.Contains("army"))
        {
            var army = g.Armies.Where(a => a.Owner == me.Code).OrderByDescending(a => a.Strength).FirstOrDefault();
            if (army != null) s += $" Use the {army.Name} as the main force.";
        }
        return s;
    }

    /// <summary>The player's key numbers, to compare before and after a month.</summary>
    public static List<StatChange> Measure(GameState g)
    {
        var list = new List<StatChange>();
        if (!g.Nations.TryGetValue(g.PlayerNation, out var n)) return list;
        void Add(string key, string label, double v, string unit, bool upGood = true) => list.Add(new StatChange { Key = key, Label = label, Before = v, After = v, Unit = unit, UpIsGood = upGood });
        Add("gdp", "GDP", n.Gdp, "money");
        Add("treasury", "Treasury", n.Treasury, "money");
        Add("debt", "Debt", n.Debt, "money", false);
        Add("stability", "Stability", n.Stability, "points");
        Add("approval", "Approval", n.Politics.Approval, "pct");
        Add("war_support", "War support", n.WarSupport, "pct");
        Add("unrest", "Unrest", n.Strife.Level, "points", false);
        Add("troops", "Troops", g.ArmyStrength(n.Code), "troops");
        Add("provinces", "Provinces", g.ProvincesOf(n.Code).Count(), "count");
        if (g.Fate.Status == "exile") Add("exile_support", "Support for your return", g.Fate.Support, "pct");
        return list;
    }

    public static List<StatChange> Compare(GameState g, List<StatChange> before)
    {
        var after = Measure(g).ToDictionary(x => x.Key);
        foreach (var b in before) b.After = after.TryGetValue(b.Key, out var a) ? a.Before : b.Before;
        return before.Where(b => Math.Abs(b.After - b.Before) > (b.Unit == "money" ? Math.Max(0.05, Math.Abs(b.Before) * 0.0005) : 0.05)).ToList();
    }
}
