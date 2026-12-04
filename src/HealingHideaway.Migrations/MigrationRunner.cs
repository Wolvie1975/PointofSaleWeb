using System.Reflection;
using DbUp;
using DbUp.Helpers;
using Microsoft.Data.SqlClient;

namespace HealingHideaway.Migrations;

public static class MigrationRunner
{
    public static bool Run(string connectionString, bool loadDevSampleData = false)
    {
        var csb = new SqlConnectionStringBuilder(connectionString);
        string dbName = csb.InitialCatalog;

        if (loadDevSampleData &&
            !dbName.EndsWith("_dev", StringComparison.OrdinalIgnoreCase) &&
            !dbName.EndsWith("_test", StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine(
                $"Refusing --dev-sample-data: database '{dbName}' does not end in '_dev' or '_test'.");
            return false;
        }

        Assembly assembly = Assembly.GetExecutingAssembly();
        const string scriptsPrefix = "HealingHideaway.Migrations.Scripts.";
        const string sampleDataResource = "HealingHideaway.Migrations.Dev.sample-data.sql";

        var upgrader = DeployChanges.To
            .SqlDatabase(connectionString)
            .WithScriptsEmbeddedInAssembly(
                assembly,
                name => name.StartsWith(scriptsPrefix, StringComparison.Ordinal))
            .WithTransactionPerScript()
            .LogToConsole()
            .Build();

        var result = upgrader.PerformUpgrade();
        if (!result.Successful)
        {
            Console.Error.WriteLine($"Migration failed: {result.Error}");
            return false;
        }

        if (loadDevSampleData)
        {
            Console.WriteLine("Running dev sample data...");
            var sampleUpgrader = DeployChanges.To
                .SqlDatabase(connectionString)
                .WithScriptsEmbeddedInAssembly(
                    assembly,
                    name => string.Equals(name, sampleDataResource, StringComparison.Ordinal))
                .JournalTo(new NullJournal())
                .WithTransactionPerScript()
                .LogToConsole()
                .Build();

            var sampleResult = sampleUpgrader.PerformUpgrade();
            if (!sampleResult.Successful)
            {
                Console.Error.WriteLine($"Sample data failed: {sampleResult.Error}");
                return false;
            }
        }

        return true;
    }
}
