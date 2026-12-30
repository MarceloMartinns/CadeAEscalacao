using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Moderation;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Infrastructure.Notifications;
using CadeAEscalacao.Infrastructure.Persistence;
using CadeAEscalacao.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace CadeAEscalacao.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Banco no Supabase (PostgreSQL), pelo <i>session pooler</i>.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString) => services
        .AddDbContext<AppDbContext>(options => options
            .UseNpgsql(Tune(connectionString), npgsql => npgsql
                .MigrationsHistoryTable("__ef_migrations_history", AppDbContext.Schema)
                .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)
                // Conexão que caiu no meio do caminho: tenta de novo logo, em vez de a tela ficar esperando.
                .EnableRetryOnFailure(3, TimeSpan.FromSeconds(2), null))
            .UseSnakeCaseNamingConvention())
        .AddRepositories();

    /// <summary>
    /// O Supabase derruba conexões paradas, e a API, que guarda as conexões para reaproveitar, ficava esperando numa
    /// conexão morta até desistir. Aqui as paradas são fechadas antes e as abertas recebem um sinal de vida.
    /// O que já vier na configuração prevalece.
    /// </summary>
    public static string Tune(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        // O construtor do Npgsql diz ter todas as opções; o que veio escrito só se vê no texto original.
        var given = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = connectionString }.Keys
            .Cast<string>().Select(Simple).ToHashSet();
        void Default(string key, object value)
        {
            if (!given.Contains(Simple(key)))
            {
                builder[key] = value;
            }
        }

        static string Simple(string key) => key.Replace(" ", "").ToLowerInvariant();

        Default("Keepalive", 30);
        Default("Connection Idle Lifetime", 60);
        Default("Connection Pruning Interval", 10);
        Default("Timeout", 10);
        return builder.ConnectionString;
    }

    /// <summary>Escudos e fotos no Supabase Storage. Sem a configuração, só o envio de imagem fica indisponível.</summary>
    public static IServiceCollection AddImageStorage(this IServiceCollection services, SupabaseOptions options) => services
        .AddSingleton<IImageStorage>(sp => new SupabaseImageStorage(
            new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = TimeSpan.FromSeconds(20) },
            options,
            sp.GetRequiredService<ILogger<SupabaseImageStorage>>()));

    /// <summary>Avisos no celular. Sem as chaves, a API funciona e só não há avisos.</summary>
    public static IServiceCollection AddPush(this IServiceCollection services, PushOptions options) => services
        .AddSingleton<NotificationSignal>()
        .AddSingleton<IPushSender>(sp => new WebPushSender(
            new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = TimeSpan.FromSeconds(20) },
            options,
            sp.GetRequiredService<ILogger<WebPushSender>>()));

    /// <summary>Separado do banco para os testes usarem outro provedor.</summary>
    public static IServiceCollection AddRepositories(this IServiceCollection services) => services
        .AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AppDbContext>())
        .AddScoped<IPersonRepository, PersonRepository>()
        .AddScoped<IPersonalDataRepository, PersonalDataRepository>()
        .AddScoped<IClubRepository, ClubRepository>()
        .AddScoped<ISkillVoteRepository, SkillVoteRepository>()
        .AddScoped<IGameBallotRepository, GameBallotRepository>()
        .AddScoped<IChampionshipRepository, ChampionshipRepository>()
        .AddScoped<IGameDayRepository, GameDayRepository>()
        .AddScoped<ITournamentRepository, TournamentRepository>()
        .AddScoped<IFriendlyRepository, FriendlyRepository>()
        .AddScoped<IPushDeviceRepository, PushDeviceRepository>()
        .AddScoped<IQueuedNotificationRepository, QueuedNotificationRepository>()
        .AddScoped<IImageReportRepository, ImageReportRepository>()
        .AddScoped<ITopicRepository, TopicRepository>()
        .AddScoped<IClubRecordRepository, ClubRecordRepository>()
        .AddScoped<IWagerRepository, WagerRepository>()
        .AddScoped<IChampionshipBillingRepository, ChampionshipBillingRepository>()
        .AddScoped<ILedgerRepository, LedgerRepository>()
        .AddScoped<IExpenseSplitRepository, ExpenseSplitRepository>();
}
