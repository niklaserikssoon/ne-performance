using Microsoft.EntityFrameworkCore;
using NePerformance.Shared;

namespace NePerformance.Core.Services;

/// <summary>
/// Innehåll som coachen styr från adminpanelen: hemsidans texter, priser/paket,
/// kundomdömen och meddelanden till klienterna i appen.
/// Varje anrop använder en egen kortlivad DbContext (via fabriken), eftersom hemsidans
/// layout och sida läser innehåll samtidigt vid serverrendering.
/// </summary>
public class SiteContentService(IDbContextFactory<AppDbContext> factory)
{
    // ---------- Hemsidans texter ----------

    public async Task<SiteSettings> GetSettingsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == 1) ?? SiteContentDefaults.Settings();
    }

    /// <summary>Sparar hemsidans texter. Returnerar felmeddelande vid ogiltiga värden.</summary>
    public async Task<string?> SaveSettingsAsync(SiteSettings s)
    {
        Trim(s);
        if (s.ContactEmail.Length == 0) return "Ange en mejladress.";
        if (!IsWebUrl(s.InstagramUrl)) return "Instagram-länken måste börja med https://";
        if (!IsWebUrl(s.AboutImageUrl)) return "Bildlänken måste börja med https://";

        await using var db = await factory.CreateDbContextAsync();
        s.Id = 1;
        s.UpdatedAt = DateTime.UtcNow;
        var existing = await db.SiteSettings.FindAsync(1);
        if (existing is null) db.SiteSettings.Add(s);
        else db.Entry(existing).CurrentValues.SetValues(s);
        await db.SaveChangesAsync();
        return null;
    }

    // ---------- Priser & paket ----------

    public async Task<List<ServicePackage>> GetPackagesAsync(bool visibleOnly)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.ServicePackages.AsNoTracking()
            .Where(p => !visibleOnly || p.IsVisible)
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
            .ToListAsync();
    }

    public async Task<string?> SavePackageAsync(ServicePackage p)
    {
        p.Name = p.Name.Trim();
        if (p.Name.Length == 0) return "Paketet måste ha ett namn.";
        if (p.Price < 0) return "Priset kan inte vara negativt.";
        p.Period = (p.Period ?? "").Trim();
        p.Description = (p.Description ?? "").Trim();
        p.Features ??= "";

        await using var db = await factory.CreateDbContextAsync();
        if (p.Id == 0)
        {
            p.SortOrder = (await db.ServicePackages.MaxAsync(x => (int?)x.SortOrder) ?? -1) + 1;
            db.ServicePackages.Add(p);
        }
        else
        {
            var tracked = await db.ServicePackages.FindAsync(p.Id);
            if (tracked is null) return "Paketet finns inte längre.";
            db.Entry(tracked).CurrentValues.SetValues(p);
        }
        await db.SaveChangesAsync();

        // Bara ett paket kan vara markerat som "Populärast".
        if (p.IsFeatured)
            await db.ServicePackages.Where(x => x.Id != p.Id && x.IsFeatured)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.IsFeatured, false));
        return null;
    }

    public async Task DeletePackageAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.ServicePackages.Where(p => p.Id == id).ExecuteDeleteAsync();
    }

    public async Task MovePackageAsync(int id, int direction)
    {
        await using var db = await factory.CreateDbContextAsync();
        var items = await db.ServicePackages.OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync();
        if (Swap(items, items.FindIndex(p => p.Id == id), direction))
        {
            for (var n = 0; n < items.Count; n++) items[n].SortOrder = n;
            await db.SaveChangesAsync();
        }
    }

    // ---------- Omdömen ----------

    public async Task<List<Testimonial>> GetTestimonialsAsync(bool publishedOnly)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Testimonials.AsNoTracking()
            .Where(t => !publishedOnly || t.IsPublished)
            .OrderBy(t => t.SortOrder).ThenByDescending(t => t.CreatedAt)
            .ToListAsync();
    }

    public async Task<string?> SaveTestimonialAsync(Testimonial t)
    {
        t.Name = (t.Name ?? "").Trim();
        t.Text = (t.Text ?? "").Trim();
        if (t.Name.Length == 0 || t.Text.Length == 0) return "Ange namn och omdöme.";
        t.Rating = Math.Clamp(t.Rating, 1, 5);
        t.Result = string.IsNullOrWhiteSpace(t.Result) ? null : t.Result.Trim();

        await using var db = await factory.CreateDbContextAsync();
        if (t.Id == 0)
        {
            t.SortOrder = (await db.Testimonials.MaxAsync(x => (int?)x.SortOrder) ?? -1) + 1;
            db.Testimonials.Add(t);
        }
        else
        {
            var tracked = await db.Testimonials.FindAsync(t.Id);
            if (tracked is null) return "Omdömet finns inte längre.";
            t.CreatedAt = tracked.CreatedAt;
            db.Entry(tracked).CurrentValues.SetValues(t);
        }
        await db.SaveChangesAsync();
        return null;
    }

    public async Task DeleteTestimonialAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Testimonials.Where(t => t.Id == id).ExecuteDeleteAsync();
    }

    public async Task MoveTestimonialAsync(int id, int direction)
    {
        await using var db = await factory.CreateDbContextAsync();
        var items = await db.Testimonials.OrderBy(t => t.SortOrder).ThenByDescending(t => t.CreatedAt).ToListAsync();
        if (Swap(items, items.FindIndex(t => t.Id == id), direction))
        {
            for (var n = 0; n < items.Count; n++) items[n].SortOrder = n;
            await db.SaveChangesAsync();
        }
    }

    // ---------- Licenser & utbildning (sidan "Om mig") ----------

    public async Task<List<Credential>> GetCredentialsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Credentials.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Id).ToListAsync();
    }

    public async Task<string?> SaveCredentialAsync(Credential c)
    {
        c.Title = (c.Title ?? "").Trim();
        c.Issuer = (c.Issuer ?? "").Trim();
        if (c.Title.Length == 0) return "Ange vad licensen/utbildningen heter.";
        if (c.Year is < 1950 or > 2100) return "Ange ett rimligt årtal.";
        c.Description = string.IsNullOrWhiteSpace(c.Description) ? null : c.Description.Trim();
        c.Url = string.IsNullOrWhiteSpace(c.Url) ? null : c.Url.Trim();
        if (!IsWebUrl(c.Url)) return "Länken måste börja med https://";

        await using var db = await factory.CreateDbContextAsync();
        if (c.Id == 0)
        {
            c.SortOrder = (await db.Credentials.MaxAsync(x => (int?)x.SortOrder) ?? -1) + 1;
            db.Credentials.Add(c);
        }
        else
        {
            var tracked = await db.Credentials.FindAsync(c.Id);
            if (tracked is null) return "Posten finns inte längre.";
            db.Entry(tracked).CurrentValues.SetValues(c);
        }
        await db.SaveChangesAsync();
        return null;
    }

    public async Task DeleteCredentialAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Credentials.Where(c => c.Id == id).ExecuteDeleteAsync();
    }

    public async Task MoveCredentialAsync(int id, int direction)
    {
        await using var db = await factory.CreateDbContextAsync();
        var items = await db.Credentials.OrderBy(c => c.SortOrder).ThenBy(c => c.Id).ToListAsync();
        if (Swap(items, items.FindIndex(c => c.Id == id), direction))
        {
            for (var n = 0; n < items.Count; n++) items[n].SortOrder = n;
            await db.SaveChangesAsync();
        }
    }

    // ---------- Meddelanden till klienter (appen) ----------

    public async Task<List<Announcement>> GetAnnouncementsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Announcements.AsNoTracking().OrderByDescending(a => a.CreatedAt).ToListAsync();
    }

    public async Task<List<Announcement>> GetActiveAnnouncementsAsync()
    {
        var now = DateTime.UtcNow;
        await using var db = await factory.CreateDbContextAsync();
        return await db.Announcements.AsNoTracking()
            .Where(a => a.IsActive && (a.ExpiresAt == null || a.ExpiresAt > now))
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();
    }

    public async Task<string?> SaveAnnouncementAsync(Announcement a)
    {
        a.Title = (a.Title ?? "").Trim();
        a.Message = (a.Message ?? "").Trim();
        if (a.Title.Length == 0 || a.Message.Length == 0) return "Ange rubrik och meddelande.";

        await using var db = await factory.CreateDbContextAsync();
        if (a.Id == 0) db.Announcements.Add(a);
        else
        {
            var tracked = await db.Announcements.FindAsync(a.Id);
            if (tracked is null) return "Meddelandet finns inte längre.";
            a.CreatedAt = tracked.CreatedAt;
            db.Entry(tracked).CurrentValues.SetValues(a);
        }
        await db.SaveChangesAsync();
        return null;
    }

    public async Task DeleteAnnouncementAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Announcements.Where(a => a.Id == id).ExecuteDeleteAsync();
    }

    // ---------- Till appen ----------

    public async Task<ClientInfoDto> GetClientInfoAsync()
    {
        var settings = await GetSettingsAsync();
        var packages = await GetPackagesAsync(visibleOnly: true);
        var news = await GetActiveAnnouncementsAsync();
        return new ClientInfoDto(
            news.Select(a => new AnnouncementDto(a.Id, a.Title, a.Message, a.CreatedAt)).ToList(),
            packages.Select(p => new ServicePackageDto(p.Name, p.PriceText, p.Period, p.Description, p.FeatureList.ToList(), p.IsFeatured)).ToList(),
            settings.ContactEmail, settings.Phone);
    }

    // ---------- Hjälpare ----------

    private static void Trim(SiteSettings s)
    {
        s.HeroEyebrow = (s.HeroEyebrow ?? "").Trim();
        s.HeroTitle = (s.HeroTitle ?? "").Trim();
        s.HeroTitleAccent = (s.HeroTitleAccent ?? "").Trim();
        s.HeroText ??= "";
        s.AboutTitle ??= "";
        s.AboutText ??= "";
        s.AboutFacts ??= "";
        s.ContactEmail = (s.ContactEmail ?? "").Trim();
        s.Location = (s.Location ?? "").Trim();
        s.Phone = string.IsNullOrWhiteSpace(s.Phone) ? null : s.Phone.Trim();
        s.InstagramUrl = string.IsNullOrWhiteSpace(s.InstagramUrl) ? null : s.InstagramUrl.Trim();
        s.AboutImageUrl = string.IsNullOrWhiteSpace(s.AboutImageUrl) ? null : s.AboutImageUrl.Trim();
    }

    /// <summary>Tom, eller en absolut http/https-adress (inga javascript:-länkar i href).</summary>
    public static bool IsWebUrl(string? url) =>
        url is null || (Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp));

    /// <summary>Byter plats på element i och i+direction. Returnerar false om det inte går.</summary>
    private static bool Swap<T>(List<T> items, int i, int direction)
    {
        var j = i + direction;
        if (i < 0 || j < 0 || j >= items.Count) return false;
        (items[i], items[j]) = (items[j], items[i]);
        return true;
    }
}

/// <summary>Startinnehåll som läggs in första gången (samma texter som tidigare var hårdkodade).</summary>
public static class SiteContentDefaults
{
    public static SiteSettings Settings() => new()
    {
        HeroEyebrow = "Personlig träning",
        HeroTitle = "Bli starkare.",
        HeroTitleAccent = "Varje vecka.",
        HeroText = "Personliga träningsprogram, uppföljning i appen och en coach som ser varje set du lyfter. Allt på ett ställe.",
        AboutTitle = "Hej, jag är din coach",
        AboutText = "[Skriv din presentation här] – din bakgrund, din träningsfilosofi och varför du brinner för att hjälpa människor att bli starkare. " +
                    "Berätta om utbildning, erfarenhet och vilka klienter du hjälper bäst.",
        AboutFacts = "Licensierad PT\nStyrka & hypertrofi\nOnline & på plats",
        ContactEmail = "info@neperformance.se",
        Location = "Stockholm",
    };

    public static List<ServicePackage> Packages() =>
    [
        new() { SortOrder = 0, Name = "Online-coaching", Price = 1295, Period = "/mån",
            Description = "För dig som tränar själv men vill ha ett genomtänkt program och uppföljning.",
            Features = "Individuellt program i appen\nVeckovis check-in\nChatt med din coach\nJustering av programmet varje månad" },
        new() { SortOrder = 1, Name = "Personlig träning", Price = 3995, Period = "/mån", IsFeatured = true,
            Description = "Mitt mest populära upplägg – träning tillsammans kombinerat med appen.",
            Features = "4 PT-pass på plats per månad\nAllt i Online-coaching\nTeknikgenomgång & videoanalys\nKost- och vanecoachning" },
        new() { SortOrder = 2, Name = "Startpaket", Price = 1495, Period = "engångs",
            Description = "Kom igång rätt med en grundlig genomgång och ett första program.",
            Features = "Uppstartsmöte 60 min\nTestning & målsättning\nProgram för 4 veckor\nTillgång till appen" },
    ];
}
