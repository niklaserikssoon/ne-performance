using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NePerformance.Core.Services;

namespace NePerformance.Core;

public static class ServiceCollectionExtensions
{
    /// <summary>Registrerar databas + tjänstelager. Används av både Web (coachportal/hemsida) och API (mobilapp).</summary>
    public static IServiceCollection AddNePerformanceCore(this IServiceCollection services, IConfiguration config)
    {
        // Fabriken registrerar även AppDbContext som scoped (används av Identity och övriga tjänster).
        services.AddDbContextFactory<AppDbContext>(o =>
            o.UseSqlServer(config.GetConnectionString("Default")
                ?? throw new InvalidOperationException("ConnectionStrings:Default saknas."),
                // Azure SQL serverless pausar vid inaktivitet – försök igen medan den vaknar.
                sql => sql.EnableRetryOnFailure(maxRetryCount: 8, maxRetryDelay: TimeSpan.FromSeconds(15), errorNumbersToAdd: null)));

        services.AddScoped<ClientTrainingService>();
        services.AddScoped<CoachService>();
        services.AddScoped<ProgramService>();
        services.AddScoped<ExerciseService>();
        services.AddScoped<InvitationService>();
        services.AddScoped<LeadService>();
        services.AddScoped<SiteContentService>();
        services.AddSingleton<IEmailSender, LoggingEmailSender>();
        return services;
    }
}
