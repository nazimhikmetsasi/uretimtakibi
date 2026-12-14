using System.Globalization;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using UretimTakibi.Application;

namespace UretimTakibi.Infrastructure.Migrations;

[DbContext(typeof(ProductionDbContext))]
[Migration("20261214141000_TurkishErpRoles")]
public sealed class TurkishErpRoles : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        ReconcileRole(migrationBuilder, ProductionRoles.Satis, "Sales", "SalesManager", "Satis");
        ReconcileRole(migrationBuilder, ProductionRoles.SatinAlma, "Purchasing", "SatinAlma");
        ReconcileRole(migrationBuilder, ProductionRoles.Muhasebe, "Accounting");
        ReconcileRole(migrationBuilder, ProductionRoles.UretimPlanlama, "UretimPlanlama");
        ReconcileRole(migrationBuilder, ProductionRoles.Yonetici, "Yonetici");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Preserve memberships and claims when rolling back the application.
        ReconcileRole(migrationBuilder, "Sales", ProductionRoles.Satis);
        ReconcileRole(migrationBuilder, "Purchasing", ProductionRoles.SatinAlma);
        ReconcileRole(migrationBuilder, "Accounting", ProductionRoles.Muhasebe);
        ReconcileRole(migrationBuilder, "UretimPlanlama", ProductionRoles.UretimPlanlama);
        ReconcileRole(migrationBuilder, "Yonetici", ProductionRoles.Yonetici);
    }

    private static void ReconcileRole(MigrationBuilder migrationBuilder, string name, params string[] legacyNames)
    {
        var normalizedName = name.ToUpperInvariant();
        var normalizedAliases = legacyNames
            .Append(name)
            .SelectMany(alias => new[]
            {
                alias.ToUpperInvariant(),
                alias.Replace('ı', 'i').ToUpperInvariant(),
                alias.ToUpper(CultureInfo.GetCultureInfo("tr-TR"))
            })
            .Distinct(StringComparer.Ordinal);
        var aliases = string.Join(", ", normalizedAliases.Select(alias => $"N'{alias.Replace("'", "''")}'"));
        migrationBuilder.Sql($"""
            DECLARE @roleId nvarchar(450) = (
                SELECT [Id] FROM [dbo].[AspNetRoles] WHERE [NormalizedName] = N'{normalizedName}'
            );

            IF @roleId IS NULL
                SELECT TOP (1) @roleId = [Id]
                FROM [dbo].[AspNetRoles]
                WHERE [NormalizedName] IN ({aliases})
                ORDER BY [Id];

            IF @roleId IS NULL
            BEGIN
                SET @roleId = CONVERT(nvarchar(36), NEWID());
                INSERT INTO [dbo].[AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp])
                VALUES (@roleId, N'{name}', N'{normalizedName}', CONVERT(nvarchar(36), NEWID()));
            END
            ELSE
            BEGIN
                INSERT INTO [dbo].[AspNetUserRoles] ([UserId], [RoleId])
                SELECT DISTINCT memberships.[UserId], @roleId
                FROM [dbo].[AspNetUserRoles] memberships
                JOIN [dbo].[AspNetRoles] roles ON roles.[Id] = memberships.[RoleId]
                WHERE roles.[Id] <> @roleId AND roles.[NormalizedName] IN ({aliases})
                  AND NOT EXISTS (
                      SELECT 1 FROM [dbo].[AspNetUserRoles] currentMembership
                      WHERE currentMembership.[RoleId] = @roleId AND currentMembership.[UserId] = memberships.[UserId]
                  );

                UPDATE claims SET claims.[RoleId] = @roleId
                FROM [dbo].[AspNetRoleClaims] claims
                JOIN [dbo].[AspNetRoles] roles ON roles.[Id] = claims.[RoleId]
                WHERE roles.[Id] <> @roleId AND roles.[NormalizedName] IN ({aliases});

                DELETE FROM [dbo].[AspNetRoles]
                WHERE [Id] <> @roleId AND [NormalizedName] IN ({aliases});

                UPDATE [dbo].[AspNetRoles]
                SET [Name] = N'{name}', [NormalizedName] = N'{normalizedName}',
                    [ConcurrencyStamp] = CONVERT(nvarchar(36), NEWID())
                WHERE [Id] = @roleId;
            END
            """);
    }
}
