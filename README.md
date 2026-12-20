# NE Performance

Personlig PT-plattform: publik hemsida, coachportal och klientapp – samma konton, samma backend, samma databas.

## Struktur

| Projekt | Vad | Teknik |
|---|---|---|
| `src/NePerformance.Shared` | DTO:er/kontrakt som delas av API och app | .NET 10 |
| `src/NePerformance.Core` | Domänmodell, EF Core, tjänstelager, seed | EF Core + SQL Server, ASP.NET Core Identity |
| `src/NePerformance.Api` | REST-API för mobilappen (JWT) | ASP.NET Core Minimal API |
| `src/NePerformance.Web` | Publik hemsida + coachportal + klientsida (cookie-inloggning) | Blazor Web App (Interactive Server) |
| `src/NePerformance.Mobile` | Klientappen | .NET MAUI (XAML, MVVM) |

Web och API använder **samma tjänstelager (Core)** mot **samma databas**. Ett pass som loggas i appen syns direkt i coachportalen.

### Privat träning skyddas i backend
`PrivacyExtensions.VisibleToCoach()` (Core/AppDbContext.cs) används i **alla** coachfrågor om pass: coachen ser bara PT-pass och pass som klienten aktivt delat – och bara för sina egna klienter.

## Köra lokalt

Kräver .NET 10 SDK, MAUI-workloads och SQL Server LocalDB (finns med Visual Studio).

1. Visual Studio: högerklicka på solutionen → **Configure Startup Projects** → *Multiple*: `NePerformance.Api` och `NePerformance.Web` (Start).
   Eller i terminalen:
   ```
   dotnet run --project src/NePerformance.Api --launch-profile http   # http://localhost:5225
   dotnet run --project src/NePerformance.Web --launch-profile http   # http://localhost:5217
   ```
2. Databasen skapas och fylls med demodata automatiskt i Development-läge.
3. Mobilappen: välj `NePerformance.Mobile` → Android-emulator eller Windows Machine.
   - Emulatorn når API:t via `http://10.0.2.2:5225` automatiskt.
   - På en riktig telefon: tryck **Serverinställningar** på inloggningssidan och ange datorns IP, t.ex. `http://192.168.1.10:5225` (API:t lyssnar på alla nätverkskort).

### Demokonton (lösenord `Demo123!`)
| Roll | Mejl |
|---|---|
| Coach (webben) | `coach@neperformance.se` |
| Klient (appen/webben) | `alex@example.com`, `emma@example.com`, `johan@example.com` |

Nollställ databasen: `dotnet ef database drop -f -p src/NePerformance.Core -s src/NePerformance.Api`

## Var ändrar jag…?
- **Varumärkesfärg**: `--accent` i `src/NePerformance.Web/wwwroot/app.css` och `Accent` i `src/NePerformance.Mobile/Resources/Styles/Colors.xaml`.
- **Hemsidans texter, priser, omdömen**: `src/NePerformance.Web/SiteContent.cs` (omdömena är exempel – byt mot riktiga).
- **Övningsbank (start)**: `DbSeeder.ExerciseBank()` i Core – eller direkt i coachportalen.
- **Mejlutskick av inbjudningar**: byt `LoggingEmailSender` (Core/Services/InvitationService.cs) mot riktig leverantör.

## Status (MVP)
- [x] Konton och klientinbjudningar (ingen öppen registrering)
- [x] Klienthantering (aktivera/inaktivera)
- [x] Övningsbank
- [x] Skapa och tilldela träningsprogram (mallar → individuell kopia)
- [x] Registrera träningspass (vikt, reps, RPE, vilotimer, förra resultatet vid övningen)
- [x] Privat träningsdagbok + dela pass med coach
- [x] Uppföljning: historik, missade pass, progressionsgrafer, PR, mål, check-in, PT-anteckningar, feedback per pass
- [ ] Chatt (SignalR) – datamodellen finns (`ChatMessage`)
- [ ] Pushnotiser, check-in från appen, kroppsmått från appen, bilder/film i övningsbanken
- [ ] Produktion: Azure-hosting, https, hemligheter i Key Vault, riktig mejltjänst
