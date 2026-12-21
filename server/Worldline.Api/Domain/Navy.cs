using System.Globalization;

namespace Worldline.Api.Domain;

/// <summary>A ship class: a hull fitted with modules. Owner "" = a common design every nation can build.</summary>
public sealed class ShipDesign
{
    public string Id { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Name { get; set; } = "";
    public string Hull { get; set; } = "";
    public List<string> Modules { get; set; } = [];
    public double Attack { get; set; }
    public double AntiAir { get; set; }
    public double AntiSub { get; set; }
    public double Defense { get; set; }
    public double Speed { get; set; }
    public double Stealth { get; set; }
    public double Air { get; set; }
    public double LandAttack { get; set; }
    public double Transport { get; set; }
    public double Sensors { get; set; }
    public double Mines { get; set; }
    /// <summary>USD bn per hull.</summary>
    public double Cost { get; set; }
    public int Months { get; set; }
    /// <summary>Shipyard level needed.</summary>
    public int Yard { get; set; }
    public bool Submarine { get; set; }
}

public sealed class Fleet
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Zone { get; set; } = "";
    public string? Target { get; set; }
    /// <summary>patrol | blockade | raid | escort</summary>
    public string Mission { get; set; } = "patrol";
    public List<ShipGroup> Groups { get; set; } = [];
    public string? AdmiralId { get; set; }
    public double Experience { get; set; }
    public int Victories { get; set; }
    public int Sunk { get; set; }
}

public sealed class ShipGroup
{
    public string DesignId { get; set; } = "";
    public int Count { get; set; }
    /// <summary>0-1 average condition.</summary>
    public double Health { get; set; } = 1;
    /// <summary>Names of the individual ships (newest last).</summary>
    public List<string> Names { get; set; } = [];
}

public static class Navy
{
    public sealed record HullDef(string Id, string Name, int Slots, double Cost, int Months, double Defense, double Speed, int Yard, string[] Allowed);
    public sealed record ModuleDef(string Id, string Name, double Cost, string Help, Dictionary<string, double> Stats);
    public sealed record ZoneDef(string Id, string Name, double Lat, double Lon);

    public static readonly ZoneDef[] Zones =
    [
        new("ATL", "Atlantic", 32, -42), new("BALTIC", "Baltic Sea", 57.5, 19), new("MED", "Mediterranean", 35.5, 17.5),
        new("BLACK", "Black Sea", 43.3, 34.5), new("RED", "Red Sea", 20, 38.5), new("GULF", "Persian Gulf", 27, 51.5),
        new("INDIAN", "Indian Ocean", -8, 75), new("WPAC", "Western Pacific", 20, 140), new("EPAC", "Eastern Pacific", 10, -120),
    ];

    private static readonly string[] Surface = ["gun", "anti_ship_missiles", "cruise_missiles", "sam", "ciws", "sonar", "torpedoes", "helicopter", "radar", "armor", "engines", "stealth", "troop_bay", "mines", "towed_array", "railgun", "drone_bay", "nuclear_reactor"];
    public static readonly HullDef[] Hulls =
    [
        new("patrol", "Patrol boat", 2, 0.05, 4, 2, 3, 1, ["gun", "anti_ship_missiles", "ciws", "sonar", "torpedoes", "radar", "engines", "mines"]),
        new("corvette", "Corvette", 3, 0.25, 8, 4, 3, 1, Surface),
        new("frigate", "Frigate", 4, 0.7, 14, 7, 3, 1, Surface),
        new("destroyer", "Destroyer", 6, 1.6, 20, 12, 3, 2, Surface),
        new("cruiser", "Cruiser", 7, 2.8, 26, 16, 2, 2, Surface),
        new("carrier", "Aircraft carrier", 8, 7.0, 48, 30, 2, 3, ["air_wing", "sam", "ciws", "radar", "armor", "engines", "helicopter", "sonar", "drone_bay", "nuclear_reactor"]),
        new("submarine", "Submarine", 4, 1.4, 24, 6, 2, 2, ["torpedoes", "anti_ship_missiles", "cruise_missiles", "sonar", "stealth", "engines", "mines", "towed_array", "nuclear_reactor"]),
        new("amphibious", "Amphibious assault ship", 5, 1.2, 22, 12, 2, 2, ["troop_bay", "air_wing", "helicopter", "sam", "ciws", "gun", "radar", "armor", "drone_bay"]),
    ];

    public static readonly ModuleDef[] Modules =
    [
        new("gun", "Naval gun", 0.05, "Close-range firepower and shore bombardment.", new() { ["attack"] = 3, ["land"] = 1 }),
        new("anti_ship_missiles", "Anti-ship missiles", 0.15, "Long-range strikes on enemy ships.", new() { ["attack"] = 6 }),
        new("cruise_missiles", "Cruise missiles", 0.2, "Land-attack missiles: supports invasions and raids.", new() { ["land"] = 6, ["attack"] = 1 }),
        new("sam", "Air-defence missiles", 0.15, "Shoots down aircraft and missiles.", new() { ["aa"] = 6 }),
        new("ciws", "Close-in weapons", 0.05, "Last-ditch defence against missiles.", new() { ["aa"] = 2, ["defense"] = 2 }),
        new("sonar", "Sonar suite", 0.05, "Finds submarines.", new() { ["asw"] = 4 }),
        new("torpedoes", "Torpedoes", 0.05, "Hits ships and submarines.", new() { ["attack"] = 3, ["asw"] = 3 }),
        new("helicopter", "Helicopter deck", 0.08, "Anti-submarine helicopters and scouting.", new() { ["asw"] = 3, ["air"] = 1 }),
        new("air_wing", "Air wing", 1.5, "Strike fighters: dominant at sea when protected from air defences.", new() { ["air"] = 25 }),
        new("radar", "Advanced radar", 0.1, "Better targeting for every weapon.", new() { ["sensors"] = 2 }),
        new("armor", "Armour and damage control", 0.05, "Tougher, a little slower.", new() { ["defense"] = 5, ["speed"] = -0.3 }),
        new("engines", "High-power engines", 0.08, "Faster across the oceans.", new() { ["speed"] = 1 }),
        new("stealth", "Stealth shaping", 0.2, "Harder to find and hit.", new() { ["stealth"] = 3 }),
        new("troop_bay", "Troop bay", 0.05, "Carries 2,000 troops for landings.", new() { ["transport"] = 2 }),
        new("mines", "Mine rails", 0.03, "Lays minefields: strengthens blockades.", new() { ["mines"] = 3 }),
        new("drone_bay", "Drone bay", 0.4, "Launches combat drones. Needs Drone swarms.", new() { ["air"] = 8, ["asw"] = 1 }),
        new("towed_array", "Towed-array sonar", 0.1, "Hunts submarines at long range. Needs Towed-array sonar.", new() { ["asw"] = 7 }),
        new("nuclear_reactor", "Nuclear reactor", 1.2, "Fast and tireless. Needs Naval reactors.", new() { ["speed"] = 1.5 }),
        new("railgun", "Railgun", 0.6, "Hypervelocity gun: hits ships and shore. Needs Railguns.", new() { ["attack"] = 8, ["land"] = 3 }),
    ];

    // ---------------- ship names ----------------

    private static readonly Dictionary<string, string> Prefix = new()
    {
        ["USA"] = "USS", ["GBR"] = "HMS", ["CAN"] = "HMCS", ["AUS"] = "HMAS", ["NZL"] = "HMNZS", ["IND"] = "INS", ["JPN"] = "JS", ["ESP"] = "ESPS",
        ["ITA"] = "ITS", ["DEU"] = "FGS", ["FRA"] = "FS", ["TUR"] = "TCG", ["NLD"] = "HNLMS", ["NOR"] = "HNoMS", ["KOR"] = "ROKS", ["BRA"] = "NAeL",
    };
    private static readonly string[] Virtues = ["Resolute", "Valiant", "Defiance", "Vigilant", "Intrepid", "Endurance", "Audacious", "Steadfast", "Fearless", "Dauntless", "Triumph", "Sentinel", "Guardian", "Relentless", "Indomitable", "Courageous"];
    private static readonly string[] Fish = ["Shark", "Barracuda", "Marlin", "Orca", "Pike", "Stingray", "Swordfish", "Moray", "Tarpon", "Narwhal", "Grouper", "Wahoo"];

    /// <summary>A name for a new ship: provinces for big hulls, virtues for escorts, sea creatures for submarines.</summary>
    public static string ShipName(GameState g, string nation, ShipDesign? d, int salt)
    {
        var prefix = Prefix.GetValueOrDefault(nation, "");
        var provinces = g.ProvincesOf(nation).Select(p => p.Name.Split(' ', ',', '(')[0]).Where(x => x.Length > 2).Distinct().ToList();
        string core = d?.Hull switch
        {
            "submarine" => Fish[salt % Fish.Length],
            "carrier" or "cruiser" or "amphibious" or "destroyer" when provinces.Count > 0 => provinces[salt % provinces.Count],
            _ => Virtues[salt % Virtues.Length],
        };
        var taken = g.Fleets.Where(f => f.Owner == nation).SelectMany(f => f.Groups).SelectMany(x => x.Names).ToHashSet();
        var name = (prefix + " " + core).Trim();
        string[] roman = ["", "", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII", "XIII", "XIV", "XV"];
        for (var i = 2; taken.Contains(name); i++) name = $"{(prefix + " " + core).Trim()} {(i < roman.Length ? roman[i] : i.ToString())}";
        return name;
    }

    /// <summary>Gives every ship in a group a name; trims names when ships are lost.</summary>
    public static void NameGroup(GameState g, Fleet f, ShipGroup grp)
    {
        var d = DesignOf(g, grp.DesignId);
        while (grp.Names.Count > grp.Count) grp.Names.RemoveAt(grp.Names.Count - 1);
        var salt = Math.Abs((f.Owner + grp.DesignId).GetHashCode()) % 97;
        while (grp.Names.Count < grp.Count) grp.Names.Add(ShipName(g, f.Owner, d, salt + grp.Names.Count * 7 + g.Fleets.IndexOf(f) * 3));
    }

    public static string ZoneName(string id) => Zones.FirstOrDefault(z => z.Id == id)?.Name ?? id;

    public static string? FindZone(string text)
    {
        var t = text.Trim().ToLowerInvariant();
        return Zones.FirstOrDefault(z => z.Id.ToLowerInvariant() == t || z.Name.ToLowerInvariant() == t || z.Name.ToLowerInvariant().Contains(t) || t.Contains(z.Name.ToLowerInvariant()))?.Id
            ?? (t.Contains("pacific") ? (t.Contains("east") ? "EPAC" : "WPAC") : t.Contains("indian") ? "INDIAN" : t.Contains("gulf") ? "GULF" : null);
    }

    // ---------------- designs ----------------

    /// <summary>Validates a hull and modules and works out the class's statistics.</summary>
    public static ShipDesign Design(string id, string owner, string name, string hull, IEnumerable<string> modules)
    {
        var h = Hulls.FirstOrDefault(x => x.Id == hull) ?? throw new ActionException($"unknown hull '{hull}' ({string.Join(", ", Hulls.Select(x => x.Id))})");
        var mods = modules.Select(m => m.Trim().ToLowerInvariant()).Where(m => m != "").ToList();
        if (mods.Count > h.Slots) throw new ActionException($"a {h.Name.ToLowerInvariant()} has {h.Slots} slots");
        foreach (var m in mods)
        {
            if (Modules.All(x => x.Id != m)) throw new ActionException($"unknown module '{m}'");
            if (!h.Allowed.Contains(m)) throw new ActionException($"a {h.Name.ToLowerInvariant()} cannot carry {Modules.First(x => x.Id == m).Name.ToLowerInvariant()}");
        }
        if (h.Id == "carrier" && !mods.Contains("air_wing")) throw new ActionException("a carrier needs an air wing");
        if (mods.Count(m => m == "air_wing") > (h.Id == "carrier" ? 2 : 1)) throw new ActionException("too many air wings for this hull");

        var d = new ShipDesign
        {
            Id = id, Owner = owner, Name = string.IsNullOrWhiteSpace(name) ? h.Name : name.Trim(), Hull = h.Id, Modules = mods,
            Defense = h.Defense, Speed = h.Speed, Cost = h.Cost, Months = h.Months, Yard = h.Yard, Submarine = h.Id == "submarine",
            Stealth = h.Id == "submarine" ? 6 : 0,
        };
        foreach (var m in mods)
        {
            var md = Modules.First(x => x.Id == m);
            d.Cost += md.Cost * (h.Id == "patrol" ? 0.5 : 1);
            foreach (var (k, v) in md.Stats)
            {
                var amp = h.Id == "amphibious" && k == "air" ? 0.4 : 1; // a helicopter carrier's air group is smaller
                switch (k)
                {
                    case "attack": d.Attack += v; break;
                    case "aa": d.AntiAir += v; break;
                    case "asw": d.AntiSub += v; break;
                    case "defense": d.Defense += v; break;
                    case "speed": d.Speed += v; break;
                    case "stealth": d.Stealth += h.Id == "submarine" ? v : v * 0.6; break;
                    case "air": d.Air += v * amp; break;
                    case "land": d.LandAttack += v; break;
                    case "transport": d.Transport += v; break;
                    case "sensors": d.Sensors += v; break;
                    case "mines": d.Mines += v; break;
                }
            }
        }
        if (h.Id == "amphibious") d.Transport += 2;
        d.Cost = Math.Round(d.Cost, 3);
        d.Speed = Math.Round(d.Speed, 1);
        d.Stealth = Math.Round(d.Stealth, 1);
        return d;
    }

    private static readonly (string Id, string Name, string Hull, string[] Mods)[] CommonDesigns =
    [
        ("D-PATROL", "Patrol boat", "patrol", ["gun", "anti_ship_missiles"]),
        ("D-CORVETTE", "Corvette", "corvette", ["gun", "anti_ship_missiles", "sonar"]),
        ("D-FRIGATE", "Frigate", "frigate", ["anti_ship_missiles", "sam", "sonar", "helicopter"]),
        ("D-DESTROYER", "Destroyer", "destroyer", ["anti_ship_missiles", "sam", "sam", "radar", "sonar", "cruise_missiles"]),
        ("D-CRUISER", "Cruiser", "cruiser", ["anti_ship_missiles", "anti_ship_missiles", "sam", "sam", "radar", "cruise_missiles", "ciws"]),
        ("D-CARRIER", "Aircraft carrier", "carrier", ["air_wing", "air_wing", "sam", "ciws", "radar", "armor", "helicopter", "sonar"]),
        ("D-SUB", "Attack submarine", "submarine", ["torpedoes", "anti_ship_missiles", "sonar", "stealth"]),
        ("D-AMPHIB", "Amphibious assault ship", "amphibious", ["troop_bay", "troop_bay", "helicopter", "ciws", "air_wing"]),
    ];

    // Starting fleets: carrier, cruiser, destroyer, frigate, corvette, submarine, amphibious, patrol.
    private static readonly Dictionary<string, int[]> NavalTable = new()
    {
        ["USA"] = [11, 13, 70, 10, 0, 50, 31, 10], ["CHN"] = [3, 8, 42, 45, 50, 60, 10, 20], ["RUS"] = [1, 3, 12, 12, 40, 58, 15, 30],
        ["JPN"] = [0, 0, 36, 12, 0, 22, 4, 6], ["GBR"] = [2, 0, 6, 12, 0, 10, 3, 4], ["FRA"] = [1, 0, 2, 18, 0, 9, 3, 10],
        ["IND"] = [2, 0, 12, 14, 20, 17, 4, 30], ["KOR"] = [0, 0, 12, 16, 10, 20, 3, 20], ["ITA"] = [2, 0, 4, 12, 0, 8, 3, 10],
        ["TUR"] = [0, 0, 0, 16, 10, 12, 4, 20], ["ESP"] = [0, 0, 0, 11, 0, 3, 2, 10], ["DEU"] = [0, 0, 0, 11, 5, 6, 0, 0],
        ["AUS"] = [0, 0, 3, 8, 0, 6, 2, 10], ["BRA"] = [0, 0, 0, 7, 4, 6, 2, 20], ["IRN"] = [0, 0, 0, 7, 10, 19, 0, 60],
        ["EGY"] = [0, 0, 0, 9, 4, 8, 2, 30], ["SAU"] = [0, 0, 0, 7, 4, 0, 0, 30], ["PAK"] = [0, 0, 0, 9, 2, 8, 0, 20],
        ["IDN"] = [0, 0, 0, 8, 20, 4, 5, 40], ["TWN"] = [0, 0, 4, 22, 0, 4, 1, 30], ["GRC"] = [0, 0, 0, 13, 0, 11, 0, 20],
        ["NLD"] = [0, 0, 4, 2, 0, 4, 2, 4], ["CAN"] = [0, 0, 0, 12, 0, 4, 0, 8], ["ISR"] = [0, 0, 0, 0, 7, 5, 0, 40],
        ["UKR"] = [0, 0, 0, 0, 0, 0, 0, 8], ["NOR"] = [0, 0, 0, 5, 0, 6, 0, 10], ["PRK"] = [0, 0, 0, 2, 10, 70, 0, 150],
        ["VNM"] = [0, 0, 0, 6, 10, 6, 0, 30], ["THA"] = [0, 0, 0, 7, 7, 0, 1, 30], ["SGP"] = [0, 0, 0, 6, 0, 4, 4, 8],
    };
    private static readonly string[] TableOrder = ["D-CARRIER", "D-CRUISER", "D-DESTROYER", "D-FRIGATE", "D-CORVETTE", "D-SUB", "D-AMPHIB", "D-PATROL"];

    /// <summary>Gives a new game (or an older save) its shipyards, common designs and starting fleets.</summary>
    /// <summary>The ships of 1400. "Unlock" names the advance that lets a realm build them ("" = everyone).</summary>
    public static readonly (ShipDesign Design, string Unlock, string Help)[] MedievalDesigns =
    [
        (new() { Id = "M-COG", Name = "Cog", Hull = "cog", Attack = 1, Defense = 3, Speed = 3, Transport = 2, Cost = 0.006, Months = 4, Yard = 1 }, "", "Round-bellied trader of the northern seas; carries men and goods, fights from its castles."),
        (new() { Id = "M-GALLEY", Name = "Galley", Hull = "galley", Attack = 2, Defense = 2, Speed = 5, Transport = 1, Cost = 0.008, Months = 4, Yard = 1 }, "", "Oared warship of the Mediterranean: fast in calm water, poor in the open ocean."),
        (new() { Id = "M-WAR_GALLEY", Name = "War galley", Hull = "war_galley", Attack = 4, Defense = 3, Speed = 5, LandAttack = 1, Cost = 0.015, Months = 6, Yard = 2 }, "", "Heavy galley with a ram, a fighting platform and crossbowmen."),
        (new() { Id = "M-GREAT_GALLEY", Name = "Great galley", Hull = "great_galley", Attack = 2, Defense = 4, Speed = 4, Transport = 3, Cost = 0.02, Months = 7, Yard = 2 }, "", "Merchant galley of Venice and Genoa carrying spices and silk; well defended."),
        (new() { Id = "M-CARAVEL", Name = "Caravel", Hull = "caravel", Attack = 1, Defense = 2, Speed = 6, Transport = 1, Sensors = 3, Cost = 0.01, Months = 5, Yard = 1 }, "caravel", "Light lateen-rigged explorer that can sail into the wind: the ship of discovery."),
        (new() { Id = "M-CARRACK", Name = "Carrack", Hull = "carrack", Attack = 4, Defense = 6, Speed = 4, Transport = 4, LandAttack = 1, Cost = 0.035, Months = 9, Yard = 2 }, "carrack", "Great ocean-going ship with high castles and, later, guns."),
        (new() { Id = "M-JUNK", Name = "Treasure junk", Hull = "junk", Attack = 3, Defense = 6, Speed = 3, Transport = 5, Cost = 0.04, Months = 10, Yard = 3 }, "", "Vast many-masted junk of the Chinese fleets."),
        (new() { Id = "M-DHOW", Name = "Dhow", Hull = "dhow", Attack = 1, Defense = 2, Speed = 5, Transport = 2, Cost = 0.005, Months = 3, Yard = 1 }, "", "Sewn-hull trader of the monsoon seas."),
    ];

    public static bool CanBuild(Nation n, ShipDesign d)
    {
        if (!n.IsMedieval()) return true;
        var m = MedievalDesigns.FirstOrDefault(x => x.Design.Id == d.Id);
        if (m.Design == null) return true;
        if (d.Id == "M-JUNK" && n.Realm.TechGroup != "chinese") return false;
        if (d.Id == "M-DHOW" && n.Realm.TechGroup is not ("muslim" or "indian" or "sub_saharan")) return false;
        if (d.Id is "M-GALLEY" or "M-WAR_GALLEY" or "M-GREAT_GALLEY" && n.Realm.TechGroup is "chinese" or "north_american" or "oceanic" or "mesoamerican" or "andean") return false;
        return m.Unlock == "" || n.Research.Done.Any(t => Tech.All.FirstOrDefault(x => x.Id == t)?.Unlocks == m.Unlock);
    }

    private static void EnsureMedieval(GameState g)
    {
        foreach (var (d, _, _) in MedievalDesigns) g.Designs.Add(d);
        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var coast = g.ProvincesOf(n.Code).Where(p => p.Coastal && Trade.BasinAt(p.Lat, p.Lon) != null).OrderByDescending(p => p.Development * p.Population).ToList();
            if (coast.Count == 0 || n.Realm.TechGroup is "north_american" or "oceanic" or "andean") continue;
            var ships = n.Realm.Rank == 1 ? 14 : n.Realm.Rank == 2 ? 7 : n.Government is "merchant_republic" ? 10 : 2;
            if (n.Code is "VEN" or "GEN") ships = 30;
            if (n.Code is "MNG" or "MIN") ships = 40;
            coast[0].Shipyard = Math.Max(coast[0].Shipyard, n.Code is "VEN" or "GEN" or "MNG" or "MIN" ? 3 : n.Realm.Rank <= 2 ? 2 : 1);
            var zone = Trade.BasinAt(coast[0].Lat, coast[0].Lon)!;
            var tg = n.Realm.TechGroup;
            var mix = tg == "chinese" ? new[] { ("M-JUNK", 0.4), ("M-COG", 0.6) }
                : tg is "muslim" or "indian" or "sub_saharan" ? zone is "MED" or "BLACK" ? new[] { ("M-GALLEY", 0.6), ("M-WAR_GALLEY", 0.2), ("M-DHOW", 0.2) } : new[] { ("M-DHOW", 0.8), ("M-GALLEY", 0.2) }
                : zone is "MED" or "BLACK" ? new[] { ("M-GALLEY", 0.5), ("M-WAR_GALLEY", 0.2), ("M-GREAT_GALLEY", 0.3) }
                : new[] { ("M-COG", 0.85), ("M-GALLEY", 0.15) };
            var fleet = new Fleet { Id = $"F{g.NextFleetId++}", Owner = n.Code, Zone = zone, Name = $"{(n.Realm.Short != "" ? n.Realm.Short : n.Name)} Fleet" };
            foreach (var (id, share) in mix)
            {
                var count = (int)Math.Round(ships * share);
                if (count > 0) fleet.Groups.Add(new ShipGroup { DesignId = id, Count = count, Health = 1 });
            }
            if (fleet.Groups.Count > 0) g.Fleets.Add(fleet);
        }
    }

    public static void Ensure(GameState g)
    {
        if (g.Designs.Count == 0 && g.IsMedieval()) EnsureMedieval(g);
        if (g.Designs.Count > 0) { Crew(g); return; }
        foreach (var (id, name, hull, mods) in CommonDesigns) g.Designs.Add(Design(id, "", name, hull, mods));

        foreach (var n in g.Nations.Values.Where(n => n.Alive))
        {
            var coast = g.ProvincesOf(n.Code).Where(p => p.Coastal && Trade.BasinAt(p.Lat, p.Lon) != null).OrderByDescending(p => p.Industry * p.Population).ToList();
            if (coast.Count == 0) continue;
            NavalTable.TryGetValue(n.Code, out var table);
            if (table == null && n.Gdp > 15)
            {
                var patrol = (int)Math.Clamp(n.Gdp / 30, 2, 12);
                table = [0, 0, 0, n.Gdp > 150 ? 2 : 0, n.Gdp > 60 ? 2 : 0, 0, 0, patrol];
            }
            if (table == null) continue;
            var big = table[0] + table[1] + table[2] > 0;
            var yardLevel = table[0] > 0 ? 3 : big || table[5] > 0 ? 2 : 1;
            var yards = Math.Min(coast.Count, table.Sum() > 150 ? 3 : table.Sum() > 40 ? 2 : 1);
            for (var i = 0; i < yards; i++) coast[i].Shipyard = Math.Max(coast[i].Shipyard, i == 0 ? yardLevel : Math.Max(1, yardLevel - 1));

            // Split the navy across the seas the nation borders (up to three fleets).
            var zones = coast.Select(p => Trade.BasinAt(p.Lat, p.Lon)!).GroupBy(z => z).OrderByDescending(z => z.Count()).Select(z => z.Key).Take(3).ToList();
            if (n.Code == "USA") zones = ["ATL", "WPAC", "EPAC"];
            if (n.Code == "RUS") zones = ["BALTIC", "BLACK", "WPAC"];
            for (var zi = 0; zi < zones.Count; zi++)
            {
                var fleet = new Fleet { Id = $"F{g.NextFleetId++}", Owner = n.Code, Zone = zones[zi], Name = $"{ZoneName(zones[zi])} Fleet" };
                for (var k = 0; k < table.Length; k++)
                {
                    var share = zones.Count == 1 ? table[k] : (int)Math.Round(table[k] * (zi == 0 ? 0.5 : 0.5 / (zones.Count - 1)));
                    if (share > 0) fleet.Groups.Add(new ShipGroup { DesignId = TableOrder[k], Count = share, Health = 1 });
                }
                if (fleet.Groups.Count > 0) g.Fleets.Add(fleet);
            }
        }
        Crew(g);
    }

    /// <summary>Names every ship and puts each navy's admiral in command of its largest fleet.</summary>
    private static void Crew(GameState g)
    {
        foreach (var f in g.Fleets) foreach (var grp in f.Groups.Where(x => x.Names.Count != x.Count)) NameGroup(g, f, grp);
        foreach (var group in g.Fleets.Where(f => f.AdmiralId == null).GroupBy(f => f.Owner))
        {
            var adm = Characters.Holder(g, group.Key, "admiral");
            var biggest = group.OrderByDescending(f => f.Groups.Sum(x => x.Count)).First();
            if (adm != null && g.Fleets.All(f => f.AdmiralId != adm.Id)) biggest.AdmiralId = adm.Id;
        }
    }

    // ---------------- strength ----------------

    public sealed record Power(double Strike, double Air, double AntiAir, double AntiSub, double SubStrike, double Hull, double Mines, double Transport, double LandAttack)
    {
        public double Control => Strike + Air + SubStrike + AntiAir * 0.3 + AntiSub * 0.3 + Hull * 0.2 + Mines;
    }

    public static ShipDesign? DesignOf(GameState g, string id) => g.Designs.FirstOrDefault(d => d.Id == id);

    public static Power FleetPower(GameState g, Fleet f)
    {
        double strike = 0, air = 0, aa = 0, asw = 0, sub = 0, hull = 0, mines = 0, transport = 0, land = 0;
        var admiral = f.AdmiralId != null ? Characters.Find(g, f.AdmiralId) : null;
        var skill = 1 + ((admiral?.Skill ?? 5) - 5) * 0.04 + f.Experience * 0.002;
        foreach (var grp in f.Groups)
        {
            var d = DesignOf(g, grp.DesignId);
            if (d == null) continue;
            var k = grp.Count * grp.Health;
            var aim = 1 + d.Sensors * 0.08;
            if (d.Submarine) sub += d.Attack * aim * k;
            else strike += d.Attack * aim * k;
            air += d.Air * k; aa += d.AntiAir * aim * k; asw += d.AntiSub * aim * k; hull += d.Defense * k;
            mines += d.Mines * k; transport += d.Transport * k; land += d.LandAttack * k;
        }
        return new Power(strike * skill, air * skill, aa * skill, asw * skill, sub * skill, hull, mines, transport, land * skill);
    }

    /// <summary>Naval control power of a nation and its allies in a zone.</summary>
    public static double ControlIn(GameState g, string nation, string zone) =>
        g.Fleets.Where(f => f.Zone == zone && (f.Owner == nation || g.Allied(f.Owner, nation))).Sum(f => FleetPower(g, f).Control);

    /// <summary>Strongest hostile naval power in a zone, against a nation.</summary>
    public static double EnemyControlIn(GameState g, string nation, string zone) =>
        g.Fleets.Where(f => f.Zone == zone && g.AtWar(f.Owner, nation)).GroupBy(f => f.Owner)
            .Select(x => x.Sum(f => FleetPower(g, f).Control)).DefaultIfEmpty(0).Max();

    /// <summary>The enemy rules this sea: landings fail, sea supply is cut, and (with a blockade) trade stops.</summary>
    public static bool Denied(GameState g, string nation, string zone)
    {
        var enemy = EnemyControlIn(g, nation, zone);
        return enemy > 5 && enemy > ControlIn(g, nation, zone) * 1.2;
    }

    /// <summary>Zones where a nation's trade is blockaded (enemy blockade or raiding fleets with the upper hand).</summary>
    public static (HashSet<string> Blocked, HashSet<string> Raided) Interdicted(GameState g, string nation)
    {
        var blocked = new HashSet<string>();
        var raided = new HashSet<string>();
        foreach (var f in g.Fleets.Where(f => f.Mission is "blockade" or "raid" && g.AtWar(f.Owner, nation)))
        {
            var theirs = g.Fleets.Where(x => x.Zone == f.Zone && x.Owner == f.Owner).Sum(x => FleetPower(g, x).Control);
            var ours = ControlIn(g, nation, f.Zone) + g.Fleets.Where(x => x.Zone == f.Zone && x.Mission == "escort" && (x.Owner == nation || g.Allied(x.Owner, nation))).Sum(x => FleetPower(g, x).Control) * 0.5;
            if (theirs <= 3) continue;
            if (f.Mission == "blockade" && theirs > ours * 1.2) blocked.Add(f.Zone);
            else if (f.Mission == "raid" && FleetPower(g, f).SubStrike > ours * 0.3) raided.Add(f.Zone);
        }
        return (blocked, raided);
    }

    /// <summary>0-1: how much friendly sea power covers a landing in this zone (troop lift, gunfire, air).</summary>
    public static double LandingSupport(GameState g, string nation, string zone)
    {
        var mine = g.Fleets.Where(f => f.Zone == zone && (f.Owner == nation || g.Allied(f.Owner, nation))).Select(f => FleetPower(g, f)).ToList();
        if (mine.Count == 0) return 0;
        var lift = mine.Sum(p => p.Transport);
        var fire = mine.Sum(p => p.LandAttack + p.Air * 0.3);
        return Math.Clamp(lift / 20 * 0.6 + fire / 60 * 0.4, 0, 1);
    }

    public static double Upkeep(GameState g, Nation n) =>
        g.Fleets.Where(f => f.Owner == n.Code).Sum(f => f.Groups.Sum(grp => (DesignOf(g, grp.DesignId)?.Cost ?? 0) * grp.Count * 0.004));

    // ---------------- orders ----------------

    public static string Build(GameState g, Nation n, Province p, string designKey, int count)
    {
        Ensure(g);
        if (p.Owner != n.Code || p.Controller != n.Code) throw new ActionException($"{n.Name} does not hold {p.Name}");
        if (p.Shipyard <= 0) throw new ActionException($"{p.Name} has no shipyard (build one from the Province tab)");
        var key = designKey.Trim().ToLowerInvariant();
        var d = g.Designs.Where(x => x.Owner == "" || x.Owner == n.Code)
                    .FirstOrDefault(x => x.Id.ToLowerInvariant() == key || x.Name.ToLowerInvariant() == key)
                ?? g.Designs.Where(x => x.Owner == "" || x.Owner == n.Code).FirstOrDefault(x => x.Hull == key || x.Name.ToLowerInvariant().Contains(key))
                ?? throw new ActionException($"unknown ship design '{designKey}'");
        if (!CanBuild(n, d)) throw new ActionException($"{n.Name} cannot build a {d.Name} (needs the right shipwrights or an advance)");
        if (p.Shipyard < d.Yard) throw new ActionException($"a {d.Name} needs a level {d.Yard} shipyard ({p.Name} is level {p.Shipyard})");
        var slots = p.Shipyard * 2;
        var busy = g.Projects.Where(x => x.Kind == "ship" && x.Province == p.Id).Sum(x => 1);
        if (busy >= slots) throw new ActionException($"all {slots} slipways at {p.Name} are busy");
        count = Math.Clamp(count, 1, d.Hull is "carrier" ? 1 : d.Hull is "patrol" or "corvette" or "cog" or "galley" or "dhow" ? 12 : 6);
        var cost = d.Cost * count * Math.Clamp(1.6 - n.Productivity * 0.0 - Math.Log10(Math.Max(1, Engine.GdpPerCapita(n))) * 0.25, 0.8, 1.6);
        var months = (int)Math.Max(2, Math.Round(d.Months * Policies.Mult(n, "ship_time") * (1 + (count - 1) * 0.15)));
        n.Treasury -= cost;
        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
        n.LastBudget.Investment += cost;
        g.Projects.Add(new Project
        {
            Id = $"P{g.NextProjectId++}", Nation = n.Code, Province = p.Id, Kind = "ship", DesignId = d.Id, Count = count,
            Label = count == 1 ? d.Name : $"{count} × {d.Name}", Cost = Math.Round(cost, 2), Months = months, Gain = count,
            StartTurn = g.Turn, StartDate = g.DateLabel,
        });
        return $"{n.Name} laid down {(count == 1 ? "a " + d.Name : count + " " + d.Name + (d.Name.EndsWith('s') ? "" : "s"))} at {p.Name} ({Era.Money(n.Era, cost)}, {months} months).";
    }

    public static Fleet FindFleet(GameState g, string owner, string key) =>
        g.Fleets.FirstOrDefault(f => f.Owner == owner && (f.Id == key || string.Equals(f.Name, key, StringComparison.OrdinalIgnoreCase)))
        ?? g.Fleets.FirstOrDefault(f => f.Owner == owner && f.Name.Contains(key, StringComparison.OrdinalIgnoreCase))
        ?? throw new ActionException($"no fleet '{key}'");

    public static string Move(GameState g, Nation n, string fleetKey, string zoneText)
    {
        var f = FindFleet(g, n.Code, fleetKey);
        var zone = FindZone(zoneText) ?? throw new ActionException($"unknown sea '{zoneText}' ({string.Join(", ", Zones.Select(z => z.Name))})");
        if (f.Zone == zone) { f.Target = null; return $"{f.Name} is already in the {ZoneName(zone)}."; }
        var path = Route(g, n.Code, f.Zone, zone);
        if (path.Count == 0) throw new ActionException($"no open sea route to the {ZoneName(zone)}");
        f.Target = zone;
        return $"{f.Name} sails for the {ZoneName(zone)} ({path.Count} leg{(path.Count == 1 ? "" : "s")}).";
    }

    public static string SetMission(GameState g, Nation n, string fleetKey, string mission)
    {
        var f = FindFleet(g, n.Code, fleetKey);
        mission = mission.Trim().ToLowerInvariant();
        if (mission is not ("patrol" or "blockade" or "raid" or "escort")) throw new ActionException("mission must be patrol, blockade, raid or escort");
        f.Mission = mission;
        return $"{f.Name} ordered to {mission}.";
    }

    public static string AssignAdmiral(GameState g, Nation n, string fleetKey, string who)
    {
        var f = FindFleet(g, n.Code, fleetKey);
        var c = Characters.Find(g, who) ?? throw new ActionException($"no officer '{who}'");
        if (c.Nation != n.Code || !c.Alive || !c.Active) throw new ActionException($"{c.Name} cannot take command");
        if (c.Role is not ("admiral" or "general" or "chief_of_staff")) throw new ActionException($"{c.Name} is not a military officer");
        foreach (var other in g.Fleets.Where(x => x.AdmiralId == c.Id)) other.AdmiralId = null;
        f.AdmiralId = c.Id;
        Characters.Remember(g, c, $"Took command of the {f.Name}");
        return $"{c.Name} now commands the {f.Name}.";
    }

    public static string Rename(GameState g, Nation n, string fleetKey, string name)
    {
        var f = FindFleet(g, n.Code, fleetKey);
        name = name.Trim();
        if (name.Length is < 2 or > 40) throw new ActionException("a fleet name must be 2-40 characters");
        var old = f.Name;
        f.Name = name;
        return $"{old} renamed the {name}.";
    }

    /// <summary>Move ships of one class to another fleet in the same sea, or to a new task force.</summary>
    public static string Transfer(GameState g, Nation n, string fleetKey, string designKey, int count, string toKey)
    {
        var f = FindFleet(g, n.Code, fleetKey);
        var grp = f.Groups.FirstOrDefault(x => x.DesignId == designKey || string.Equals(DesignOf(g, x.DesignId)?.Name, designKey, StringComparison.OrdinalIgnoreCase))
                  ?? throw new ActionException($"the {f.Name} has no {designKey}");
        count = Math.Clamp(count, 1, grp.Count);
        Fleet to;
        if (string.IsNullOrWhiteSpace(toKey) || toKey == "new")
        {
            to = new Fleet { Id = $"F{g.NextFleetId++}", Owner = n.Code, Zone = f.Zone, Name = $"Task Force {g.NextFleetId - 1}", Mission = f.Mission };
            g.Fleets.Add(to);
        }
        else
        {
            to = FindFleet(g, n.Code, toKey);
            if (to.Zone != f.Zone) throw new ActionException("both fleets must be in the same sea");
            if (to == f) throw new ActionException("pick a different fleet");
        }
        var dest = to.Groups.FirstOrDefault(x => x.DesignId == grp.DesignId);
        if (dest == null) to.Groups.Add(dest = new ShipGroup { DesignId = grp.DesignId, Count = 0, Health = grp.Health });
        dest.Health = (dest.Health * dest.Count + grp.Health * count) / (dest.Count + count);
        dest.Names.AddRange(grp.Names.Skip(grp.Count - count));
        dest.Count += count;
        grp.Count -= count;
        grp.Names = grp.Names.Take(grp.Count).ToList();
        f.Groups.RemoveAll(x => x.Count <= 0);
        if (f.Groups.Count == 0) g.Fleets.Remove(f);
        return $"{count} {DesignOf(g, dest.DesignId)?.Name ?? "ship"}{(count > 1 ? "s" : "")} joined the {to.Name}.";
    }

    /// <summary>Repairs a fleet in a sea where the nation has a shipyard. Costs money; the fleet is back to full condition.</summary>
    public static string Refit(GameState g, Nation n, string fleetKey)
    {
        var f = FindFleet(g, n.Code, fleetKey);
        var yard = g.ProvincesOf(n.Code).Any(p => p.Shipyard > 0 && p.Controller == n.Code && Trade.BasinAt(p.Lat, p.Lon) == f.Zone);
        if (!yard) throw new ActionException($"no friendly shipyard on the {ZoneName(f.Zone)}");
        var cost = f.Groups.Sum(x => (1 - x.Health) * x.Count * (DesignOf(g, x.DesignId)?.Cost ?? 0) * 0.35);
        if (cost < 0.01) return $"The {f.Name} needs no repairs.";
        n.Treasury -= cost;
        if (n.Treasury < 0) { n.Debt -= n.Treasury; n.Treasury = 0; }
        n.LastBudget.Investment += cost;
        foreach (var x in f.Groups) x.Health = 1;
        return $"The {f.Name} was refitted ({Era.Money(g.Era, cost)}).";
    }

    public static string Scrap(GameState g, Nation n, string fleetKey, string designKey, int count)
    {
        var f = FindFleet(g, n.Code, fleetKey);
        var grp = f.Groups.FirstOrDefault(x => x.DesignId == designKey || string.Equals(DesignOf(g, x.DesignId)?.Name, designKey, StringComparison.OrdinalIgnoreCase))
                  ?? throw new ActionException($"the {f.Name} has no {designKey}");
        count = Math.Clamp(count, 1, grp.Count);
        var refund = (DesignOf(g, grp.DesignId)?.Cost ?? 0) * count * 0.1;
        n.Treasury += refund;
        grp.Count -= count;
        grp.Names = grp.Names.Take(grp.Count).ToList();
        f.Groups.RemoveAll(x => x.Count <= 0);
        if (f.Groups.Count == 0) g.Fleets.Remove(f);
        return $"{count} ship{(count > 1 ? "s" : "")} decommissioned (scrap value {Era.Money(g.Era, refund)}).";
    }

    /// <summary>Sea route between zones avoiding straits closed to this nation.</summary>
    public static List<string> Route(GameState g, string nation, string from, string to)
    {
        var prev = new Dictionary<string, string> { [from] = "" };
        var queue = new Queue<string>([from]);
        while (queue.Count > 0)
        {
            var z = queue.Dequeue();
            if (z == to) break;
            foreach (var (a, b, cp) in Trade.LaneList(g))
            {
                var next = a == z ? b : b == z ? a : null;
                if (next == null || prev.ContainsKey(next)) continue;
                if (cp != "" && ClosedTo(g, nation, cp)) continue;
                prev[next] = z;
                queue.Enqueue(next);
            }
        }
        if (!prev.ContainsKey(to)) return [];
        var path = new List<string>();
        for (var z = to; z != from; z = prev[z]) path.Insert(0, z);
        return path;
    }

    private static bool ClosedTo(GameState g, string nation, string cp)
    {
        var c = g.Market?.Chokepoints.FirstOrDefault(x => x.Id == cp);
        if (c == null || !g.Provinces.TryGetValue(c.Province, out var p)) return false;
        if (p.Controller == nation || g.Allied(p.Controller, nation)) return false;
        return c.ClosedBy != "" || g.AtWar(p.Controller, nation);
    }

    // ---------------- monthly ----------------

    public static void Run(GameState g, TurnReport report, Random rng)
    {
        Ensure(g);
        AiFleets(g);
        foreach (var f in g.Fleets.Where(f => f.Target != null).ToList())
        {
            var path = Route(g, f.Owner, f.Zone, f.Target!);
            if (path.Count == 0) { report.Rejected.Add($"{g.Nations[f.Owner].Name} {f.Name} cannot reach the {ZoneName(f.Target!)}."); f.Target = null; continue; }
            var speed = AverageSpeed(g, f);
            var legs = speed >= 3 ? 2 : 1;
            foreach (var z in path.Take(legs)) f.Zone = z;
            if (f.Zone == f.Target) f.Target = null;
        }
        Battles(g, report, rng);
        Repair(g);
        Shipbuilding(g, report);
        g.Fleets.RemoveAll(f => f.Groups.Sum(x => x.Count) == 0 || !g.Nations.TryGetValue(f.Owner, out var n) || !n.Alive);
    }

    private static double AverageSpeed(GameState g, Fleet f)
    {
        var ships = f.Groups.Sum(x => x.Count);
        if (ships == 0) return 3;
        return f.Groups.Min(x => DesignOf(g, x.DesignId)?.Speed ?? 3);
    }

    private static void Battles(GameState g, TurnReport report, Random rng)
    {
        foreach (var zone in Zones.Select(z => z.Id))
        {
            var here = g.Fleets.Where(f => f.Zone == zone).ToList();
            var owners = here.Select(f => f.Owner).Distinct().ToList();
            var fought = new HashSet<string>();
            foreach (var a in owners)
                foreach (var b in owners)
                {
                    if (string.CompareOrdinal(a, b) >= 0 || !g.AtWar(a, b) || !fought.Add(a + b)) continue;
                    Engage(g, zone, here.Where(f => f.Owner == a).ToList(), here.Where(f => f.Owner == b).ToList(), report, rng);
                }
        }
    }

    private static void Engage(GameState g, string zone, List<Fleet> sideA, List<Fleet> sideB, TurnReport report, Random rng)
    {
        Power Sum(List<Fleet> fs) => fs.Select(f => FleetPower(g, f)).Aggregate(new Power(0, 0, 0, 0, 0, 0, 0, 0, 0),
            (s, p) => new Power(s.Strike + p.Strike, s.Air + p.Air, s.AntiAir + p.AntiAir, s.AntiSub + p.AntiSub, s.SubStrike + p.SubStrike, s.Hull + p.Hull, s.Mines + p.Mines, s.Transport + p.Transport, s.LandAttack + p.LandAttack));
        var pa = Sum(sideA);
        var pb = Sum(sideB);
        if (pa.Control + pb.Control < 1) return;

        (double Surface, double Subs) Damage(Power atk, Power def)
        {
            var air = atk.Air * (1 - Math.Min(0.7, def.AntiAir / (atk.Air + 1) * 0.5));
            var subs = atk.SubStrike * (1 - Math.Min(0.8, def.AntiSub / (atk.SubStrike + 1) * 0.6));
            var surface = (atk.Strike + air + subs) * 0.16 * (0.8 + rng.NextDouble() * 0.4);
            var hunt = atk.AntiSub * 0.2 * (0.8 + rng.NextDouble() * 0.4);
            return (surface, hunt);
        }
        var toB = Damage(pa, pb);
        var toA = Damage(pb, pa);
        var lostA = Apply(g, sideA, toA);
        var lostB = Apply(g, sideB, toB);
        foreach (var f in sideA) f.Sunk += lostB.Values.Sum() / Math.Max(1, sideA.Count);
        foreach (var f in sideB) f.Sunk += lostA.Values.Sum() / Math.Max(1, sideB.Count);
        if (lostB.Values.Sum() > lostA.Values.Sum()) foreach (var f in sideA) f.Victories++;
        else if (lostA.Values.Sum() > lostB.Values.Sum()) foreach (var f in sideB) f.Victories++;
        foreach (var f in sideA.Concat(sideB)) f.Experience = Math.Min(100, f.Experience + 4);

        var na = g.Nations[sideA[0].Owner];
        var nb = g.Nations[sideB[0].Owner];
        string Losses(Dictionary<string, int> l) => l.Count == 0 ? "no ships" : string.Join(", ", l.Select(kv => $"{kv.Value} {kv.Key.ToLowerInvariant()}{(kv.Value > 1 ? "s" : "")}"));
        var winner = lostA.Values.Sum() * 1.0 / Math.Max(1, sideA.Sum(f => f.Groups.Sum(x => x.Count))) < lostB.Values.Sum() * 1.0 / Math.Max(1, sideB.Sum(f => f.Groups.Sum(x => x.Count))) ? na : nb;
        var anchor = Zones.First(z => z.Id == zone);
        var coast = g.Provinces.Values.Where(p => p.Coastal && Trade.BasinAt(p.Lat, p.Lon) == zone).OrderBy(p => Trade.Dist(p.Lat, p.Lon, anchor.Lat, anchor.Lon)).FirstOrDefault();
        report.Events.Add(new WorldEvent
        {
            Title = $"Naval battle in the {ZoneName(zone)}",
            Description = $"{na.Name} and {nb.Name} fleets clashed. {na.Name} lost {Losses(lostA)}; {nb.Name} lost {Losses(lostB)}. {winner.Name} holds the advantage.",
            Kind = "battle", Nations = [na.Code, nb.Code], Location = coast?.Id ?? "", Province = coast?.Id ?? "", Source = "world", Day = rng.Next(3, 27),
        });
        Characters.Remember(g, Characters.Holder(g, na.Code, "admiral"), $"Fought {nb.Name} in the {ZoneName(zone)}: lost {Losses(lostA)}");
        Characters.Remember(g, Characters.Holder(g, nb.Code, "admiral"), $"Fought {na.Name} in the {ZoneName(zone)}: lost {Losses(lostB)}");
    }

    /// <summary>Spreads damage over a side's ships; returns hulls sunk by class name.</summary>
    private static Dictionary<string, int> Apply(GameState g, List<Fleet> side, (double Surface, double Subs) dmg)
    {
        var lost = new Dictionary<string, int>();
        void Hit(IEnumerable<(Fleet F, ShipGroup G, ShipDesign D)> targets, double total)
        {
            var list = targets.ToList();
            var pool = list.Sum(t => t.G.Count * t.D.Defense * t.G.Health / (1 + t.D.Stealth * 0.08));
            if (pool <= 0 || total <= 0) return;
            foreach (var (f, grp, d) in list)
            {
                var weight = grp.Count * d.Defense * grp.Health / (1 + d.Stealth * 0.08);
                var hpBefore = grp.Count * d.Defense * grp.Health;
                var hpAfter = Math.Max(0, hpBefore - total * weight / pool);
                var countAfter = (int)Math.Ceiling(hpAfter / d.Defense - 1e-6);
                var sunk = grp.Count - countAfter;
                if (sunk > 0) lost[d.Name] = lost.GetValueOrDefault(d.Name) + sunk;
                grp.Count = countAfter;
                grp.Health = countAfter > 0 ? Math.Round(hpAfter / (countAfter * d.Defense), 3) : 0;
            }
        }
        var all = side.SelectMany(f => f.Groups.Select(grp => (F: f, G: grp, D: DesignOf(g, grp.DesignId)!))).Where(x => x.D != null && x.G.Count > 0).ToList();
        Hit(all.Where(x => !x.D.Submarine), dmg.Surface);
        Hit(all.Where(x => x.D.Submarine), dmg.Subs);
        foreach (var f in side)
        {
            f.Sunk += 0;
            foreach (var grp in f.Groups) NameGroup(g, f, grp);
            f.Groups.RemoveAll(x => x.Count <= 0);
        }
        return lost;
    }

    /// <summary>Ships at peace in a home sea repair over time.</summary>
    private static void Repair(GameState g)
    {
        foreach (var f in g.Fleets)
        {
            if (g.Enemies(f.Owner).Any(e => g.Fleets.Any(x => x.Owner == e && x.Zone == f.Zone))) continue;
            foreach (var grp in f.Groups) grp.Health = Math.Min(1, Math.Round(grp.Health + 0.1, 3));
        }
    }

    private static void Shipbuilding(GameState g, TurnReport report)
    {
        foreach (var proj in g.Projects.Where(x => x.Kind == "ship").ToList())
        {
            if (!g.Provinces.TryGetValue(proj.Province, out var p) || !g.Nations.TryGetValue(proj.Nation, out var n)) { g.Projects.Remove(proj); continue; }
            proj.Paused = p.Controller != proj.Nation;
            if (proj.Paused) continue;
            var arms = n.Trade.Goods.TryGetValue("arms", out var ab) ? ab.Fulfilment : 1;
            proj.Progress = Math.Min(proj.Months, proj.Progress + (0.6 + 0.4 * arms));
            if (proj.Progress < proj.Months - 1e-6) continue;
            g.Projects.Remove(proj);
            var zone = Trade.BasinAt(p.Lat, p.Lon) ?? n.Trade.Basins.FirstOrDefault() ?? "ATL";
            var fleet = g.Fleets.FirstOrDefault(f => f.Owner == n.Code && f.Zone == zone && f.Target == null)
                        ?? AddFleet(g, n, zone);
            var grp = fleet.Groups.FirstOrDefault(x => x.DesignId == proj.DesignId);
            if (grp == null) fleet.Groups.Add(grp = new ShipGroup { DesignId = proj.DesignId, Count = 0, Health = 1 });
            grp.Health = (grp.Health * grp.Count + proj.Count) / (grp.Count + proj.Count);
            grp.Count += proj.Count;
            NameGroup(g, fleet, grp);
            var d = DesignOf(g, proj.DesignId);
            var line = $"{n.Name} commissioned {proj.Label} at {p.Name}; joined the {fleet.Name}.";
            report.Applied.Add(line);
            if (n.Code == g.PlayerNation || d?.Hull is "carrier")
                report.Events.Add(new WorldEvent { Title = $"{n.Name} commissions {proj.Label}", Description = line, Kind = "military", Nations = [n.Code], Location = p.Id, Province = p.Id, Source = "world", Day = 20 });
        }
    }

    private static Fleet AddFleet(GameState g, Nation n, string zone)
    {
        var f = new Fleet { Id = $"F{g.NextFleetId++}", Owner = n.Code, Zone = zone, Name = $"{ZoneName(zone)} Fleet" };
        if (g.Fleets.Any(x => x.Owner == n.Code && x.Name == f.Name)) f.Name = $"{ZoneName(zone)} Squadron {g.NextFleetId}";
        g.Fleets.Add(f);
        return f;
    }

    /// <summary>Computer-run navies: blockade enemies they can beat, otherwise guard home waters; rebuild in wartime.</summary>
    private static void AiFleets(GameState g)
    {
        foreach (var f in g.Fleets.Where(f => HighCommand.Controls(g, f.Owner, "navy")).ToList())
        {
            var oldTarget = f.Target; var oldMission = f.Mission;
            var enemies = g.Enemies(f.Owner).ToList();
            if (enemies.Count == 0) { if (f.Mission != "patrol") f.Mission = "patrol"; continue; }
            var mine = FleetPower(g, f).Control;
            if (mine < 40) { f.Mission = "patrol"; continue; } // coastal forces guard home waters
            var best = Zones.Select(z => z.Id)
                .Where(z => enemies.Any(e => g.Nations.TryGetValue(e, out var en) && en.Trade.Basins.Contains(z)))
                .Select(z => (Z: z, Enemy: enemies.Sum(e => g.Fleets.Where(x => x.Owner == e && x.Zone == z).Sum(x => FleetPower(g, x).Control))))
                .Where(x => x.Enemy < mine * 0.9)
                .OrderBy(x => x.Enemy).FirstOrDefault();
            if (best.Z != null && f.Target == null && f.Zone != best.Z && Route(g, f.Owner, f.Zone, best.Z).Count is > 0 and <= 2) f.Target = best.Z;
            f.Mission = FleetPower(g, f).SubStrike > FleetPower(g, f).Strike ? "raid" : "blockade";
            if (f.Owner == g.PlayerNation && (f.Target != oldTarget || f.Mission != oldMission))
                HighCommand.Log(g, g.Nations[f.Owner], "navy", $"The {f.Name}: {f.Mission}{(f.Target != null ? $", sailing for the {ZoneName(f.Target)}" : "")}.");
        }
    }

    public static void AiBuild(GameState g, Random rng)
    {
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation))
        {
            var yard = g.ProvincesOf(n.Code).Where(p => p.Shipyard > 0 && p.Controller == n.Code).OrderByDescending(p => p.Shipyard).FirstOrDefault();
            if (yard == null) continue;
            var atWar = g.Enemies(n.Code).Any();
            if (rng.NextDouble() > (atWar ? 0.15 : 0.02) || n.Treasury < n.Gdp * 0.01) continue;
            if (g.Projects.Count(x => x.Kind == "ship" && x.Nation == n.Code) >= 2) continue;
            var design = yard.Shipyard >= 2 && n.Gdp > 400 ? (rng.NextDouble() < 0.5 ? "D-DESTROYER" : "D-SUB") : yard.Shipyard >= 1 && n.Gdp > 100 ? "D-FRIGATE" : "D-CORVETTE";
            try { Build(g, n, yard, design, design == "D-CORVETTE" ? 2 : 1); } catch (ActionException) { }
        }
    }
}
