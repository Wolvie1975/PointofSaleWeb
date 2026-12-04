using System.Security.Cryptography;
using HealingHideaway.Data.Entities;
using HealingHideaway.Migrations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HealingHideaway.Core.Tests;

[CollectionDefinition("Database")]
public sealed class DatabaseCollection : ICollectionFixture<TestDatabaseFixture>;

public sealed class TestDatabaseFixture : IAsyncLifetime
{
    private static readonly TimeZoneInfo CentralTz = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        ConnectionString = Environment.GetEnvironmentVariable("HH_TEST_CONNECTION")
            ?? ReadEnvFileValue("HH_TEST_CONNECTION")
            ?? throw new InvalidOperationException(
                "HH_TEST_CONNECTION is not set in environment or .env.");

        var csb = new SqlConnectionStringBuilder(ConnectionString);
        if (!csb.InitialCatalog.EndsWith("_test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Refusing to run test fixture against '{csb.InitialCatalog}': database name must end in '_test'.");
        }

        await DropAllObjectsAsync(ConnectionString);

        if (!MigrationRunner.Run(ConnectionString, loadDevSampleData: true))
        {
            throw new InvalidOperationException("Failed to run migrations on test database.");
        }

        await EnsureAppRoleMemberAsync(ConnectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public HhDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<HhDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;
        return new HhDbContext(options);
    }

    public async Task ResetTransactionalDataAsync()
    {
        await using var conn = new SqlConnection(ConnectionString);
        await conn.OpenAsync();

        const string sql = """
            DELETE FROM hh.appointment_token;
            DELETE FROM hh.payment;
            DELETE FROM hh.booking;
            DELETE FROM hh.time_block;
            DELETE FROM hh.client_note;
            DELETE FROM hh.client;
            UPDATE hh.service SET is_visible = 1;
            UPDATE hh.service_option SET price_cents = NULL;
            """;

        await using var cmd = new SqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    public static DateTimeOffset Central(int year, int month, int day, int hour = 0, int minute = 0)
    {
        var local = new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, CentralTz.GetUtcOffset(local));
    }

    public static byte[] RandomTokenHash() => RandomNumberGenerator.GetBytes(32);

    private static async Task DropAllObjectsAsync(string connectionString)
    {
        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();

        const string dropSql = """
            DECLARE @sql NVARCHAR(MAX) = N'';

            -- Turn off system versioning on temporal tables in hh
            SELECT @sql += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name) + N' SET (SYSTEM_VERSIONING = OFF);' + CHAR(10)
            FROM sys.tables t
            WHERE t.schema_id = SCHEMA_ID('hh') AND t.temporal_type = 2;
            EXEC sp_executesql @sql;

            -- Drop views, functions, procedures in hh
            SET @sql = N'';
            SELECT @sql += N'DROP VIEW ' + QUOTENAME(SCHEMA_NAME(v.schema_id)) + N'.' + QUOTENAME(v.name) + N';' + CHAR(10)
            FROM sys.views v WHERE v.schema_id = SCHEMA_ID('hh');
            SELECT @sql += N'DROP FUNCTION ' + QUOTENAME(SCHEMA_NAME(o.schema_id)) + N'.' + QUOTENAME(o.name) + N';' + CHAR(10)
            FROM sys.objects o WHERE o.schema_id = SCHEMA_ID('hh') AND o.type IN ('FN','IF','TF');
            SELECT @sql += N'DROP PROCEDURE ' + QUOTENAME(SCHEMA_NAME(p.schema_id)) + N'.' + QUOTENAME(p.name) + N';' + CHAR(10)
            FROM sys.procedures p WHERE p.schema_id = SCHEMA_ID('hh');
            EXEC sp_executesql @sql;

            -- Drop foreign keys referencing or inside hh
            SET @sql = N'';
            SELECT @sql += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';' + CHAR(10)
            FROM sys.foreign_keys fk
            JOIN sys.tables t ON t.object_id = fk.parent_object_id
            WHERE t.schema_id = SCHEMA_ID('hh');
            EXEC sp_executesql @sql;

            -- Drop tables in hh and hh_history
            SET @sql = N'';
            SELECT @sql += N'DROP TABLE ' + QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name) + N';' + CHAR(10)
            FROM sys.tables t WHERE t.schema_id IN (SCHEMA_ID('hh'), SCHEMA_ID('hh_history'));
            EXEC sp_executesql @sql;

            IF OBJECT_ID('dbo.SchemaVersions', 'U') IS NOT NULL
                DROP TABLE dbo.SchemaVersions;

            IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'hh_app' AND type = 'R')
            BEGIN
                IF IS_ROLEMEMBER('hh_app', 'pos_web') = 1
                    ALTER ROLE hh_app DROP MEMBER pos_web;
                IF IS_ROLEMEMBER('hh_app', 'pos_kiosk') = 1
                    ALTER ROLE hh_app DROP MEMBER pos_kiosk;
                DROP ROLE hh_app;
            END;

            IF SCHEMA_ID('hh_history') IS NOT NULL DROP SCHEMA hh_history;
            IF SCHEMA_ID('hh') IS NOT NULL DROP SCHEMA hh;
            """;

        await using var cmd = new SqlCommand(dropSql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task EnsureAppRoleMemberAsync(string connectionString)
    {
        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();

        const string sql = """
            IF EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'pos_web')
                ALTER ROLE hh_app ADD MEMBER pos_web;
            """;

        await using var cmd = new SqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static string? ReadEnvFileValue(string key)
    {
        foreach (var startPath in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(startPath);
            while (dir is not null)
            {
                var envPath = Path.Combine(dir.FullName, ".env");
                if (File.Exists(envPath))
                {
                    foreach (var rawLine in File.ReadAllLines(envPath))
                    {
                        var line = rawLine.Trim();
                        if (line.Length == 0 || line.StartsWith('#'))
                            continue;

                        int eq = line.IndexOf('=');
                        if (eq <= 0)
                            continue;

                        if (!string.Equals(line[..eq].Trim(), key, StringComparison.Ordinal))
                            continue;

                        var val = line[(eq + 1)..].Trim();
                        if (val.Length >= 2 &&
                            ((val[0] == '"' && val[^1] == '"') || (val[0] == '\'' && val[^1] == '\'')))
                        {
                            val = val[1..^1];
                        }
                        return val;
                    }
                    return null;
                }
                dir = dir.Parent;
            }
        }
        return null;
    }
}
