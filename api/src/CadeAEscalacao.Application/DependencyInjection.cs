using CadeAEscalacao.Application.Championships;
using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.GameDays;
using CadeAEscalacao.Application.Home;
using CadeAEscalacao.Application.People;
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
        .AddScoped<ClubService>()
        .AddScoped<SkillService>()
        .AddScoped<TeamService>()
        .AddScoped<FriendlyService>()
        .AddScoped<ChampionshipService>()
        .AddScoped<PlayerProfileService>()
        .AddScoped<GameDayService>()
        .AddScoped<GameVotingService>()
        .AddScoped<TournamentService>()
        .AddScoped<HomeService>();
}
