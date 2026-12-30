using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Bets;
using CadeAEscalacao.Application.Championships;
using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.Finance;
using CadeAEscalacao.Application.Forum;
using CadeAEscalacao.Application.GameDays;
using CadeAEscalacao.Application.Home;
using CadeAEscalacao.Application.Moderation;
using CadeAEscalacao.Application.Notifications;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Application.Records;
using CadeAEscalacao.Application.Tournaments;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CadeAEscalacao.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) => services
        .AddSingleton(TimeProvider.System)
        .AddValidatorsFromAssemblyContaining<ProfileRequestValidator>()
        .AddScoped<ClubAccess>()
        .AddScoped<ProfileService>()
        .AddScoped<AccountDeletionService>()
        .AddScoped<DataExportService>()
        .AddScoped<ClubService>()
        .AddScoped<SkillService>()
        .AddScoped<FriendlyService>()
        .AddScoped<ForumService>()
        .AddScoped<BetService>()
        .AddScoped<RecordService>()
        .AddScoped<FinanceService>()
        .AddScoped<ChampionshipService>()
        .AddScoped<PlayerProfileService>()
        .AddScoped<GameDayService>()
        .AddScoped<GameVotingService>()
        .AddScoped<TournamentService>()
        .AddScoped<HomeService>()
        .AddScoped<NotificationService>()
        .AddScoped<INotificationQueue, NotificationQueue>()
        .AddScoped<NotificationDelivery>()
        .AddScoped<ImageReportService>();
}
