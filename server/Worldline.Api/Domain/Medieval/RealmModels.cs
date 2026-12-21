namespace Worldline.Api.Domain;

/// <summary>Everything a medieval realm has that a modern state does not.</summary>
public sealed class RealmState
{
    public string Short { get; set; } = "";
    public string Religion { get; set; } = "";
    public string Culture { get; set; } = "";
    /// <summary>western | eastern | muslim | indian | chinese | nomad | sub_saharan | mesoamerican | andean | north_american | oceanic</summary>
    public string TechGroup { get; set; } = "";
    public string Dynasty { get; set; } = "";
    /// <summary>1 great power, 2 regional power, 3 minor.</summary>
    public int Rank { get; set; } = 3;
    /// <summary>Realm code of the liege this realm owes fealty or tribute to ("" = independent).</summary>
    public string Liege { get; set; } = "";
    /// <summary>vassal | tributary | union: how tightly the liege holds it.</summary>
    public string Bond { get; set; } = "";
    /// <summary>Loyalty to the liege, 0-100 (vassals only).</summary>
    public double Fealty { get; set; } = 60;
    /// <summary>Member state of the Holy Roman Empire.</summary>
    public bool Hre { get; set; }
    /// <summary>How firmly the ruler's right to rule is accepted, 0-100. Low legitimacy breeds pretenders and revolts.</summary>
    public double Legitimacy { get; set; } = 70;
    /// <summary>Renown among other rulers, -100..100. Victories, crusades, great works raise it.</summary>
    public double Prestige { get; set; }
    /// <summary>Crown authority over the great lords, 0-100: more tax and levies, more noble resentment.</summary>
    public double Authority { get; set; } = 45;
    public Dictionary<string, Estate> Estates { get; set; } = [];
    /// <summary>World regions this realm knows; the rest of the map is terra incognita to it.</summary>
    public List<string> Known { get; set; } = [];
    /// <summary>Settlers available to found and grow colonies (thousands).</summary>
    public double Colonists { get; set; }
    public bool Excommunicated { get; set; }
    /// <summary>Levies currently called up (expensive, hurt the harvest, but multiply manpower).</summary>
    public bool LeviesRaised { get; set; }
    public int LeviesSince { get; set; }
    /// <summary>Months of a regency (child ruler); the council rules meanwhile.</summary>
    public int Regency { get; set; }
    /// <summary>Realm code whose ruler holds a claim on this realm's throne ("" = none).</summary>
    public string Claimant { get; set; } = "";
    public int LastSuccessionTurn { get; set; }
}

public sealed class Estate
{
    /// <summary>nobility | clergy | burghers</summary>
    public string Id { get; set; } = "";
    /// <summary>0-100. Below 30 they obstruct; below 15 they revolt.</summary>
    public double Loyalty { get; set; } = 55;
    /// <summary>0-100. Share of power in the realm; more influence = more say and bigger reactions.</summary>
    public double Influence { get; set; } = 33;
    public List<string> Privileges { get; set; } = [];
}

/// <summary>World-level medieval institutions and discoveries.</summary>
public sealed class Christendom
{
    /// <summary>Realm of the Holy Roman Emperor (or King of the Romans).</summary>
    public string Emperor { get; set; } = "";
    /// <summary>Realm holding Rome and the Papacy.</summary>
    public string Papacy { get; set; } = "";
    /// <summary>A rival pope's seat during a schism ("" = none).</summary>
    public string Antipope { get; set; } = "";
    public int SchismEndsTurn { get; set; }
    public Crusade? Crusade { get; set; }
    /// <summary>Ocean routes and coasts found by explorers, in order.</summary>
    public List<Discovery> Discoveries { get; set; } = [];
}

public sealed class Crusade
{
    /// <summary>crusade | jihad | holy_war</summary>
    public string Kind { get; set; } = "crusade";
    public string CalledBy { get; set; } = "";
    public string Target { get; set; } = "";
    public string Religion { get; set; } = "";
    public int StartTurn { get; set; }
    public int EndTurn { get; set; }
    public List<string> Joined { get; set; } = [];
}

public sealed class Discovery
{
    /// <summary>A region id or an ocean route id (cape_route, atlantic_crossing, pacific_crossing).</summary>
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string By { get; set; } = "";
    public int Turn { get; set; }
    public string Date { get; set; } = "";
}

/// <summary>A settlement growing in land that was native or empty.</summary>
public sealed class Colony
{
    public string Province { get; set; } = "";
    public string Owner { get; set; } = "";
    /// <summary>Settlers living there, thousands.</summary>
    public double Settlers { get; set; }
    /// <summary>0-100: at 100 the colony becomes a full province of its owner.</summary>
    public double Progress { get; set; }
    public int FoundedTurn { get; set; }
    public string Name { get; set; } = "";
}

/// <summary>A voyage or overland journey into the unknown.</summary>
public sealed class Expedition
{
    public string Id { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Leader { get; set; } = "";
    /// <summary>Region the expedition is trying to reach.</summary>
    public string Target { get; set; } = "";
    public string From { get; set; } = "";
    public bool BySea { get; set; }
    public int Ships { get; set; }
    public double Men { get; set; }
    public double Funding { get; set; }
    public int Months { get; set; }
    /// <summary>Months needed at the start; luck and technology change it.</summary>
    public int Needed { get; set; }
    /// <summary>sailing | returned | lost | found</summary>
    public string Status { get; set; } = "sailing";
    public string Result { get; set; } = "";
    public int StartTurn { get; set; }
}
