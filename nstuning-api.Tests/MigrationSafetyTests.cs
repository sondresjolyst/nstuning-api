using System.Reflection;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using nstuning_api.Models;
using Xunit;

namespace nstuning_api.Tests;

public class MigrationSafetyTests
{
    private const string LastUnchecked = "20261228104438_AddCompanyCountry";

    // During a deploy the old pod still serves while the new pod migrates, so a change it cannot live with breaks its
    // requests. An id listed here must be the contract or backfill step of an expand and contract across two releases.
    private static readonly HashSet<string> AllowedContractSteps = [];

    [Fact]
    public void New_migrations_keep_the_schema_usable_by_the_previous_release()
    {
        var migrations = typeof(ApplicationDbContext).Assembly.GetTypes()
            .Where(t => typeof(Migration).IsAssignableFrom(t) && !t.IsAbstract)
            .Select(t => (Type: t, Id: t.GetCustomAttribute<MigrationAttribute>()?.Id))
            .Where(m => m.Id is not null)
            .ToList();
        Assert.NotEmpty(migrations);
        Assert.Contains(migrations, m => m.Id == LastUnchecked);

        var offending = migrations
            .Where(m => string.CompareOrdinal(m.Id, LastUnchecked) > 0 && !AllowedContractSteps.Contains(m.Id!))
            .SelectMany(m => ((Migration)Activator.CreateInstance(m.Type)!).UpOperations
                .Select(Problem)
                .OfType<string>()
                .Select(problem => $"{m.Id}: {problem}"))
            .ToList();

        Assert.Empty(offending);
    }

    private static string? Problem(MigrationOperation op) => op switch
    {
        DropTableOperation d => $"drops table {d.Name}",
        DropColumnOperation d => $"drops column {d.Table}.{d.Name}",
        RenameTableOperation r => $"renames table {r.Name} to {r.NewName}",
        RenameColumnOperation r => $"renames column {r.Table}.{r.Name} to {r.NewName}",
        RenameIndexOperation r => $"renames index {r.Name} to {r.NewName}",
        DropIndexOperation d => $"drops index {d.Name}",
        DropPrimaryKeyOperation d => $"drops primary key {d.Name}",
        DropUniqueConstraintOperation d => $"drops unique constraint {d.Name}",
        AddColumnOperation a when !a.IsNullable && a.DefaultValue is null && a.DefaultValueSql is null && a.ComputedColumnSql is null
            => $"adds required column {a.Table}.{a.Name} without a default",
        AlterColumnOperation a when Narrows(a) => $"narrows column {a.Table}.{a.Name}",
        AddCheckConstraintOperation c => $"adds check constraint {c.Name}",
        SqlOperation => "runs raw SQL",
        _ => null
    };

    private static bool Narrows(AlterColumnOperation a) =>
        (a.OldColumn.IsNullable && !a.IsNullable)
        || a.ClrType != a.OldColumn.ClrType
        || a.ColumnType != a.OldColumn.ColumnType
        || (a.MaxLength is int max && (a.OldColumn.MaxLength is null || max < a.OldColumn.MaxLength));
}
