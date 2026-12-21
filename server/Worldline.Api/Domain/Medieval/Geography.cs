namespace Worldline.Api.Domain;

/// <summary>
/// World regions for exploration and knowledge. A province's region comes from the modern country its shape
/// was cut from (the id prefix), split by position where a country spans several worlds.
/// </summary>
public static class Geography
{
    public sealed record Region(string Id, string Name, string World, string[] Neighbors, string[] Seas);

    /// <summary>World: old (Eurasia and Africa), new (the Americas), far (Australia and the open Pacific).</summary>
    public static readonly Region[] Regions =
    [
        new("europe_west", "Western Europe", "old", ["europe_central", "europe_north", "maghreb", "atlantic_islands"], ["ATL", "MED"]),
        new("europe_central", "Central Europe and Italy", "old", ["europe_west", "europe_north", "europe_east", "balkans", "maghreb"], ["MED", "BALTIC"]),
        new("europe_north", "Scandinavia and the North Sea", "old", ["europe_west", "europe_central", "europe_east", "north_atlantic"], ["BALTIC", "ATL"]),
        new("europe_east", "Eastern Europe and the Rus", "old", ["europe_central", "europe_north", "balkans", "steppe", "siberia"], ["BALTIC", "BLACK"]),
        new("balkans", "The Balkans", "old", ["europe_central", "europe_east", "anatolia", "steppe"], ["MED", "BLACK"]),
        new("anatolia", "Anatolia, the Levant and the Caucasus", "old", ["balkans", "steppe", "persia", "arabia", "egypt"], ["MED", "BLACK"]),
        new("persia", "Persia and Mesopotamia", "old", ["anatolia", "arabia", "central_asia", "india_north", "steppe"], ["GULF", "INDIAN"]),
        new("arabia", "Arabia", "old", ["anatolia", "persia", "egypt", "horn_africa", "india_north"], ["RED", "GULF", "INDIAN"]),
        new("egypt", "Egypt and Nubia", "old", ["anatolia", "arabia", "maghreb", "horn_africa", "sahel"], ["MED", "RED"]),
        new("maghreb", "The Maghreb", "old", ["europe_west", "europe_central", "egypt", "sahel", "atlantic_islands"], ["MED", "ATL"]),
        new("sahel", "The Sahel and Sudan", "old", ["maghreb", "egypt", "guinea", "central_africa", "horn_africa"], []),
        new("guinea", "The Guinea Coast", "old", ["sahel", "central_africa", "atlantic_islands"], ["ATL"]),
        new("horn_africa", "Ethiopia and the Horn", "old", ["egypt", "arabia", "sahel", "east_africa"], ["RED", "INDIAN"]),
        new("east_africa", "The Swahili Coast and Great Lakes", "old", ["horn_africa", "central_africa", "southern_africa", "india_south", "arabia"], ["INDIAN"]),
        new("central_africa", "Central Africa", "old", ["sahel", "guinea", "east_africa", "southern_africa"], ["ATL"]),
        new("southern_africa", "Southern Africa", "old", ["central_africa", "east_africa"], ["ATL", "INDIAN"]),
        new("atlantic_islands", "The Atlantic Islands", "old", ["europe_west", "maghreb", "guinea"], ["ATL"]),
        new("north_atlantic", "Iceland and Greenland", "old", ["europe_north", "north_america_north"], ["ATL"]),
        new("steppe", "The Great Steppe", "old", ["europe_east", "balkans", "anatolia", "persia", "central_asia", "siberia", "mongolia"], ["BLACK"]),
        new("central_asia", "Transoxiana and Afghanistan", "old", ["steppe", "persia", "india_north", "tibet", "mongolia", "china"], []),
        new("india_north", "Hindustan", "old", ["persia", "central_asia", "tibet", "india_south", "southeast_asia", "arabia"], ["INDIAN"]),
        new("india_south", "The Deccan and Ceylon", "old", ["india_north", "east_africa", "southeast_asia", "indies"], ["INDIAN"]),
        new("tibet", "Tibet and the Himalaya", "old", ["central_asia", "india_north", "china", "mongolia"], []),
        new("china", "China", "old", ["tibet", "mongolia", "korea_japan", "southeast_asia", "central_asia"], ["WPAC"]),
        new("mongolia", "Mongolia and Manchuria", "old", ["china", "steppe", "siberia", "korea_japan", "central_asia", "tibet"], ["WPAC"]),
        new("korea_japan", "Korea and Japan", "old", ["china", "mongolia"], ["WPAC"]),
        new("siberia", "Siberia", "old", ["europe_east", "steppe", "mongolia", "north_america_north"], []),
        new("southeast_asia", "Mainland Southeast Asia", "old", ["china", "india_north", "india_south", "indies"], ["INDIAN", "WPAC"]),
        new("indies", "The Spice Islands and Philippines", "old", ["southeast_asia", "india_south", "china", "australia", "oceania"], ["INDIAN", "WPAC"]),
        new("australia", "Australia", "far", ["indies", "oceania"], ["INDIAN", "WPAC"]),
        new("oceania", "Oceania", "far", ["indies", "australia", "south_america_west"], ["WPAC", "EPAC"]),
        new("north_america_north", "The Far North of America", "new", ["north_atlantic", "north_america_east", "north_america_west", "siberia"], ["ATL", "EPAC"]),
        new("north_america_east", "Eastern Woodlands", "new", ["north_america_north", "north_america_west", "caribbean", "mesoamerica"], ["ATL"]),
        new("north_america_west", "The Great Plains and the West", "new", ["north_america_north", "north_america_east", "mesoamerica"], ["EPAC"]),
        new("mesoamerica", "Mesoamerica", "new", ["north_america_east", "north_america_west", "caribbean", "south_america_west"], ["ATL", "EPAC"]),
        new("caribbean", "The Caribbean", "new", ["north_america_east", "mesoamerica", "south_america_east"], ["ATL"]),
        new("south_america_west", "The Andes", "new", ["mesoamerica", "south_america_east", "south_america_south", "oceania"], ["EPAC"]),
        new("south_america_east", "Amazonia and Brazil", "new", ["caribbean", "south_america_west", "south_america_south"], ["ATL"]),
        new("south_america_south", "The Pampas and Patagonia", "new", ["south_america_west", "south_america_east"], ["ATL", "EPAC"]),
    ];

    private static readonly Dictionary<string, Region> ById = Regions.ToDictionary(r => r.Id);
    public static Region? Find(string id) => ById.GetValueOrDefault(id);
    public static string NameOf(string id) => ById.TryGetValue(id, out var r) ? r.Name : id;

    private static readonly Dictionary<string, string> ByCountry = new()
    {
        // Western Europe
        ["PRT"] = "europe_west", ["ESP"] = "europe_west", ["FRA"] = "europe_west", ["GBR"] = "europe_west", ["IRL"] = "europe_west",
        ["BEL"] = "europe_west", ["NLD"] = "europe_west", ["LUX"] = "europe_west", ["AND"] = "europe_west",
        // Central Europe and Italy
        ["DEU"] = "europe_central", ["AUT"] = "europe_central", ["CHE"] = "europe_central", ["LIE"] = "europe_central", ["ITA"] = "europe_central",
        ["CZE"] = "europe_central", ["SVK"] = "europe_central", ["HUN"] = "europe_central", ["SVN"] = "europe_central", ["MLT"] = "europe_central",
        ["HRV"] = "europe_central", ["POL"] = "europe_central",
        // North
        ["DNK"] = "europe_north", ["NOR"] = "europe_north", ["SWE"] = "europe_north", ["FIN"] = "europe_north", ["ISL"] = "north_atlantic",
        // East
        ["EST"] = "europe_east", ["LVA"] = "europe_east", ["LTU"] = "europe_east", ["BLR"] = "europe_east", ["UKR"] = "europe_east", ["MDA"] = "europe_east",
        // Balkans
        ["ROU"] = "balkans", ["BGR"] = "balkans", ["SRB"] = "balkans", ["BIH"] = "balkans", ["MNE"] = "balkans", ["ALB"] = "balkans",
        ["MKD"] = "balkans", ["KOS"] = "balkans", ["GRC"] = "balkans", ["CYP"] = "anatolia", ["CYN"] = "anatolia",
        // Anatolia, Levant, Caucasus
        ["TUR"] = "anatolia", ["SYR"] = "anatolia", ["LBN"] = "anatolia", ["ISR"] = "anatolia", ["PSE"] = "anatolia", ["JOR"] = "anatolia",
        ["GEO"] = "anatolia", ["ARM"] = "anatolia", ["AZE"] = "anatolia",
        // Persia, Arabia
        ["IRN"] = "persia", ["IRQ"] = "persia", ["KWT"] = "arabia", ["SAU"] = "arabia", ["YEM"] = "arabia", ["OMN"] = "arabia",
        ["ARE"] = "arabia", ["QAT"] = "arabia", ["BHR"] = "arabia",
        // Africa
        ["EGY"] = "egypt", ["SDN"] = "egypt", ["LBY"] = "maghreb", ["TUN"] = "maghreb", ["DZA"] = "maghreb", ["MAR"] = "maghreb",
        ["MRT"] = "sahel", ["MLI"] = "sahel", ["NER"] = "sahel", ["TCD"] = "sahel", ["BFA"] = "sahel", ["SEN"] = "guinea", ["GMB"] = "guinea",
        ["GNB"] = "guinea", ["GIN"] = "guinea", ["SLE"] = "guinea", ["LBR"] = "guinea", ["CIV"] = "guinea", ["GHA"] = "guinea", ["TGO"] = "guinea",
        ["BEN"] = "guinea", ["NGA"] = "guinea", ["CPV"] = "atlantic_islands", ["STP"] = "central_africa", ["GNQ"] = "central_africa",
        ["CMR"] = "central_africa", ["CAF"] = "central_africa", ["GAB"] = "central_africa", ["COG"] = "central_africa", ["COD"] = "central_africa",
        ["AGO"] = "central_africa", ["SSD"] = "sahel", ["ETH"] = "horn_africa", ["ERI"] = "horn_africa", ["DJI"] = "horn_africa", ["SOM"] = "horn_africa",
        ["SOL"] = "horn_africa", ["KEN"] = "east_africa", ["UGA"] = "east_africa", ["RWA"] = "east_africa", ["BDI"] = "east_africa", ["TZA"] = "east_africa",
        ["MOZ"] = "east_africa", ["MWI"] = "east_africa", ["MDG"] = "east_africa", ["COM"] = "east_africa", ["SYC"] = "east_africa", ["MUS"] = "east_africa",
        ["ZMB"] = "southern_africa", ["ZWE"] = "southern_africa", ["BWA"] = "southern_africa", ["NAM"] = "southern_africa", ["ZAF"] = "southern_africa",
        ["LSO"] = "southern_africa", ["SWZ"] = "southern_africa",
        // Asia
        ["KAZ"] = "steppe", ["UZB"] = "central_asia", ["TKM"] = "central_asia", ["TJK"] = "central_asia", ["KGZ"] = "central_asia", ["AFG"] = "central_asia",
        ["PAK"] = "india_north", ["IND"] = "india_north", ["NPL"] = "india_north", ["BTN"] = "tibet", ["BGD"] = "india_north", ["LKA"] = "india_south",
        ["CHN"] = "china", ["TWN"] = "china", ["MNG"] = "mongolia", ["PRK"] = "korea_japan", ["KOR"] = "korea_japan", ["JPN"] = "korea_japan",
        ["MMR"] = "southeast_asia", ["THA"] = "southeast_asia", ["LAO"] = "southeast_asia", ["KHM"] = "southeast_asia", ["VNM"] = "southeast_asia",
        ["MYS"] = "southeast_asia", ["SGP"] = "southeast_asia", ["IDN"] = "indies", ["BRN"] = "indies", ["PHL"] = "indies", ["TLS"] = "indies",
        ["PNG"] = "indies",
        // Oceania
        ["AUS"] = "australia", ["NZL"] = "oceania", ["FJI"] = "oceania", ["SLB"] = "oceania", ["VUT"] = "oceania", ["WSM"] = "oceania", ["TON"] = "oceania",
        ["KIR"] = "oceania", ["FSM"] = "oceania", ["PLW"] = "oceania", ["NRU"] = "oceania",
        // Americas
        ["MEX"] = "mesoamerica", ["GTM"] = "mesoamerica", ["BLZ"] = "mesoamerica", ["SLV"] = "mesoamerica", ["HND"] = "mesoamerica",
        ["NIC"] = "mesoamerica", ["CRI"] = "mesoamerica", ["PAN"] = "mesoamerica", ["CUB"] = "caribbean", ["JAM"] = "caribbean", ["HTI"] = "caribbean",
        ["DOM"] = "caribbean", ["BHS"] = "caribbean", ["TTO"] = "caribbean", ["BRB"] = "caribbean", ["LCA"] = "caribbean", ["VCT"] = "caribbean",
        ["GRD"] = "caribbean", ["DMA"] = "caribbean", ["ATG"] = "caribbean", ["KNA"] = "caribbean", ["COL"] = "south_america_west",
        ["VEN"] = "south_america_east", ["GUY"] = "south_america_east", ["SUR"] = "south_america_east", ["ECU"] = "south_america_west",
        ["PER"] = "south_america_west", ["BOL"] = "south_america_west", ["BRA"] = "south_america_east", ["PRY"] = "south_america_south",
        ["URY"] = "south_america_south", ["ARG"] = "south_america_south", ["CHL"] = "south_america_west",
    };

    /// <summary>Region for a province, from its id (modern country prefix) and centroid.</summary>
    public static string RegionOf(string provinceId, double lon, double lat)
    {
        var cc = provinceId.Split('-')[0];
        switch (cc)
        {
            case "RUS":
                if (lon < 40 && lat > 44) return "europe_east";
                if (lon < 50 && lat <= 48) return "anatolia";
                if (lon < 60) return lat < 54 ? "steppe" : "europe_east";
                return lat < 56 && lon < 90 ? "steppe" : "siberia";
            case "CHN":
                if (lon < 80 || lon < 96 && lat > 36) return "central_asia";
                if (lat < 36.5 && lon < 99 && lat > 27 || lon < 92) return "tibet";
                if (lat > 41 || lon > 120 && lat > 39) return "mongolia";
                return "china";
            case "USA":
                if (lat > 50 && lon < -130) return "north_america_north";
                if (lon < -160) return "oceania"; // Hawaii
                if (lat < 26 && lon > -82) return "caribbean";
                return lon < -100 ? "north_america_west" : "north_america_east";
            case "CAN":
                if (lat > 58) return "north_america_north";
                return lon < -100 ? "north_america_west" : lat > 52 ? "north_america_north" : "north_america_east";
            case "DNK":
                return lon < -10 ? "north_atlantic" : "europe_north";
            case "ESP":
            case "PRT":
                return lon < -12 ? "atlantic_islands" : "europe_west";
            case "FRA":
                if (lon < -30) return lat > 0 ? "caribbean" : "south_america_east";
                if (lon > 40 && lat < 0) return "east_africa";
                return lon > 140 ? "oceania" : "europe_west";
            case "NLD":
                return lon < -30 ? "caribbean" : "europe_west";
            case "GBR":
                return lon < -30 ? "caribbean" : "europe_west";
            case "IDN":
                return lon > 140 ? "indies" : "indies";
            case "IND":
                return lat < 21 ? "india_south" : "india_north";
            case "IRN":
                return lon > 59 ? "central_asia" : "persia";
            case "KAZ":
                return lat < 44 && lon > 66 ? "central_asia" : "steppe";
            case "EGY":
                return "egypt";
            case "SDN":
                return lat < 13 ? "sahel" : "egypt";
            case "MAR":
            case "DZA":
            case "LBY":
                return lat < 26 ? "sahel" : "maghreb";
            case "TCD":
            case "NER":
            case "MLI":
                return "sahel";
            case "CHL":
                return lat < -38 ? "south_america_south" : "south_america_west";
            case "ARG":
                return lat > -27 && lon < -64 ? "south_america_west" : "south_america_south";
            case "BRA":
                return "south_america_east";
            case "BOL":
                return lon > -64 && lat > -17 ? "south_america_east" : "south_america_west";
            case "COL":
                return lon > -73 && lat < 4 ? "south_america_east" : "south_america_west";
            case "MEX":
                return lat > 25 && lon < -100 ? "north_america_west" : lat > 26 ? "north_america_west" : "mesoamerica";
            case "PNG":
                return "indies";
            case "MYS":
                return lon > 109 ? "indies" : "southeast_asia";
            case "ECU":
                return lon < -85 ? "oceania" : "south_america_west";
            case "AUS":
                return lon > 155 || lat < -40 && lon > 150 ? "oceania" : "australia";
            case "NZL":
                return "oceania";
        }
        return ByCountry.GetValueOrDefault(cc, lat > 0 ? "europe_central" : "central_africa");
    }

    /// <summary>What a realm knows of the world in 1400, by its technology group and home regions.</summary>
    public static HashSet<string> StartingKnowledge(string techGroup, IEnumerable<string> home)
    {
        var known = new HashSet<string>(home);
        string[] extra = techGroup switch
        {
            "western" or "eastern" => ["europe_west", "europe_central", "europe_north", "europe_east", "balkans", "anatolia", "maghreb", "egypt", "persia", "arabia", "steppe", "atlantic_islands"],
            "muslim" => ["europe_west", "europe_central", "balkans", "anatolia", "persia", "arabia", "egypt", "maghreb", "sahel", "horn_africa", "east_africa", "central_asia", "india_north", "india_south", "steppe", "southeast_asia", "indies"],
            "nomad" => ["steppe", "central_asia", "persia", "anatolia", "europe_east", "mongolia", "china", "india_north", "tibet", "siberia"],
            "indian" => ["india_north", "india_south", "persia", "arabia", "central_asia", "tibet", "southeast_asia", "indies", "east_africa", "china"],
            "chinese" => ["china", "mongolia", "korea_japan", "southeast_asia", "tibet", "central_asia", "indies", "india_south", "india_north"],
            "sub_saharan" => [],
            _ => [],
        };
        known.UnionWith(extra);
        // Everyone knows the regions next door.
        foreach (var r in home.ToList()) if (Find(r) is { } reg) known.UnionWith(reg.Neighbors.Where(n => Find(n)?.World == reg.World));
        return known;
    }

    /// <summary>Ocean routes that must be discovered before trade and fleets can use them.</summary>
    public static readonly (string Id, string Name, string Lane)[] OceanRoutes =
    [
        ("cape_route", "the sea route around Africa", "ATL|INDIAN"),
        ("atlantic_crossing", "the crossing of the Ocean Sea to the west", "ATL|NEW"),
        ("pacific_crossing", "the crossing of the great southern ocean", "WPAC|EPAC"),
    ];
}
