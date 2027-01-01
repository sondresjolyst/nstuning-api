using System.Reflection;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using nstuning_api.Models;
using Xunit;

namespace nstuning_api.Tests;

public class MigrationSafetyTests
{
    private const string LastUnchecked = "20261228104438_AddCompanyCountry";

    // During a deploy the old pod still serves while the new pod migrates, so a drop or rename breaks the
    // old pod's queries. Do it as expand and contract across two releases, and list the contract migration here.
    private static readonly HashSet<string> AllowedContractSteps = [];

    [Fact]
    public void New_migrations_neither_drop_nor_rename_tables_or_columns()
    {
        var migrations = typeof(ApplicationDbContext).Assembly.GetTypes()
            .Where(t => typeof(Migration).IsAssignableFrom(t) && !t.IsAbstract)
            .Select(t => (Type: t, Id: t.GetCustomAttribute<MigrationAttribute>()?.Id))
            .Where(m => m.Id is not null)
            .ToList();
        Assert.Contains(migrations, m => m.Id == LastUnchecked);

        var offending = migrations
            .Where(m => string.CompareOrdinal(m.Id, LastUnchecked) > 0 && !AllowedContractSteps.Contains(m.Id!))
            .SelectMany(m => ((Migration)Activator.CreateInstance(m.Type)!).UpOperations
                .Where(op => op is DropTableOperation or DropColumnOperation or RenameTableOperation or RenameColumnOperation)
                .Select(op => $"{m.Id}: {Describe(op)}"))
            .ToList();

        Assert.Empty(offending);
    }

    private static string Describe(MigrationOperation op) => op switch
    {
        DropTableOperation d => $"drops table {d.Name}",
        DropColumnOperation d => $"drops column {d.Table}.{d.Name}",
        RenameTableOperation r => $"renames table {r.Name} to {r.NewName}",
        RenameColumnOperation r => $"renames column {r.Table}.{r.Name} to {r.NewName}",
        _ => op.GetType().Name
    };
}
