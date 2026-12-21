using System.Text.Json;

namespace Worldline.Api.Domain;

/// <summary>Loads scenario seed files and turns them into a fresh <see cref="GameState"/>.</summary>
public sealed class ScenarioService
{
    private readonly Dictionary<string, ScenarioFile> _scenarios = new(StringComparer.OrdinalIgnoreCase);

    public ScenarioService(IWebHostEnvironment env)
    {
        var dir = Path.Combine(env.ContentRootPath, "Data");
        foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
        {
            var s = JsonSerializer.Deserialize<ScenarioFile>(File.ReadAllText(file), Json.Options);
            if (s != null) _scenarios[s.Id] = s;
        }
    }

    public IEnumerable<ScenarioFile> All => _scenarios.Values;
    public ScenarioFile? Get(string id) => _scenarios.GetValueOrDefault(id);

    public GameState NewGame(ScenarioFile s, string playerNation, string provider)
    {
        var g = new GameState
        {
            Id = Guid.NewGuid().ToString("n")[..12],
            ScenarioId = s.Id,
            PlayerNation = playerNation,
            Provider = provider,
            Year = s.StartYear,
            Month = s.StartMonth,
            MapVersion = s.MapVersion,
            Era = s.Era,
            MapFile = s.MapFile,
        };
        var medieval = g.IsMedieval();
        var rng = new Random(s.Id.GetHashCode() ^ playerNation.GetHashCode());

        foreach (var p in s.Provinces)
        {
            g.Provinces[p.Id] = new Province
            {
                Id = p.Id, Name = p.Name, Owner = p.Owner, Controller = p.Owner,
                Lon = p.Lon, Lat = p.Lat, Terrain = p.Terrain, Resource = p.Resource,
                Coastal = p.Coastal, IsCapital = p.IsCapital, Population = p.Population,
                Development = p.Development, Industry = p.Industry,
                Fort = p.IsCapital ? 2 : p.Terrain == "mountains" ? 1 : 0,
                Unrest = Math.Round(rng.NextDouble() * 12, 1),
                Neighbors = p.Neighbors, SeaNeighbors = p.SeaNeighbors,
                Religion = p.Religion, Culture = p.Culture, NativePeople = p.NativePeople, Natives = p.Natives,
                Region = medieval ? (string.IsNullOrEmpty(p.Region) ? Geography.RegionOf(p.Id, p.Lon, p.Lat) : p.Region) : "",
                NativeHostility = p.Natives > 0 ? 15 + rng.Next(0, 30) : 0,
            };
        }

        foreach (var sn in s.Nations)
        {
            var n = new Nation
            {
                Code = sn.Code, Name = sn.Name, Color = sn.Color, Government = sn.Government,
                CapitalProvince = sn.CapitalProvince, Population = sn.Population,
                MilitaryQuality = sn.Quality, Gdp = sn.Gdp,
                AnnualGrowth = 2.5,
                Stability = Math.Clamp(55 + Math.Log10(sn.Gdp / Math.Max(sn.Population, 0.01) + 1) * 8 + rng.Next(-8, 8), 20, 90),
                WarSupport = 35 + rng.Next(0, 20),
                TaxRate = medieval ? 0.1 : 0.25,
                Era = g.Era,
            };
            if (medieval)
            {
                n.Stability = Math.Clamp(50 + rng.Next(-10, 12), 25, 75);
                n.AnnualGrowth = 0.3;
                n.Goals = sn.Goals;
                n.Realm = new RealmState
                {
                    Short = sn.Short, Religion = sn.Religion, Culture = sn.Culture, TechGroup = sn.TechGroup, Dynasty = sn.Dynasty,
                    Rank = sn.Rank, Hre = sn.Hre, Liege = sn.Overlord, Bond = sn.Overlord != "" ? "vassal" : "", Fealty = 55 + rng.Next(0, 25),
                    Legitimacy = 60 + rng.Next(0, 25), Prestige = sn.Rank == 1 ? 20 : sn.Rank == 2 ? 8 : 0,
                };
                if (!string.IsNullOrWhiteSpace(sn.Ruler?.Title)) MedievalRules.RulerTitles[sn.Code] = sn.Ruler!.Title;
            }
            n.ManpowerCap = Math.Round(sn.Population * 1000 * (medieval ? 0.01 : 0.012), 1); // share of population, in thousands
            n.Manpower = Math.Max(0, n.ManpowerCap - sn.Military * 0.3);
            g.Nations[n.Code] = n;

            // Normalise province output so the nation's GDP matches the seed.
            var raw = g.ProvincesOf(n.Code).Sum(p => Engine.RawOutput(p, n));
            n.Productivity = raw > 0 ? sn.Gdp / raw : 1;
            foreach (var p in g.ProvincesOf(n.Code)) p.Gdp = Engine.RawOutput(p, n) * n.Productivity;

            // Balanced-ish starting budget: civil spending absorbs what the military does not.
            var monthly = sn.Gdp / 12;
            var mil = Engine.UpkeepPerThousand(n) * sn.Military;
            n.CivilSpending = Math.Max(0.05, n.TaxRate - mil / Math.Max(monthly, 0.001) - 0.004);
            n.Treasury = Math.Round(sn.Gdp * (medieval ? 0.05 : 0.02), 2);
            n.Debt = Math.Round(sn.Gdp * (medieval ? rng.NextDouble() * 0.15 : 0.3 + rng.NextDouble() * 0.6), 1);

            CreateStartingArmies(g, n, sn.Military, rng);
        }

        g.Attach();
        if (medieval) { MedievalStart.Seed(g, s, rng); }
        else SeedDiplomacy(g);
        Characters.Ensure(g);
        Engine.RecalculateEconomy(g);
        Engine.EnsureSystems(g);
        Trade.Prepare(g);
        Engine.RecalculateEconomy(g);
        foreach (var n in g.Nations.Values)
        {
            var monthly = Math.Max(n.Gdp / 12, 0.001);
            var b = Engine.ProjectBudget(g, n);
            n.CivilSpending = Math.Round(Math.Clamp((b.Revenue + b.Trade - b.Military - b.Interest - b.Policies - b.Research) / monthly - 0.004, 0.05, 0.5), 4);
        }
        Engine.RecalculateEconomy(g);
        return g;
    }

    private static void CreateStartingArmies(GameState g, Nation n, double military, Random rng)
    {
        if (military < 1) return;
        var count = n.IsMedieval() ? (int)Math.Clamp(Math.Ceiling(military / 25), 1, 4) : (int)Math.Clamp(Math.Ceiling(military / 180), 1, 6);
        var owned = g.ProvincesOf(n.Code).ToList();
        if (owned.Count == 0) return;
        var border = owned
            .Where(p => p.Neighbors.Any(id => g.Provinces.TryGetValue(id, out var q) && q.Owner != n.Code))
            .OrderBy(_ => rng.Next()).ToList();
        var cap = n.CapitalProvince ?? owned[0].Id;
        for (var i = 0; i < count; i++)
        {
            var loc = i == 0 || border.Count == 0 ? cap : border[(i - 1) % border.Count].Id;
            g.Armies.Add(new Army
            {
                Id = $"A{g.NextArmyId++}",
                Name = n.IsMedieval() ? (i == 0 ? "Royal Host" : $"Host of {g.Provinces[loc].Name}") : $"{World.Ordinal(i + 1)} Army",
                Owner = n.Code,
                Province = loc,
                Strength = Math.Round(military / count, 1),
            });
        }
    }

    // A light-touch starting web of real-world blocs so the world does not begin as a blank slate.
    private static void SeedDiplomacy(GameState g)
    {
        string[] nato = ["USA", "CAN", "GBR", "FRA", "DEU", "ITA", "ESP", "PRT", "NLD", "BEL", "NOR", "DNK", "POL", "CZE", "SVK", "HUN",
            "ROU", "BGR", "GRC", "TUR", "LTU", "LVA", "EST", "FIN", "SWE", "HRV", "SVN", "ALB", "MNE", "NMA", "LUX", "ISL"];
        string[] eu = ["FRA", "DEU", "ITA", "ESP", "PRT", "NLD", "BEL", "DNK", "POL", "CZE", "SVK", "HUN", "ROU", "BGR", "GRC", "LTU",
            "LVA", "EST", "FIN", "SWE", "HRV", "SVN", "AUT", "IRL", "LUX", "CYP", "MLT"];
        string[] csto = ["RUS", "BLR", "KAZ", "KGZ", "TAJ", "ARM"];
        string[][] partners = [["USA", "JPN"], ["USA", "KOR"], ["USA", "AUS"], ["USA", "PHL"], ["AUS", "NZL"], ["USA", "ISR"],
            ["CHN", "PRK"], ["RUS", "PRK"], ["SAU", "ARE"], ["SAU", "BHR"]];

        void Ally(string a, string b, int turn = 0)
        {
            if (a == b || !g.Nations.ContainsKey(a) || !g.Nations.ContainsKey(b) || g.HasTreaty("alliance", a, b)) return;
            g.Treaties.Add(new Treaty { Type = "alliance", A = a, B = b, StartTurn = turn });
            g.AddOpinion(a, b, 50);
        }
        void Trade(string a, string b)
        {
            if (a == b || !g.Nations.ContainsKey(a) || !g.Nations.ContainsKey(b) || g.HasTreaty("trade", a, b)) return;
            g.Treaties.Add(new Treaty { Type = "trade", A = a, B = b, Value = 0.4 });
            g.AddOpinion(a, b, 20);
        }

        // Alliances form a hub around the bloc leader rather than an all-pairs mesh.
        foreach (var m in nato) Ally("USA", m);
        foreach (var m in csto) Ally("RUS", m);
        foreach (var p in partners) Ally(p[0], p[1]);
        for (var i = 0; i < eu.Length; i++) for (var j = i + 1; j < eu.Length; j++) Trade(eu[i], eu[j]);
        foreach (var (a, b) in new[] { ("USA", "CHN"), ("USA", "MEX"), ("USA", "CAN"), ("CHN", "AUS"), ("CHN", "BRA"), ("CHN", "KOR"), ("JPN", "CHN"), ("IND", "USA") })
            Trade(a, b);

        foreach (var (a, b, v) in new[] { ("USA", "RUS", -60), ("USA", "CHN", -25), ("USA", "IRN", -75), ("ISR", "IRN", -90), ("IND", "PAK", -70),
                     ("KOR", "PRK", -80), ("CHN", "TWN", -70), ("RUS", "UKR", -95), ("SAU", "IRN", -40), ("GRC", "TUR", -15),
                     ("ARM", "AZE", -55), ("USA", "PRK", -85), ("JPN", "PRK", -70), ("CHN", "IND", -20), ("RUS", "CHN", 35), ("UKR", "POL", 45),
                     ("USA", "UKR", 35), ("GBR", "UKR", 50), ("USA", "TWN", 30), ("USA", "CUB", -45), ("USA", "VEN", -55) })
            if (g.Nations.ContainsKey(a) && g.Nations.ContainsKey(b)) g.AddOpinion(a, b, v);

        if (g.Nations.ContainsKey("RUS") && g.Nations.ContainsKey("UKR"))
        {
            g.Wars.Add(new War
            {
                Id = $"W{g.NextWarId++}", Name = "Russo-Ukrainian War",
                Attackers = ["RUS"], Defenders = ["UKR"], StartTurn = 0, WarScore = 12,
                Goal = "Russian territorial claims in eastern Ukraine",
            });
            // Represent the existing front line: Russian-held Crimea and the eastern oblasts.
            string[] held = ["crimea", "sevastopol", "donets", "luhans", "lugans"];
            var occupied = g.ProvincesOf("UKR").Where(p => held.Any(h => p.Name.Contains(h, StringComparison.OrdinalIgnoreCase))).ToList();
            if (occupied.Count == 0) occupied = g.ProvincesOf("UKR").OrderByDescending(p => p.Lon).Take(2).ToList();
            foreach (var p in occupied) p.Controller = "RUS";
            // Armies start on their own side of the front, and Russia garrisons what it holds.
            foreach (var a in g.Armies.Where(a => a.Owner == "UKR" && occupied.Any(p => p.Id == a.Province)))
            {
                var safe = g.Provinces[a.Province].Neighbors.Select(id => g.Provinces[id]).FirstOrDefault(p => p.Controller == "UKR");
                a.Province = safe?.Id ?? g.Nations["UKR"].CapitalProvince ?? a.Province;
            }
            foreach (var a in g.Armies.Where(a => a.Owner == "RUS" && g.Provinces[a.Province].Controller == "UKR"))
                a.Province = occupied[0].Id;
            var garrisons = g.Armies.Where(a => a.Owner == "RUS").OrderByDescending(a => a.Strength).Skip(1).Take(occupied.Count).ToList();
            for (var i = 0; i < garrisons.Count; i++) garrisons[i].Province = occupied[i].Id;
            g.Treaties.Add(new Treaty { Type = "sanctions", A = "USA", B = "RUS" });
            g.Treaties.Add(new Treaty { Type = "sanctions", A = "GBR", B = "RUS" });
        }

        g.Nations.Values.ToList().ForEach(n => n.Goals = DefaultGoal(n));
    }

    private static string DefaultGoal(Nation n) => n.Code switch
    {
        "USA" => "Preserve global primacy, contain China, keep NATO cohesive.",
        "CHN" => "Grow economically, reunify with Taiwan, expand influence in Asia.",
        "RUS" => "Win in Ukraine, split Western unity, restore sphere of influence.",
        "UKR" => "Survive, liberate occupied territory, join Western institutions.",
        "IND" => "Rise as a great power while staying non-aligned.",
        "IRN" => "Survive sanctions, project influence via proxies.",
        "ISR" => "Neutralise regional threats, keep US backing.",
        "TWN" => "Deter China, keep the status quo.",
        "PRK" => "Regime survival through nuclear deterrence.",
        _ => "Grow the economy and keep the government stable.",
    };
}
