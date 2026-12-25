namespace Worldline.Api.Domain;

/// <summary>
/// The period a scenario is set in. Each era switches systems on or off and supplies its own catalogues
/// (technologies, policies, buildings, ships, trade goods) and wording. Catalogue ids are unique across eras,
/// so lookups by id work for any era; listings and AI choices filter by <see cref="Nation.Era"/>.
/// </summary>
public static class Era
{
    public const string Modern = "modern";
    public const string Medieval = "medieval";

    public static bool IsMedieval(this GameState g) => g.Era == Medieval;
    public static bool IsMedieval(this Nation n) => n.Era == Medieval;

    /// <summary>Systems that exist only in some eras.</summary>
    public enum Feature
    {
        AirForce, Missiles, Nuclear, Terrorism, Elections, Parliament, Blocs, Referendums,
        Feudal, Religion, Dynasties, Estates, Exploration, Colonization, Natives,
    }

    private static readonly HashSet<Feature> ModernOnly =
        [Feature.AirForce, Feature.Missiles, Feature.Nuclear, Feature.Terrorism, Feature.Elections, Feature.Parliament, Feature.Blocs, Feature.Referendums];
    private static readonly HashSet<Feature> MedievalOnly =
        [Feature.Feudal, Feature.Religion, Feature.Dynasties, Feature.Estates, Feature.Exploration, Feature.Colonization, Feature.Natives];

    public static bool Has(GameState g, Feature f) => Has(g.Era, f);
    public static bool Has(Nation n, Feature f) => Has(n.Era, f);
    public static bool Has(string era, Feature f) => era == Medieval ? !ModernOnly.Contains(f) : !MedievalOnly.Contains(f);

    /// <summary>Direct commands and AI actions that make no sense in an era.</summary>
    private static readonly HashSet<string> ModernActions =
    [
        "buy_air", "air_strike", "missile_strike", "nuclear_alert", "nuclear_threat", "nuclear_strike", "build_squadron", "rebase_squadron",
        "squadron_mission", "disband_squadron", "counter_terror", "raid_group", "join_bloc", "leave_bloc", "propose_resolution",
        "vote_resolution", "referendum", "fund_terror", "set_rate", "central_bank", "fund_deposit", "fund_withdraw", "request_bailout", "nationalize_corp", "break_up_corp", "court_corp", "occupation_policy", "prisoner_policy", "exchange_prisoners", "install_puppet", "peace_conference", "build_production", "build_rail", "cyber_invest", "cyber_attack", "buy_drones", "drone_strike", "launch_satellites", "build_asat", "asat_strike", "hire_pmc", "proxy_war", "end_proxy", "create_institution", "change_institution", "institution_act", "dissolve_institution", "direct_institution",
    ];
    private static readonly HashSet<string> MedievalActions =
    [
        "explore", "found_colony", "abandon_colony", "native_relations", "vassalize", "release_vassal", "demand_tribute", "grant_title",
        "arrange_marriage", "designate_heir", "press_claim", "convert_province", "call_crusade", "excommunicate", "estate_privilege",
        "revoke_privilege", "hire_mercenaries", "raise_levies", "dismiss_levies", "change_religion",
    ];

    public static bool Allows(string era, string action) =>
        era == Medieval ? !ModernActions.Contains(action) : !MedievalActions.Contains(action);

    public static bool IsMedievalAction(string action) => MedievalActions.Contains(action);
    public static bool IsModernAction(string action) => ModernActions.Contains(action);

    /// <summary>Money wording: modern sums are USD billions; medieval sums are millions of ducats.</summary>
    public static string Money(string era, double v)
    {
        if (era != Medieval)
            return v >= 1000 ? $"${v / 1000:0.##}T" : v >= 1 ? $"${v:0.#}bn" : $"${v * 1000:0}M";
        var a = Math.Abs(v);
        var s = a >= 1 ? $"{a:0.##}M ducats" : $"{a * 1000:0}k ducats";
        return v < 0 ? "-" + s : s;
    }

    public static string Money(GameState g, double v) => Money(g.Era, v);
    public static string MoneyUnit(string era) => era == Medieval ? "millions of ducats" : "USD billions";
    public static string EconomyWord(string era) => era == Medieval ? "realm's wealth" : "GDP";
}

public static class EraState
{
    /// <summary>Copies the game's era onto its nations (they are not saved with it). Call after loading or creating.</summary>
    public static void Attach(this GameState g)
    {
        foreach (var n in g.Nations.Values) n.Era = g.Era;
    }
}
