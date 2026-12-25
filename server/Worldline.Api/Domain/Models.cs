namespace Worldline.Api.Domain;

// ---------- Scenario files (read-only seed data produced by tools/build-map.mjs) ----------

public sealed class ScenarioFile
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int StartYear { get; set; }
    public int StartMonth { get; set; }
    /// <summary>Bumped when province geometry changes; saves on another version cannot load.</summary>
    public int MapVersion { get; set; } = 1;
    /// <summary>modern | medieval: which systems and catalogues the game uses.</summary>
    public string Era { get; set; } = Domain.Era.Modern;
    /// <summary>Map geometry the client loads, under /map/.</summary>
    public string MapFile { get; set; } = "world.json";
    /// <summary>Realm code of the Holy Roman Emperor (medieval), if any.</summary>
    public string Emperor { get; set; } = "";
    public List<ScenarioNation> Nations { get; set; } = [];
    public List<ScenarioProvince> Provinces { get; set; } = [];
}

public sealed class ScenarioNation
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public double Population { get; set; }
    public double Gdp { get; set; }
    public string Government { get; set; } = "";
    public double Military { get; set; }
    public double Quality { get; set; }
    public string Color { get; set; } = "";
    public string? CapitalProvince { get; set; }
    // Medieval realms
    public string Short { get; set; } = "";
    public string Religion { get; set; } = "";
    public string Culture { get; set; } = "";
    public string TechGroup { get; set; } = "";
    public string Overlord { get; set; } = "";
    public bool Hre { get; set; }
    public string Dynasty { get; set; } = "";
    public ScenarioPerson? Ruler { get; set; }
    public ScenarioPerson? Heir { get; set; }
    public int Navy { get; set; }
    public int Rank { get; set; } = 3;
    public string Goals { get; set; } = "";
    public string Description { get; set; } = "";
}

public sealed class ScenarioPerson
{
    public string Name { get; set; } = "";
    public int Born { get; set; }
    public bool Female { get; set; }
    public string Title { get; set; } = "";
    public string Relation { get; set; } = "";
    public bool Legendary { get; set; }
}

public sealed class ScenarioProvince
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Owner { get; set; } = "";
    public double Lon { get; set; }
    public double Lat { get; set; }
    public double Area { get; set; }
    public string Terrain { get; set; } = "plains";
    public string Resource { get; set; } = "none";
    public bool Coastal { get; set; }
    public bool IsCapital { get; set; }
    public double Population { get; set; }
    public int Development { get; set; }
    public int Industry { get; set; }
    public List<string> Neighbors { get; set; } = [];
    public List<string> SeaNeighbors { get; set; } = [];
    // Medieval
    public string Religion { get; set; } = "";
    public string Culture { get; set; } = "";
    public string NativePeople { get; set; } = "";
    /// <summary>Native population in thousands (unowned land).</summary>
    public double Natives { get; set; }
    public string Region { get; set; } = "";
}

// ---------- Live game state ----------

public sealed class GameState
{
    public string Id { get; set; } = "";
    public string ScenarioId { get; set; } = "";
    public int MapVersion { get; set; } = 1;
    public string Era { get; set; } = Domain.Era.Modern;
    public string MapFile { get; set; } = "world.json";
    /// <summary>Medieval: the Holy Roman Emperor's realm, the Pope's seat, and world discoveries.</summary>
    public Christendom Church { get; set; } = new();
    public List<Colony> Colonies { get; set; } = [];
    public List<Expedition> Expeditions { get; set; } = [];
    public int NextExpeditionId { get; set; } = 1;
    public string PlayerNation { get; set; } = "";
    /// <summary>The name the human player plays as, and their character (the head of their nation).</summary>
    public string PlayerName { get; set; } = "";
    public string PlayerCharacterId { get; set; } = "";
    /// <summary>The player's former leader after a coup, while loyalists may still restore them.</summary>
    public string Deposed { get; set; } = "";
    public string DeposedGovernment { get; set; } = "";
    /// <summary>Whether the player is in power, fallen, in exile, or the game is over.</summary>
    public PlayerFate Fate { get; set; } = new();
    public List<Rival> Rivals { get; set; } = [];
    public List<Arc> Arcs { get; set; } = [];
    public int NextArcId { get; set; } = 1;
    /// <summary>What to watch for next month.</summary>
    public List<string> Cliffhangers { get; set; } = [];
    /// <summary>Fog of war: the client sees other nations through intelligence estimates.</summary>
    public bool Fog { get; set; } = true;
    public Dictionary<string, IntelView> Intel { get; set; } = [];
    public List<string> HiddenArmies { get; set; } = [];
    public List<string> HiddenTreaties { get; set; } = [];
    public List<IntelReport> IntelReports { get; set; } = [];
    public List<Corporation> Corporations { get; set; } = [];
    public List<Faction> Factions { get; set; } = [];
    public List<IssuePoll> Polls { get; set; } = [];
    /// <summary>Partisan resistance by occupied province, 0-100.</summary>
    public Dictionary<string, double> Resistance { get; set; } = [];
    public List<Pmc> Pmcs { get; set; } = [];
    public List<Proxy> Proxies { get; set; } = [];
    public string Provider { get; set; } = "claude";
    public int Turn { get; set; } = 1;
    public int Year { get; set; }
    public int Month { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public int NextArmyId { get; set; } = 1;
    public int NextWarId { get; set; } = 1;
    public int NextCharacterId { get; set; } = 1;
    public List<Character> Characters { get; set; } = [];
    public int NextConversationId { get; set; } = 1;
    public List<Conversation> Conversations { get; set; } = [];
    public Market? Market { get; set; }
    /// <summary>easy | normal | hard | brutal</summary>
    public string Difficulty { get; set; } = "normal";
    /// <summary>grounded | cinematic | unhinged: how far-fetched orders and events may be.</summary>
    public string Realism { get; set; } = Domain.Realism.Cinematic;
    public List<Scheme> Schemes { get; set; } = [];
    public List<Loan> Loans { get; set; } = [];
    public WorldEconomy Economy { get; set; } = new();
    public List<Base> Bases { get; set; } = [];
    public int NextBaseId { get; set; } = 1;
    public List<Operation> Operations { get; set; } = [];
    public List<ArmyGroup> ArmyGroups { get; set; } = [];
    public List<Ultimatum> Ultimatums { get; set; } = [];
    /// <summary>How seriously each nation's threats are taken, 0-100 (default 60).</summary>
    public Dictionary<string, double> Credibility { get; set; } = [];
    public int NextOperationId { get; set; } = 1;
    public List<Concession> Concessions { get; set; } = [];
    public int NextConcessionId { get; set; } = 1;
    public int NextLoanId { get; set; } = 1;
    public List<Commitment> Commitments { get; set; } = [];
    public List<Modifier> Modifiers { get; set; } = [];
    /// <summary>Game-master events last month that no action backed up: shown to it again so it can give them consequences.</summary>
    public List<string> Unbacked { get; set; } = [];
    public int NextSchemeId { get; set; } = 1;
    public List<Choice> Choices { get; set; } = [];
    public List<SpyOp> SpyOps { get; set; } = [];
    public List<TerrorGroup> TerrorGroups { get; set; } = [];
    public AdviserChat Adviser { get; set; } = new();
    public WorldBodies Bodies { get; set; } = new();
    public int NextChoiceId { get; set; } = 1;
    public int NextProjectId { get; set; } = 1;
    public List<Project> Projects { get; set; } = [];
    public List<PolicyEvent> PolicyLog { get; set; } = [];
    public List<ShipDesign> Designs { get; set; } = [];
    public int NextDesignId { get; set; } = 1;
    public List<Fleet> Fleets { get; set; } = [];
    public List<AircraftDesign> AircraftDesigns { get; set; } = [];
    public List<Squadron> Squadrons { get; set; } = [];
    public int NextSquadronId { get; set; } = 1;
    public int NextAircraftDesignId { get; set; } = 1;
    public int NextFleetId { get; set; } = 1;
    /// <summary>The player's nation month by month, for charts.</summary>
    public List<Snapshot> Series { get; set; } = [];
    /// <summary>The player's supply level per province (0 = none), for the Supply map mode.</summary>
    public Dictionary<string, double> SupplyMap { get; set; } = [];
    public Dictionary<string, Nation> Nations { get; set; } = [];
    public Dictionary<string, Province> Provinces { get; set; } = [];
    public List<Army> Armies { get; set; } = [];
    /// <summary>Opinion between two nations, keyed "AAA|BBB" with codes sorted. -100..100.</summary>
    public Dictionary<string, int> Opinions { get; set; } = [];
    public List<Treaty> Treaties { get; set; } = [];
    public List<War> Wars { get; set; } = [];
    public List<TurnReport> History { get; set; } = [];
    /// <summary>Orders queued by the player during the current turn, applied before the AI runs.</summary>
    public List<string> PendingNotes { get; set; } = [];

    public string DateLabel => $"{System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(Month)} {Year}";
}

public sealed class Nation
{
    /// <summary>Copied from the game on load; decides which catalogues apply.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string Era { get; set; } = Domain.Era.Modern;
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Color { get; set; } = "";
    public string Government { get; set; } = "";
    public string Leader { get; set; } = "";
    public string Goals { get; set; } = "";
    /// <summary>Parliament, elections and which offices exist (modern era).</summary>
    public Constitution Constitution { get; set; } = new();
    /// <summary>Institutions the nation founded: councils, guilds, courts, assemblies, boards.</summary>
    public List<Body> Bodies { get; set; } = [];
    /// <summary>What the nation is working toward right now (computer-run nations).</summary>
    public Ambition? Ambition { get; set; }
    /// <summary>The aims a computer-run nation means to pursue after its current one.</summary>
    public List<string> Agenda { get; set; } = [];
    /// <summary>Internal strife building toward protests, coups and civil war (computer-run nations).</summary>
    public Strife Strife { get; set; } = new();
    public NationFinance Finance { get; set; } = new();
    /// <summary>Central bank, bond market, wealth fund (modern).</summary>
    public BankState Bank { get; set; } = new();
    /// <summary>Stockpiles, cyber, drones, space, war exhaustion and conduct (modern).</summary>
    public ForceState Forces { get; set; } = new();
    /// <summary>0-100, hidden: bribes taken and favours sold; it comes out sooner or later.</summary>
    public double Corruption { get; set; }
    public CurrencyState Currency { get; set; } = new();
    public string? CapitalProvince { get; set; }
    public bool Alive { get; set; } = true;
    /// <summary>Flag as a small SVG; FlagSource is real | generated | ai.</summary>
    public string Flag { get; set; } = "";
    public string FlagSource { get; set; } = "";
    public int FlagVariant { get; set; }

    // Economy (USD billions unless noted)
    public double Gdp { get; set; }
    public double Productivity { get; set; } = 1;
    public double TaxRate { get; set; } = 0.25;
    public double CivilSpending { get; set; } = 0.22;
    public double Treasury { get; set; }
    public double Debt { get; set; }
    public double AnnualGrowth { get; set; }
    public Budget LastBudget { get; set; } = new();

    // Society
    public double Population { get; set; }
    public double Stability { get; set; } = 60;
    public double WarSupport { get; set; } = 50;

    // Military
    public double MilitaryQuality { get; set; } = 1;
    public double Manpower { get; set; }
    public double ManpowerCap { get; set; }
    public int DivisionCounter { get; set; }

    public NationTrade Trade { get; set; } = new();
    public List<string> Policies { get; set; } = [];
    public Dictionary<string, int> PolicySince { get; set; } = [];
    public Intel Intel { get; set; } = new();
    public AirForce Air { get; set; } = new();
    public Research Research { get; set; } = new();
    public DomesticPolitics Politics { get; set; } = new();
    public Demography Demography { get; set; } = new();
    public CommandState Command { get; set; } = new();
    /// <summary>Counter-terrorism capability 0-100.</summary>
    public double CounterTerror { get; set; }
    /// <summary>Medieval realm state: faith, dynasty, liege, estates, discoveries.</summary>
    public RealmState Realm { get; set; } = new();
}

/// <summary>One month of the player's vital signs.</summary>
public sealed class Snapshot
{
    public int Turn { get; set; }
    public string Date { get; set; } = "";
    public double Gdp { get; set; }
    public double Growth { get; set; }
    public double Treasury { get; set; }
    public double Debt { get; set; }
    public double Stability { get; set; }
    public double Troops { get; set; }
    public int Ships { get; set; }
    public double Exports { get; set; }
    public double Imports { get; set; }
    public Dictionary<string, double> Prod { get; set; } = [];
    public Dictionary<string, double> Cons { get; set; } = [];
}

public sealed class Budget
{
    public double Revenue { get; set; }
    public double Civil { get; set; }
    public double Military { get; set; }
    public double Interest { get; set; }
    public double Investment { get; set; }
    public double Trade { get; set; }
    /// <summary>Upkeep of active national policies.</summary>
    public double Policies { get; set; }
    public double Research { get; set; }
    public double Net => Revenue + Trade - Civil - Military - Interest - Investment - Policies - Research;
}

public sealed class Province
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Controller { get; set; } = "";
    public double Lon { get; set; }
    public double Lat { get; set; }
    public string Terrain { get; set; } = "plains";
    public string Resource { get; set; } = "none";
    /// <summary>Resource extraction level (RGO), 0-5.</summary>
    public int Rgo { get; set; }
    public bool Coastal { get; set; }
    public bool IsCapital { get; set; }
    public double Population { get; set; }
    public double Development { get; set; }
    public double Industry { get; set; }
    public int Fort { get; set; }
    public double Unrest { get; set; }
    public double Devastation { get; set; }
    public double Gdp { get; set; }
    /// <summary>Months of siege completed against this province's fort, and by whom.</summary>
    public int SiegeProgress { get; set; }
    public string SiegeBy { get; set; } = "";
    /// <summary>Supply depot level 0-3 (extends army supply range).</summary>
    public int Depot { get; set; }
    /// <summary>Shipyard level 0-3 (coastal).</summary>
    public int Shipyard { get; set; }
    /// <summary>Airbase level 0-3: bigger aircraft and more squadrons.</summary>
    public int Airbase { get; set; }
    /// <summary>Regional or ethnic movement here ("" = none), its support 0-100, and whether autonomy was granted.</summary>
    public string Minority { get; set; } = "";
    public double Separatism { get; set; }
    public bool Autonomy { get; set; }
    // Medieval
    public string Religion { get; set; } = "";
    public string Culture { get; set; } = "";
    /// <summary>Native people living here (unowned or newly colonised land).</summary>
    public string NativePeople { get; set; } = "";
    /// <summary>Native population in thousands; falls as colonists arrive.</summary>
    public double Natives { get; set; }
    /// <summary>How hostile the natives are to newcomers, 0-100.</summary>
    public double NativeHostility { get; set; }
    /// <summary>World region (for exploration and knowledge).</summary>
    public string Region { get; set; } = "";
    /// <summary>Monthly output capacity per good (units ≈ $bn at starting prices); set when the market is created.</summary>
    public Dictionary<string, double>? Capacity { get; set; }
    public List<string> Neighbors { get; set; } = [];
    public List<string> SeaNeighbors { get; set; } = [];
}

public sealed class Army
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Province { get; set; } = "";
    /// <summary>Thousands of troops.</summary>
    public double Strength { get; set; }
    public double Morale { get; set; } = 1;
    public string? Target { get; set; }
    public List<string> Path { get; set; } = [];
    public string? CommanderId { get; set; }
    public List<Formation> Formations { get; set; } = [];
    /// <summary>0-100 combat experience.</summary>
    public double Experience { get; set; }
    /// <summary>0-1 share of needs delivered last month; state = supplied | strained | low | cut off.</summary>
    public double Supply { get; set; } = 1;
    public string SupplyState { get; set; } = "supplied";
    public bool Encircled { get; set; }
    /// <summary>Thousands lost to attrition last month.</summary>
    public double Attrition { get; set; }
    /// <summary>Naval cover for a landing this month (set during movement, not saved meaningfully).</summary>
    public double LandingSupport { get; set; }
    /// <summary>"" free | hold | defend | raid (see Warfare.Stances).</summary>
    public string Stance { get; set; } = "";
    /// <summary>The nation that lent this army and still pays for it; Owner commands it.</summary>
    public string? LentBy { get; set; }
    public string? OperationId { get; set; }
    /// <summary>The army group (front) this army serves in, if any.</summary>
    public string? GroupId { get; set; }
    /// <summary>Private military company id, for hired contractors.</summary>
    public string? Contractor { get; set; }
}

public sealed class Treaty
{
    /// <summary>alliance | trade | non_aggression | sanctions | military_access</summary>
    public string Type { get; set; } = "";
    public string A { get; set; } = "";
    public string B { get; set; } = "";
    public int StartTurn { get; set; }
    public double Value { get; set; }
    /// <summary>Trade treaties: two-way trade between the parties last month, and in the first month after signing.</summary>
    public double Flow { get; set; }
    public double FlowAtStart { get; set; } = -1;
    /// <summary>Known only to its parties (and to good intelligence).</summary>
    public bool Secret { get; set; }
    /// <summary>Sanctions: the measures in force (trade, finance, arms, travel); empty means all.</summary>
    public List<string> Measures { get; set; } = [];
}

/// <summary>Money lent between nations, repaid in equal monthly instalments with interest.</summary>
public sealed class Loan
{
    public string Id { get; set; } = "";
    public string Lender { get; set; } = "";
    public string Borrower { get; set; } = "";
    public double Principal { get; set; }
    /// <summary>Yearly interest rate.</summary>
    public double Rate { get; set; }
    public int Months { get; set; }
    public int MonthsLeft { get; set; }
    public double Instalment { get; set; }
    public int StartTurn { get; set; }
    /// <summary>Credit lines: months still to draw the money down; repayment starts afterwards.</summary>
    public int DrawMonths { get; set; }
    public string Terms { get; set; } = "";
}

/// <summary>A game-master effect that repeats every month for a while (subsidies, aid, boycotts, tributes, blessings, curses).</summary>
public sealed class Modifier
{
    public string Nation { get; set; } = "";
    public string Province { get; set; } = "";
    public string Stat { get; set; } = "";
    public double Amount { get; set; }
    /// <summary>Nation that pays or receives the other side of a money flow, if any.</summary>
    public string From { get; set; } = "";
    public string Reason { get; set; } = "";
    public int MonthsLeft { get; set; }
    public int StartTurn { get; set; }
}

/// <summary>A promise signed in talks that the game master must honour or punish the breach of.</summary>
public sealed class Commitment
{
    public string Nation { get; set; } = "";
    public string Summary { get; set; } = "";
    public int Turn { get; set; }
    public int Until { get; set; }
}

public sealed class War
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public List<string> Attackers { get; set; } = [];
    public List<string> Defenders { get; set; } = [];
    public int StartTurn { get; set; }
    /// <summary>-100 (defenders winning) .. 100 (attackers winning).</summary>
    public double WarScore { get; set; }
    /// <summary>Prisoners held, by captor nation (thousands).</summary>
    public Dictionary<string, double> Prisoners { get; set; } = [];
    public string Goal { get; set; } = "";
}

public sealed class TurnReport
{
    public int Turn { get; set; }
    public string Date { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Orders { get; set; } = "";
    public string Headline { get; set; } = "";
    public string Narrative { get; set; } = "";
    public string AdvisorNote { get; set; } = "";
    public List<WorldEvent> Events { get; set; } = [];
    public List<string> Battles { get; set; } = [];
    public List<BattleRecord> BattleRecords { get; set; } = [];
    /// <summary>The player's queued orders for the month, one per entry.</summary>
    public List<string> OrderList { get; set; } = [];
    public List<OrderOutcome> OrderOutcomes { get; set; } = [];
    public List<string> Applied { get; set; } = [];
    public List<string> Rejected { get; set; } = [];
    /// <summary>The player's key numbers before and after the month.</summary>
    public List<Worldline.Api.Services.StatChange> Changes { get; set; } = [];
    public List<string> Cliffhangers { get; set; } = [];
}

public sealed class BattleRecord
{
    public string Id { get; set; } = "";
    public int Turn { get; set; }
    public string Province { get; set; } = "";
    public string From { get; set; } = "";
    public string Attacker { get; set; } = "";
    public string AttackerArmy { get; set; } = "";
    public string AttackerCommander { get; set; } = "";
    public List<string> DefenderCommanders { get; set; } = [];
    public List<string> Defenders { get; set; } = [];
    public double AttackerBefore { get; set; }
    public double AttackerLoss { get; set; }
    public double DefenderBefore { get; set; }
    public double DefenderLoss { get; set; }
    public double AttackerPower { get; set; }
    public double DefenderPower { get; set; }
    public string Terrain { get; set; } = "";
    public int Fort { get; set; }
    public bool Amphibious { get; set; }
    public bool AttackerWon { get; set; }
    public int Day { get; set; }
    public List<string> Notes { get; set; } = [];
}

public sealed class OrderOutcome
{
    /// <summary>1-based position of the order in the player's queue.</summary>
    public int Index { get; set; }
    public string Order { get; set; } = "";
    /// <summary>success | partial | failed | pending | skipped</summary>
    public string Status { get; set; } = "pending";
    public string Result { get; set; } = "";
}

public sealed class WorldEvent
{
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Kind { get; set; } = "other";
    public List<string> Nations { get; set; } = [];
    /// <summary>Where the AI says it happened: province id/name or nation code (resolved into Province).</summary>
    public string Location { get; set; } = "";
    /// <summary>Province id used to pin the event on the map.</summary>
    public string Province { get; set; } = "";
    /// <summary>"ai" for game-master events, "world" for the world director.</summary>
    public string Source { get; set; } = "ai";
    /// <summary>Day of the month (1-28) the event happens, for the timeline.</summary>
    public int Day { get; set; }
}
