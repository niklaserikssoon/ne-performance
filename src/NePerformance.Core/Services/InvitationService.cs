using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NePerformance.Shared;

namespace NePerformance.Core.Services;

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody);
}

/// <summary>Utvecklingsversion: loggar mejlet istället för att skicka. Byt mot t.ex. SendGrid/Azure Communication Services.</summary>
public class LoggingEmailSender(ILogger<LoggingEmailSender> log) : IEmailSender
{
    public Task SendAsync(string to, string subject, string htmlBody)
    {
        log.LogInformation("MEJL till {To}: {Subject}\n{Body}", to, subject, htmlBody);
        return Task.CompletedTask;
    }
}

public record InviteResult(bool Success, string? Error, string? Link);

/// <summary>Ingen öppen registrering: coachen bjuder in, klienten aktiverar kontot och väljer lösenord.</summary>
public class InvitationService(AppDbContext db, UserManager<AppUser> users, IEmailSender email)
{
    public Task<List<Invitation>> GetPendingAsync(string coachId) =>
        db.Invitations.Where(i => i.CoachId == coachId && i.AcceptedAt == null)
            .OrderByDescending(i => i.CreatedAt).ToListAsync();

    public async Task<InviteResult> CreateAsync(string coachId, string firstName, string lastName, string emailAddress, string activationBaseUrl)
    {
        emailAddress = emailAddress.Trim().ToLowerInvariant();
        if (await users.FindByEmailAsync(emailAddress) is not null)
            return new(false, "Det finns redan ett konto med den mejladressen.", null);

        var invite = new Invitation
        {
            CoachId = coachId, Email = emailAddress, FirstName = firstName.Trim(), LastName = lastName.Trim(),
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(),
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        };
        db.Invitations.Add(invite);
        await db.SaveChangesAsync();

        var link = $"{activationBaseUrl.TrimEnd('/')}/aktivera?token={invite.Token}";
        await email.SendAsync(emailAddress, "Välkommen till NE Performance",
            $"<p>Hej {invite.FirstName}!</p><p>Din coach har bjudit in dig till NE Performance. " +
            $"Aktivera ditt konto och välj lösenord här:</p><p><a href=\"{link}\">{link}</a></p><p>Länken gäller i 7 dagar.</p>");
        return new(true, null, link);
    }

    public async Task<Invitation?> GetValidAsync(string token) =>
        await db.Invitations.FirstOrDefaultAsync(i => i.Token == token && i.AcceptedAt == null && i.ExpiresAt > DateTime.UtcNow);

    public async Task<(AppUser? User, IEnumerable<string> Errors)> AcceptAsync(string token, string password)
    {
        var invite = await GetValidAsync(token);
        if (invite is null) return (null, ["Inbjudan är ogiltig eller har gått ut."]);

        var isCoach = invite.Role == Roles.Coach;
        var user = new AppUser
        {
            UserName = invite.Email, Email = invite.Email, EmailConfirmed = true,
            FirstName = invite.FirstName, LastName = invite.LastName,
            CoachId = isCoach ? null : invite.CoachId
        };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded) return (null, result.Errors.Select(e => e.Description));
        await users.AddToRoleAsync(user, isCoach ? Roles.Coach : Roles.Client);

        invite.AcceptedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return (user, []);
    }

    /// <summary>
    /// Första uppstart i produktion: finns ingen coach skapas en coach-inbjudan för angiven mejladress.
    /// Returnerar aktiveringstoken (eller null om coach/giltig inbjudan redan finns).
    /// </summary>
    public async Task<string?> EnsureCoachInvitationAsync(string email, string firstName, string lastName)
    {
        if ((await users.GetUsersInRoleAsync(Roles.Coach)).Count > 0) return null;
        email = email.Trim().ToLowerInvariant();
        var existing = await db.Invitations.FirstOrDefaultAsync(i => i.Role == Roles.Coach && i.Email == email && i.AcceptedAt == null && i.ExpiresAt > DateTime.UtcNow);
        if (existing is not null) return existing.Token;

        var invite = new Invitation
        {
            Email = email, FirstName = firstName, LastName = lastName, Role = Roles.Coach, CoachId = "",
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(),
            ExpiresAt = DateTime.UtcNow.AddDays(7)
        };
        db.Invitations.Add(invite);
        await db.SaveChangesAsync();
        return invite.Token;
    }

    public async Task RevokeAsync(string coachId, int id)
    {
        var i = await db.Invitations.FirstOrDefaultAsync(x => x.Id == id && x.CoachId == coachId && x.AcceptedAt == null);
        if (i is null) return;
        db.Invitations.Remove(i);
        await db.SaveChangesAsync();
    }
}
