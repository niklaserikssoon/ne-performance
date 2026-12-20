namespace NePerformance.Web;

/// <summary>
/// Texter för den publika hemsidan. Ändra här för att uppdatera presentation, priser och omdömen.
/// (Kan senare flyttas till databasen så att du redigerar dem från coachportalen.)
/// </summary>
public static class SiteContent
{
    public const string CompanyName = "NE Performance";
    public const string Email = "info@neperformance.se";
    public const string Location = "Stockholm";

    public const string HeroEyebrow = "Personlig träning";
    public const string HeroTitle = "Bli starkare. Varje vecka.";
    public const string HeroText = "Personliga träningsprogram, uppföljning i appen och en coach som ser varje set du lyfter. Allt på ett ställe.";

    public const string AboutTitle = "Hej, jag är din coach";
    public const string AboutText =
        "[Skriv din presentation här] – din bakgrund, din träningsfilosofi och varför du brinner för att hjälpa människor att bli starkare. " +
        "Berätta om utbildning, erfarenhet och vilka klienter du hjälper bäst.";
    public static readonly string[] AboutFacts = ["Licensierad PT", "Styrka & hypertrofi", "Online & på plats"];

    public record Service(string Name, string Price, string Period, string Description, string[] Features, bool Featured = false);

    public static readonly Service[] Services =
    [
        new("Online-coaching", "1 295 kr", "/mån",
            "För dig som tränar själv men vill ha ett genomtänkt program och uppföljning.",
            ["Individuellt program i appen", "Veckovis check-in", "Chatt med din coach", "Justering av programmet varje månad"]),
        new("Personlig träning", "3 995 kr", "/mån",
            "Mitt mest populära upplägg – träning tillsammans kombinerat med appen.",
            ["4 PT-pass på plats per månad", "Allt i Online-coaching", "Teknikgenomgång & videoanalys", "Kost- och vanecoachning"], Featured: true),
        new("Startpaket", "1 495 kr", "engångs",
            "Kom igång rätt med en grundlig genomgång och ett första program.",
            ["Uppstartsmöte 60 min", "Testning & målsättning", "Program för 4 veckor", "Tillgång till appen"]),
    ];

    public record Testimonial(string Name, string Text, string Result);

    // EXEMPEL – ersätt med riktiga omdömen (med kundens godkännande) innan sidan publiceras.

    public static readonly Testimonial[] Testimonials =
    [
        new("Emma L.", "Första gången jag faktiskt följt ett program i mer än en månad. Att coachen ser mina pass gör att jag aldrig hoppar över.", "+20 kg i knäböj"),
        new("Alex J.", "Appen är grym – jag ser vad jag lyfte förra veckan direkt vid varje övning och får feedback efter passen.", "Bänkpress 100 kg"),
        new("Johan A.", "Programmet anpassas efter min vardag. Perfekt när jobbet tar mycket tid.", "Tränar 3 ggr/vecka"),
    ];
}
