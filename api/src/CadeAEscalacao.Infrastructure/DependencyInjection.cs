using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CadeAEscalacao.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Banco no Supabase (PostgreSQL), pelo <i>session pooler</i>.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString) => services
        .AddDbContext<AppDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql
                .MigrationsHistoryTable("__ef_migrations_history", AppDbContext.Schema)
                .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
            .UseSnakeCaseNamingConvention())
        .AddRepositories();

    /// <summary>Separado do banco para os testes usarem outro provedor.</summary>
    public static IServiceCollection AddRepositories(this IServiceCollection services) => services
        .AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>())
        .AddScoped<IPersonRepository, PersonRepository>()
        .AddScoped<IClubRepository, ClubRepository>()
        .AddScoped<ISkillVoteRepository, SkillVoteRepository>()
        .AddScoped<IGameBallotRepository, GameBallotRepository>()
        .AddScoped<ITeamRepository, TeamRepository>()
        .AddScoped<IChampionshipRepository, ChampionshipRepository>()
        .AddScoped<IGameDayRepository, GameDayRepository>()
        .AddScoped<ITournamentRepository, TournamentRepository>()
        .AddScoped<IFriendlyRepository, FriendlyRepository>();
}
