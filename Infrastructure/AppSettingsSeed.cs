using System.Data;
using Microsoft.EntityFrameworkCore;
using nstuning_api.Models;
using nstuning_api.Models.Admin;

namespace nstuning_api.Infrastructure
{
    /// <summary>Stores the default site settings row when the database has none.</summary>
    public static class AppSettingsSeed
    {
        private const string NpgsqlProvider = "Npgsql.EntityFrameworkCore.PostgreSQL";

        internal const long LockKey = 0x4E53_5455_4E00_0001;

        public static async Task SeedAppSettingsAsync(this IServiceProvider services, CancellationToken ct = default)
        {
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await SeedAsync(db, ct);
        }

        internal static async Task SeedAsync(ApplicationDbContext db, CancellationToken ct = default)
        {
            if (db.Database.ProviderName != NpgsqlProvider)
            {
                await InsertIfMissingAsync(db, ct);
                return;
            }

            // Two instances start side by side during a deploy. The second waits here and then finds the row.
            await db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
            {
                db.ChangeTracker.Clear();
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
                await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({LockKey})", token);
                await InsertIfMissingAsync(db, token);
                await transaction.CommitAsync(token);
            }, ct);
        }

        private static async Task InsertIfMissingAsync(ApplicationDbContext db, CancellationToken ct)
        {
            if (await db.AppSettings.AnyAsync(s => s.Id == 1, ct))
                return;
            db.AppSettings.Add(new AppSettings());
            await db.SaveChangesAsync(ct);
        }
    }
}
