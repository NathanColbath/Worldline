namespace Worldline.Api.Domain;

/// <summary>Rulers, heirs, death and succession; medieval names and titles for the character system.</summary>
public static partial class MedievalRules
{
    // ------------------------------------------------------------------ names and titles

    private static readonly Dictionary<string, (string[] Men, string[] Women, string[] Bynames)> Names = new()
    {
        ["french"] = (["Jean", "Louis", "Charles", "Philippe", "Guillaume", "Pierre", "Bertrand", "Arnaud", "Enguerrand", "Olivier", "Gaucher", "Raoul"],
                      ["Jeanne", "Isabeau", "Marguerite", "Blanche", "Catherine", "Yolande", "Agnès", "Marie"],
                      ["de Montaigu", "de Craon", "de Coucy", "d'Harcourt", "de Melun", "de Brézé", "de Châtillon", "de Vienne", "de la Trémoille", "de Rais"]),
        ["english"] = (["John", "Henry", "Richard", "Thomas", "Edmund", "Humphrey", "Ralph", "William", "Walter", "Hugh", "Roger", "Robert"],
                       ["Joan", "Margaret", "Alice", "Eleanor", "Isabel", "Anne", "Philippa", "Cecily"],
                       ["Beaufort", "Percy", "Mowbray", "Neville", "Holland", "Stafford", "Scrope", "Courtenay", "Talbot", "FitzAlan"]),
        ["iberian"] = (["Juan", "Enrique", "Alfonso", "Pedro", "Fernando", "Álvaro", "Gonzalo", "Rodrigo", "Diego", "Nuno", "Duarte", "João"],
                       ["Leonor", "Catalina", "Isabel", "Beatriz", "María", "Blanca", "Teresa", "Urraca"],
                       ["de Luna", "de Guzmán", "de Mendoza", "Pimentel", "Álvares Pereira", "de Velasco", "de Stúñiga", "de Castro", "de Meneses", "Manrique"]),
        ["italian"] = (["Gian Galeazzo", "Francesco", "Niccolò", "Giovanni", "Cosimo", "Bartolomeo", "Filippo", "Jacopo", "Braccio", "Muzio", "Carlo", "Ludovico"],
                       ["Caterina", "Bianca", "Lucrezia", "Beatrice", "Giovanna", "Agnese", "Costanza", "Isotta"],
                       ["degli Alberti", "Malatesta", "da Varano", "Ordelaffi", "Trinci", "da Carrara", "della Scala", "Orsini", "Colonna", "Gonzaga"]),
        ["german"] = (["Johann", "Friedrich", "Albrecht", "Heinrich", "Ruprecht", "Ludwig", "Wilhelm", "Ulrich", "Konrad", "Otto", "Sigismund", "Eberhard"],
                      ["Elisabeth", "Anna", "Margarethe", "Katharina", "Agnes", "Barbara", "Mechthild", "Sophia"],
                      ["von Hohenlohe", "von Nassau", "von Wittelsbach", "von Zollern", "von Schwarzburg", "von Henneberg", "von Rosenberg", "von Waldburg", "von Katzenelnbogen", "von Werdenberg"]),
        ["slavic"] = (["Vasily", "Dmitry", "Ivan", "Yury", "Vytautas", "Jogaila", "Svidrigaila", "Władysław", "Zbigniew", "Stefan", "Mircea", "Đurađ"],
                      ["Sofia", "Anna", "Jadwiga", "Elena", "Maria", "Ulyana", "Evdokia", "Olena"],
                      ["Shuisky", "Vorontsov", "Oleśnicki", "Tęczyński", "Branković", "Lazarević", "Kurbsky", "Gediminid", "Ostrogski", "Golshansky"]),
        ["nordic"] = (["Erik", "Olaf", "Christopher", "Karl", "Bo", "Magnus", "Håkon", "Knut", "Sten", "Bengt", "Engelbrekt", "Sigurd"],
                      ["Margaret", "Ingeborg", "Philippa", "Cecilia", "Birgitta", "Kristina", "Märta", "Ragnhild"],
                      ["Jonsson", "Bonde", "Sture", "Tott", "Oxenstierna", "Bielke", "Rosenkrantz", "Gyldenstierne", "Trolle", "Lunge"]),
        ["greek"] = (["Manuel", "John", "Constantine", "Theodore", "Demetrios", "Andronikos", "Alexios", "Michael", "Thomas", "Loukas"],
                     ["Helena", "Anna", "Maria", "Sophia", "Theodora", "Eudokia", "Irene", "Zoe"],
                     ["Notaras", "Kantakouzenos", "Laskaris", "Palaiologos", "Doukas", "Philanthropenos", "Asanes", "Raoul", "Tarchaneiotes", "Metochites"]),
        ["turkish"] = (["Mehmed", "Bayezid", "Murad", "Süleyman", "Musa", "İsa", "Mustafa", "Orhan", "Hamza", "Ali", "Evrenos", "Timurtash"],
                       ["Hatice", "Fatma", "Hüma", "Gülbahar", "Devlet", "Sitti", "Emine", "Mara"],
                       ["Pasha", "Bey", "Çelebi", "Ağa", "Efendi", "Gazi", "Bey of the marches", "Kadi", "Subashi", "Beylerbey"]),
        ["arabic"] = (["Faraj", "Barquq", "Shaykh", "Tatar", "Barsbay", "Yashbak", "Abu Faris", "Abu Said", "Muhammad", "Ahmad", "Yusuf", "Ibrahim"],
                      ["Fatima", "Khadija", "Aisha", "Zaynab", "Maryam", "Amina", "Khawand", "Tughay"],
                      ["al-Zahiri", "al-Nasiri", "al-Muayyadi", "ibn Khaldun", "al-Hafsi", "al-Marini", "al-Ashrafi", "ibn Battuta", "al-Maqrizi", "ibn Tulun"]),
        ["persian"] = (["Shahrukh", "Miran Shah", "Umar Shaykh", "Pir Muhammad", "Khalil Sultan", "Ulugh Beg", "Iskandar", "Qara Yusuf", "Uzun Hasan", "Jahan Shah"],
                       ["Gawhar Shad", "Saray Mulk", "Tuman Agha", "Khanzada", "Jahan Sultan", "Payanda", "Mihr Sultan", "Shirin"],
                       ["Barlas", "Mirza", "Qara Qoyunlu", "Aq Qoyunlu", "Beg", "Khan", "Tarkhan", "Jalayir", "Muzaffarid", "Sarbadar"]),
        ["nomad"] = (["Tokhtamysh", "Edigu", "Temür Qutlugh", "Shadi Beg", "Pulad", "Kepek", "Ulugh Muhammad", "Küchük Muhammad", "Esen", "Toghon"],
                     ["Tayidula", "Jani Beg Khatun", "Toghay", "Saray", "Bulughan", "Khutulun", "Mandukhai", "Tolun"],
                     ["Khan", "Beg", "Noyan", "Mirza", "Bahadur", "Tarkhan", "Ulus-beg", "Taishi", "Jinong", "Sechen"]),
        ["chinese"] = (["Zhu Di", "Zhu Yunwen", "Zhu Gaochi", "Xu Da", "Yao Guangxiao", "Fang Xiaoru", "Li Jinglong", "Zheng He", "Yang Shiqi", "Xia Yuanji", "Jie Jin", "Huang Zicheng"],
                       ["Xu", "Ma", "Zhang", "Sun", "Hu", "Wu", "Chen", "Lin"],
                       ["of Beiping", "of Nanjing", "of Shandong", "of Huguang", "of Zhejiang", "of Sichuan", "of Fujian", "of Shaanxi", "of Henan", "of Yunnan"]),
        ["japanese"] = (["Yoshimitsu", "Yoshimochi", "Mitsukane", "Yoshihiro", "Mitsuyuki", "Ujimitsu", "Mochiuji", "Yoshinori", "Takauji", "Masanori"],
                        ["Hino", "Nariko", "Yasuko", "Tomiko", "Shigeko", "Kiyoko", "Michiko", "Teruko"],
                        ["Ashikaga", "Ōuchi", "Hosokawa", "Shiba", "Hatakeyama", "Yamana", "Akamatsu", "Imagawa", "Takeda", "Uesugi"]),
        ["korean"] = (["Yi Bang-won", "Yi Seong-gye", "Jeong Do-jeon", "Ha Ryun", "Yi Suk-beon", "Hwang Hui", "Maeng Sa-seong", "Kim Jong-seo"],
                      ["Min", "Sim", "Shin", "Yun", "Han", "Gwon"],
                      ["of Hanseong", "of Gaegyeong", "of Jeolla", "of Gyeongsang", "of Hamgyong", "of Pyongan"]),
        ["indian"] = (["Harihara", "Bukka", "Deva Raya", "Firuz Shah", "Ahmad Shah", "Ibrahim Shah", "Khizr Khan", "Mahmud", "Rana Lakha", "Raja Ganesha", "Narasimha", "Kapilendra"],
                      ["Ganga Devi", "Padmavati", "Rani Karnavati", "Hemavati", "Lakshmi", "Bibi Raji", "Mirabai", "Tulsi"],
                      ["Sangama", "Bahmani", "Tughluq", "Sharqi", "Sisodia", "Rathore", "Gajapati", "Hoysala", "Reddi", "Velama"]),
        ["seasian"] = (["Ramesuan", "Intharacha", "Sam Saen Thai", "Wikramawardhana", "Parameswara", "Ho Quy Ly", "Minkhaung", "Razadarit", "Ponhea Yat", "Le Loi"],
                       ["Suhita", "Kusumawardhani", "Shin Saw Bu", "Tribhuwana", "Mae Nang", "Dara", "Ratu", "Sri"],
                       ["of Ayutthaya", "of Majapahit", "of Ava", "of Pegu", "of Malacca", "of Champa", "of Lan Xang", "of Lan Na", "of Thang Long", "of Angkor"]),
        ["african"] = (["Musa", "Maghan", "Sulayman", "Askia", "Dawit", "Yeshaq", "Sunni Ali", "Nzinga", "Ewuare", "Mutota", "Sa'id", "Ali Gaji"],
                       ["Amina", "Kassa", "Idia", "Nana", "Makeda", "Eleni", "Nzinga", "Kongolo"],
                       ["Keita", "Sunni", "of Kilwa", "of Gao", "of Kano", "of Benin", "of Mbanza", "of Zimbabwe", "Solomonid", "Sayfawa"]),
        ["nahua"] = (["Acamapichtli", "Huitzilihuitl", "Chimalpopoca", "Itzcoatl", "Tezozomoc", "Maxtla", "Nezahualcoyotl", "Tlacaelel", "Moquihuix", "Cuauhtlatoa"],
                     ["Tezcatlan", "Miyahuaxihuitl", "Ayauhcihuatl", "Atotoztli", "Matlalxochitl", "Xiuhtototzin", "Citlalmina", "Tecuichpo"],
                     ["of Tenochtitlan", "of Tlatelolco", "of Azcapotzalco", "of Texcoco", "of Tlacopan", "of Chalco", "of Tlaxcala", "of Huexotzinco", "of Cholula", "of Xochimilco"]),
        ["andean"] = (["Viracocha", "Yawar Waqaq", "Inca Roca", "Pachacuti", "Minchançaman", "Tupac", "Huaman", "Mayta", "Uscovilca", "Capac"],
                      ["Mama Runtu", "Mama Ocllo", "Chimpu", "Cusi", "Qori", "Kusi Chimpu", "Ima Sumaq", "Yupanqui"],
                      ["of Cusco", "of Chan Chan", "of the Chanka", "of the Colla", "of the Lupaca", "Yupanqui", "Inca", "Capac", "of Hatun Colla", "of Chincha"]),
        ["native"] = (["Kanati", "Wahanee", "Tecumtha", "Ohanzee", "Mato", "Wapasha", "Takoda", "Chaska", "Hototo", "Ahiga"],
                      ["Aiyana", "Wenonah", "Nita", "Halona", "Kimi", "Taini", "Aponi", "Sihu"],
                      ["of the River", "of the Hills", "of the Lakes", "of the Plains", "of the Coast", "of the Mounds", "of the Forest", "of the Valley"]),
    };

    private static string NameFamily(Nation n)
    {
        var c = n.Realm.Culture;
        return c switch
        {
            "french" or "provencal" or "breton" or "burgundian" or "occitan" or "norman" or "picard" or "walloon" => "french",
            "english" or "scottish" or "irish" or "welsh" or "anglo" => "english",
            "castilian" or "portuguese" or "aragonese" or "catalan" or "navarrese" or "galician" or "andalusian" or "basque" => "iberian",
            "italian" or "lombard" or "venetian" or "tuscan" or "genoese" or "neapolitan" or "sicilian" or "roman" or "sardinian" or "corsican" or "piedmontese" => "italian",
            "german" or "bavarian" or "saxon" or "swabian" or "austrian" or "swiss" or "dutch" or "flemish" or "frisian" or "prussian" or "rhenish" or "franconian" or "hessian" or "westphalian" or "thuringian" or "pomeranian" or "silesian" => "german",
            "danish" or "swedish" or "norwegian" or "icelandic" or "finnish" => "nordic",
            "greek" or "byzantine" or "pontic" => "greek",
            "turkish" or "anatolian" or "turkmen" => "turkish",
            "arab" or "arabic" or "egyptian" or "maghrebi" or "berber" or "bedouin" or "levantine" or "yemeni" or "omani" or "moroccan" or "andalusi" => "arabic",
            "persian" or "tajik" or "kurdish" or "afghan" or "pashtun" or "uzbek" or "khwarazmian" or "azeri" => "persian",
            "mongol" or "tatar" or "kazakh" or "kipchak" or "nogai" or "oirat" or "chagatai" or "bashkir" or "jurchen" or "manchu" => "nomad",
            "han" or "chinese" or "tibetan" or "uyghur" or "bai" => "chinese",
            "japanese" or "ryukyuan" => "japanese",
            "korean" => "korean",
            "nahua" or "mexica" or "tepanec" or "tarascan" or "purepecha" or "mixtec" or "zapotec" or "maya" or "mayan" or "totonac" or "otomi" => "nahua",
            "quechua" or "inca" or "aymara" or "chimu" or "chanka" or "muisca" or "andean" or "mochica" => "andean",
            _ => n.Realm.TechGroup switch
            {
                "western" => "german", "eastern" => "slavic", "muslim" => "arabic", "nomad" => "nomad", "chinese" => "chinese",
                "indian" => "indian", "sub_saharan" => "african", "mesoamerican" => "nahua", "andean" => "andean",
                _ => n.Realm.TechGroup is "north_american" or "oceanic" ? "native" : "seasian",
            },
        };
    }

    private static readonly HashSet<string> FemaleFirst = Names.Values.SelectMany(v => v.Women).ToHashSet();

    /// <summary>Whether a generated or scenario name starts with a woman's given name.</summary>
    public static bool IsFemaleName(string name) =>
        FemaleFirst.Any(f => name.StartsWith(f + " ", StringComparison.Ordinal) || name == f)
        || name.StartsWith("Queen ") || name.StartsWith("Empress ") || name.StartsWith("Lady ");

    public static string Gendered(string title, bool female) => !female ? title : title switch
    {
        "King" => "Queen", "Emperor" => "Empress", "Duke" => "Duchess", "Grand Duke" => "Grand Duchess", "Prince" => "Princess",
        "Sultan" => "Sultana", "Khan" => "Khatun", "Count" => "Countess", "Lord" => "Lady", "Paramount Chief" => "Paramount Chief", _ => title,
    };

    public static string NewName(GameState g, Nation n, Random rng, bool female = false)
    {
        var (men, women, by) = Names[NameFamily(n)];
        var first = female ? women : men;
        var taken = g.Characters.Where(c => c.Nation == n.Code && c.Alive).Select(c => c.Name).ToHashSet();
        for (var i = 0; i < 20; i++)
        {
            var name = $"{first[rng.Next(first.Length)]} {by[rng.Next(by.Length)]}";
            if (!taken.Contains(name)) return name;
        }
        return $"{first[rng.Next(first.Length)]} {by[rng.Next(by.Length)]} the Younger";
    }

    /// <summary>A family member of the ruling house: "Charles of Valois".</summary>
    private static string RoyalName(GameState g, Nation n, Random rng, bool female)
    {
        var (men, women, _) = Names[NameFamily(n)];
        var first = female ? women : men;
        var dyn = n.Realm.Dynasty;
        var given = first[rng.Next(first.Length)];
        return string.IsNullOrWhiteSpace(dyn) ? given : $"{given} of {dyn}";
    }

    public static string Title(Nation n, string role)
    {
        var gov = n.Government;
        var muslim = FaithFamily(n.Realm.Religion) == "muslim";
        return role switch
        {
            "head_of_state" => n.Realm.Estates.Count >= 0 && RulerTitles.TryGetValue(n.Code, out var t) ? t : gov switch
            {
                "empire" => "Emperor", "sultanate" => "Sultan", "khanate" => "Khan", "merchant_republic" => "Doge", "noble_republic" => "Gonfalonier",
                "city_state" => "Lord", "theocracy" => muslim ? "Caliph" : "Pope", "monastic_order" => "Grand Master",
                "tribal_chiefdom" or "native_confederation" => "Paramount Chief", _ => muslim ? "Sultan" : "King",
            },
            "head_of_government" => muslim ? "Grand Vizier" : n.Realm.TechGroup == "chinese" ? "Grand Secretary" : gov is "merchant_republic" or "city_state" ? "Chancellor of the Council" : "Chancellor",
            "foreign" => "Envoy", "finance" => muslim ? "Treasurer of the Diwan" : "Lord Treasurer", "defence" => "Marshal",
            "intelligence" => "Spymaster", "opposition" => "First of the Great Lords", "chief_of_staff" => muslim ? "Beylerbey" : "Constable",
            "admiral" => "Admiral", "general" => "Captain", "heir" => "Heir to the throne", "explorer" => "Navigator",
            _ => role,
        };
    }

    /// <summary>The ruler's own title for each realm, from the scenario (King, Doge, Sultan…).</summary>
    public static readonly Dictionary<string, string> RulerTitles = [];

    public static readonly string[] MedievalPoliticalTraits = ["Pious", "Just", "Cruel", "Ambitious", "Greedy", "Generous", "Wrathful", "Patient", "Scholar", "Cunning", "Brave", "Craven", "Charismatic", "Stubborn", "Paranoid", "Lustful"];
    public static readonly string[] MedievalMilitaryTraits = ["Aggressive", "Defensive expert", "Logistician", "Cavalry commander", "Siege engineer", "Sea raider", "Reckless", "Cautious", "Inspiring", "Veteran", "Chivalrous", "Brilliant strategist", "Butcher"];

    // ------------------------------------------------------------------ death and succession

    /// <summary>Medieval mortality: fevers, childbirth, wounds and accidents strike at every age.</summary>
    public static void Mortality(GameState g, TurnReport report, Random rng)
    {
        if (g.Month == 1) foreach (var c in g.Characters.Where(c => c.Alive)) c.Age++;
        foreach (var c in g.Characters.Where(c => c.Alive && c.Active).ToList())
        {
            var p = c.Age < 5 ? 0.004 : c.Age < 16 ? 0.0012 : 0.0009 + 0.00012 * Math.Max(0, c.Age - 35) + 0.00025 * Math.Max(0, c.Age - 60);
            if (c.Traits.Contains("Reckless") || c.Traits.Contains("Brave")) p *= 1.3;
            if (rng.NextDouble() > p) continue;
            var cause = c.Age < 16 ? (rng.NextDouble() < 0.5 ? "a fever" : "the bloody flux")
                : c.Age > 60 ? (rng.NextDouble() < 0.5 ? "old age" : "a stroke")
                : new[] { "a fever", "a fall from a horse", "a festering wound", "the sweating sickness", "dysentery", "a hunting accident", "a sudden illness some called poison" }[rng.Next(7)];
            Die(g, c, $"Died of {cause}.", report, rng);
        }
        foreach (var n in g.Nations.Values.Where(n => n.Alive && n.Code != g.PlayerNation)) EnsureHeir(g, n, rng);
    }

    /// <summary>A character dies; rulers are succeeded through the dynasty.</summary>
    public static void Die(GameState g, Character c, string why, TurnReport report, Random rng)
    {
        var role = c.Role;
        Characters.Retire(g, c, why, dies: true);
        if (!g.Nations.TryGetValue(c.Nation, out var n) || !n.Alive) return;
        if (role == "head_of_state") Succession(g, n, c, report, rng);
        else if (role == "heir")
        {
            if (n.Code == g.PlayerNation || n.Realm.Rank == 1)
                report.Events.Add(Event(g, "political", $"{c.Name}, heir of {n.Name}, is dead", $"{c.Name} died at {c.Age}. {why} The succession of {n.Name} is in question.", Cap(n), rng, n.Code));
            n.Realm.Legitimacy = Math.Max(0, n.Realm.Legitimacy - 5);
        }
        else if (role is not ("general" or "explorer"))
            Characters.Appoint(g, n, role, null, rng, $"succeeding the late {c.Name}");
    }

    private static void Succession(GameState g, Nation n, Character dead, TurnReport report, Random rng)
    {
        var r = n.Realm;
        var heir = Characters.Holder(g, n.Code, "heir");
        string how;
        if (heir != null)
        {
            heir.Role = "head_of_state";
            heir.Title = Gendered(Title(n, "head_of_state"), heir.Female);
            n.Leader = heir.Name;
            Characters.Remember(g, heir, $"Inherited the throne of {n.Name} on the death of {dead.Name}.");
            if (heir.Age < 16)
            {
                r.Regency = (16 - heir.Age) * 12;
                r.Legitimacy = Math.Max(0, r.Legitimacy - 10);
                how = $"The crown passes to {heir.Name}, a child of {heir.Age}; a regency council will rule until {(heir.Age < 2 ? "he" : "the young ruler")} comes of age, and the great lords circle.";
            }
            else
            {
                r.Legitimacy = Math.Clamp(r.Legitimacy + 5, 0, 100);
                how = $"{heir.Name} succeeds to the throne.";
            }
        }
        else
        {
            // No heir: the strongest kinsman or a magnate seizes the crown; legitimacy collapses, and a neighbour may claim it.
            var usurper = Characters.Create(g, n, "head_of_state", rng, NewName(g, n, rng));
            usurper.Title = Title(n, "head_of_state");
            usurper.Age = rng.Next(25, 50);
            n.Leader = usurper.Name;
            r.Legitimacy = 25;
            r.Dynasty = usurper.Name.Split(' ').Last();
            n.Stability = Math.Max(0, n.Stability - 12);
            var claimant = Neighbours(g, n.Code).Select(x => g.Nations[x]).Where(x => x.Realm.Rank < 3 || x.Realm.Prestige > 20)
                .OrderByDescending(x => g.ArmyStrength(x.Code)).FirstOrDefault();
            if (claimant != null) r.Claimant = claimant.Code;
            how = $"The line of {dead.Name} has ended. {usurper.Name} has taken the crown, but many do not accept it" +
                  (claimant != null ? $", and the ruler of {claimant.Name} claims the throne by blood." : ".");
        }
        r.LastSuccessionTurn = g.Turn;
        report.Events.Add(Event(g, "political", $"{dead.Title} {dead.Name} of {n.Name} is dead", $"{dead.Name} died at {dead.Age}. {how}", Cap(n), rng, n.Code));
        // A new reign is a dangerous time for vassals' loyalty.
        foreach (var v in VassalsOf(g, n.Code)) v.Realm.Fealty = Math.Max(0, v.Realm.Fealty - 10);
        EnsureHeir(g, n, rng);
    }

    /// <summary>Rulers without an heir get one in time: a child is born or a kinsman named.</summary>
    public static void EnsureHeir(GameState g, Nation n, Random rng)
    {
        if (Characters.Holder(g, n.Code, "heir") != null) return;
        var ruler = Characters.Holder(g, n.Code, "head_of_state");
        if (ruler == null || ruler.Age < 18) return;
        if (n.Government is "merchant_republic" or "noble_republic" or "elective_monarchy" or "theocracy" or "monastic_order") return;
        if (rng.NextDouble() > 0.03) return;
        var heir = Characters.Create(g, n, "heir", rng, RoyalName(g, n, rng, female: rng.NextDouble() < 0.15));
        heir.Title = Title(n, "heir");
        heir.Age = ruler.Age < 40 ? 0 : rng.Next(10, 30);
        heir.Loyalty = 60 + rng.Next(0, 40);
    }
}
