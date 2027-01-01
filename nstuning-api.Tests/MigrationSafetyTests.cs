using System.Reflection;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using nstuning_api.Models;
using Xunit;

namespace nstuning_api.Tests;

public class MigrationSafetyTests
{
    private static readonly string[] Released =
    [
        "20260611154130_Initial",
        "20260611155959_AddHomePageContent",
        "20260611203753_AddBranding",
        "20260612165551_AddContentImagesAndCoverFk",
        "20260612171854_UseGuidContentImageId",
        "20260612175218_AddDailyStatSnapshots",
        "20260612184810_AddCarBrands",
        "20260612185800_AddVehicleCatalog",
        "20260612191400_AddCarVariants",
        "20260613075836_AddPasswordReset",
        "20260613094346_AddCompanyAddress",
        "20260616160437_AddDynoHubEngineFigures",
        "20260616170530_AddCompanyOrgAndVat",
        "20260616174820_AddContentImageVariants",
        "20260616190947_AddDynoDate",
        "20260617180504_DecoupleVehicleCatalog",
        "20260622180028_AddDynoRunDisplacementAndPressure",
        "20261015163157_SplitCompanyAddress",
        "20261016213750_ContentImageDimensions",
        "20261017070355_AddLegalPages",
        "20261017094446_MoveHomeContentToPageSections",
        "20261018081557_DropHomePageJson",
        "20261020141931_LegalPageRevisions",
        "20261228104438_AddCompanyCountry",
    ];

    // During a deploy the old pod still serves while the new pod migrates, so a change it cannot live with breaks its
    // requests. An id listed here must be the contract or backfill step of an expand and contract across two releases.
    private static readonly HashSet<string> AllowedContractSteps =
    [
        // Deletes repeated renditions and swaps the image index for a unique one led by the same column.
        // The previous release catches a failed rendition write and serves a stand-in rendition or the original.
        "20270101091406_UniqueContentImageVariantWidth",
    ];

    [Fact]
    public void New_migrations_keep_the_schema_usable_by_the_previous_release()
    {
        var migrations = typeof(ApplicationDbContext).Assembly.GetTypes()
            .Where(t => typeof(Migration).IsAssignableFrom(t) && !t.IsAbstract)
            .Select(t => (Type: t, Id: t.GetCustomAttribute<MigrationAttribute>()?.Id))
            .Where(m => m.Id is not null)
            .ToList();
        Assert.NotEmpty(Released);
        Assert.All(Released, id => Assert.Contains(migrations, m => m.Id == id));

        var offending = migrations
            .Where(m => !Released.Contains(m.Id) && !AllowedContractSteps.Contains(m.Id!))
            .SelectMany(m => ((Migration)Activator.CreateInstance(m.Type)!).UpOperations
                .Select(Problem)
                .OfType<string>()
                .Select(problem => $"{m.Id}: {problem}"))
            .ToList();

        Assert.Empty(offending);
    }

    [Fact]
    public void The_rules_flag_changes_the_previous_release_cannot_run_against()
    {
        Assert.NotNull(Problem(new DropTableOperation { Name = "Cars" }));
        Assert.NotNull(Problem(new AddColumnOperation { Table = "Cars", Name = "Vin", ClrType = typeof(string), IsNullable = false }));
        Assert.NotNull(Problem(new AlterColumnOperation
        {
            Table = "Cars",
            Name = "Vin",
            ClrType = typeof(string),
            IsNullable = false,
            OldColumn = new AddColumnOperation { Table = "Cars", Name = "Vin", ClrType = typeof(string), IsNullable = true }
        }));
        Assert.NotNull(Problem(new AlterColumnOperation
        {
            Table = "Cars",
            Name = "Vin",
            ClrType = typeof(string),
            IsNullable = false,
            OldColumn = new AddColumnOperation { Table = "Cars", Name = "Vin", ClrType = typeof(string), IsNullable = false, DefaultValue = "" }
        }));
        Assert.NotNull(Problem(new SqlOperation { Sql = "UPDATE \"Cars\" SET \"Vin\" = ''" }));
        Assert.NotNull(Problem(new DropColumnOperation { Table = "Cars", Name = "Vin" }));
        Assert.NotNull(Problem(new DropIndexOperation { Table = "Cars", Name = "IX_Cars_Vin" }));
        Assert.NotNull(Problem(new DropPrimaryKeyOperation { Table = "Cars", Name = "PK_Cars" }));
        Assert.NotNull(Problem(new DropUniqueConstraintOperation { Table = "Cars", Name = "AK_Cars_Vin" }));
        Assert.NotNull(Problem(new RenameTableOperation { Name = "Cars", NewName = "Vehicles" }));
        Assert.NotNull(Problem(new RenameColumnOperation { Table = "Cars", Name = "Vin", NewName = "ChassisNumber" }));
        Assert.NotNull(Problem(new RenameIndexOperation { Table = "Cars", Name = "IX_Cars_Vin", NewName = "IX_Cars_ChassisNumber" }));
        Assert.NotNull(Problem(new AddCheckConstraintOperation { Table = "Cars", Name = "CK_Cars_Vin", Sql = "length(\"Vin\") = 17" }));
        Assert.NotNull(Problem(new AlterColumnOperation
        {
            Table = "Cars",
            Name = "Vin",
            ClrType = typeof(string),
            MaxLength = 17,
            IsNullable = true,
            OldColumn = new AddColumnOperation { Table = "Cars", Name = "Vin", ClrType = typeof(string), MaxLength = 50, IsNullable = true }
        }));
        Assert.NotNull(Problem(new AlterColumnOperation
        {
            Table = "Cars",
            Name = "Mileage",
            ClrType = typeof(int),
            IsNullable = true,
            OldColumn = new AddColumnOperation { Table = "Cars", Name = "Mileage", ClrType = typeof(long), IsNullable = true }
        }));
        Assert.NotNull(Problem(new AlterColumnOperation
        {
            Table = "Cars",
            Name = "Mileage",
            ClrType = typeof(int),
            ColumnType = "smallint",
            IsNullable = true,
            OldColumn = new AddColumnOperation { Table = "Cars", Name = "Mileage", ClrType = typeof(int), ColumnType = "integer", IsNullable = true }
        }));

        Assert.Null(Problem(new AddColumnOperation { Table = "Cars", Name = "Vin", ClrType = typeof(string), IsNullable = true }));
        Assert.Null(Problem(new AlterColumnOperation
        {
            Table = "Cars",
            Name = "Vin",
            ClrType = typeof(string),
            ColumnType = "text",
            IsNullable = true,
            OldColumn = new AddColumnOperation { Table = "Cars", Name = "Vin", ClrType = typeof(string), IsNullable = true }
        }));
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

    private static bool Narrows(AlterColumnOperation a)
    {
        var old = a.OldColumn;
        return (old.IsNullable && !a.IsNullable)
            || (a.ClrType is not null && old.ClrType is not null && a.ClrType != old.ClrType)
            || (a.ColumnType is not null && old.ColumnType is not null && a.ColumnType != old.ColumnType)
            || (a.MaxLength is int max && (old.MaxLength is null || max < old.MaxLength))
            || (!a.IsNullable && (old.DefaultValue is not null || old.DefaultValueSql is not null)
                && a.DefaultValue is null && a.DefaultValueSql is null);
    }
}
