using Microsoft.EntityFrameworkCore;
using nstuning_api.Infrastructure;
using Xunit;

namespace nstuning_api.Tests;

[Collection("postgres")]
public class AppSettingsSeedTests(PostgresDatabase postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Instances_that_start_together_store_one_row_and_none_fails()
    {
        await using var db = await postgres.NewContextAsync();
        var instances = Enumerable.Range(0, 8).Select(_ => postgres.NewContextOn(db)).ToList();
        try
        {
            using var start = new Barrier(instances.Count);
            await Task.WhenAll(instances.Select(instance => Task.Run(async () =>
            {
                start.SignalAndWait(Ct);
                await AppSettingsSeed.SeedAsync(instance, Ct);
            }, Ct)));
        }
        finally
        {
            foreach (var instance in instances)
                await instance.DisposeAsync();
        }

        Assert.Equal(1, await db.AppSettings.CountAsync(Ct));
    }

    [Fact]
    public async Task A_seed_waits_while_another_instance_holds_the_lock()
    {
        await using var db = await postgres.NewContextAsync();
        await using var other = postgres.NewContextOn(db);
        await using var held = await other.Database.BeginTransactionAsync(Ct);
        await other.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({AppSettingsSeed.LockKey})", Ct);

        var seed = AppSettingsSeed.SeedAsync(db, Ct);
        Assert.NotSame(seed, await Task.WhenAny(seed, Task.Delay(TimeSpan.FromMilliseconds(500), Ct)));

        await held.CommitAsync(Ct);
        await seed.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        Assert.Equal(1, await db.AppSettings.CountAsync(Ct));
    }
}
