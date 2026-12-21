using CadeAEscalacao.Infrastructure;
using Npgsql;

namespace CadeAEscalacao.Api.Tests;

public sealed class ConnectionTests
{
    [Fact]
    public void Tune_ClosesIdleConnectionsAndKeepsOpenOnesAlive()
    {
        var tuned = new NpgsqlConnectionStringBuilder(DependencyInjection.Tune("Host=banco.example.com;Database=postgres;SSL Mode=Require"));
        Assert.Equal((30, 60, 10, 10), (tuned.KeepAlive, tuned.ConnectionIdleLifetime, tuned.ConnectionPruningInterval, tuned.Timeout));
        Assert.Equal(("banco.example.com", SslMode.Require), (tuned.Host, tuned.SslMode));
    }

    [Fact]
    public void Tune_KeepsWhatTheConfigurationAlreadySays()
    {
        var tuned = new NpgsqlConnectionStringBuilder(DependencyInjection.Tune("Host=banco.example.com;Keepalive=5;Timeout=30"));
        Assert.Equal((5, 30, 60), (tuned.KeepAlive, tuned.Timeout, tuned.ConnectionIdleLifetime));
    }
}
