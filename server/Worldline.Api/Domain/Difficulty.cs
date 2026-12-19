namespace Worldline.Api.Domain;

/// <summary>How hard the world is on the player: AI aggression, economic headwinds, and how strictly the game master judges orders.</summary>
public static class Difficulty
{
    public static readonly string[] Levels = ["easy", "normal", "hard", "brutal"];

    public static double Aggression(GameState g) => g.Difficulty switch { "easy" => 0.3, "hard" => 1.7, "brutal" => 2.6, _ => 1 };
    public static double Growth(GameState g) => g.Difficulty switch { "easy" => 0.6, "hard" => -0.4, "brutal" => -0.9, _ => 0 };
    public static double Stability(GameState g) => g.Difficulty switch { "easy" => 4, "hard" => -3, "brutal" => -6, _ => 0 };

    public static string GameMasterNote(GameState g) => g.Difficulty switch
    {
        "easy" => "Difficulty EASY: be generous. Plausible player orders succeed; rivals are cautious.",
        "hard" => "Difficulty HARD: be strict and realistic. Ambitious orders often succeed only partly; rivals push back and exploit weakness.",
        "brutal" => "Difficulty BRUTAL: be unforgiving. Orders face fierce resistance and frequent failure; rivals coordinate against the player and punish every mistake.",
        _ => "Difficulty NORMAL: be fair and realistic.",
    };
}
