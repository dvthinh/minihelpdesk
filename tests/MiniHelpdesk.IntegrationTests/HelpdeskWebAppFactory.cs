using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace MiniHelpdesk.IntegrationTests;

public class HelpdeskWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestDatabaseName = "MiniHelpdeskDB_Test";

    private string _masterConnectionString = string.Empty;
    public string TestConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable("MINIHELPDESK_TEST_CONNECTION");
        TestConnectionString = string.IsNullOrWhiteSpace(configured)
            ? $"Server=localhost;Database={TestDatabaseName};Trusted_Connection=True;TrustServerCertificate=True;"
            : configured;

        var builder = new SqlConnectionStringBuilder(TestConnectionString);
        var targetDb = string.IsNullOrWhiteSpace(builder.InitialCatalog) ? TestDatabaseName : builder.InitialCatalog;

        if (string.Equals(targetDb, "MiniHelpdeskDB", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Integration tests must run against a dedicated test database, never the primary MiniHelpdeskDB.");
        }

        builder.InitialCatalog = "master";
        _masterConnectionString = builder.ConnectionString;

        await ResetAndInitializeTestDatabaseAsync(targetDb);
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configBuilder) =>
        {
            configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = TestConnectionString,
                ["Jwt:Key"] = "MiniHelpdesk-IntegrationTests-SigningKey-AtLeast32Chars!",
                ["Jwt:Issuer"] = "MiniHelpdesk.API",
                ["Jwt:Audience"] = "MiniHelpdesk.Client",
                ["Jwt:ExpirationMinutes"] = "60",
                ["Jwt:RefreshTokenExpirationDays"] = "7",
                ["Attachments:StoragePath"] = Path.Combine(Path.GetTempPath(), "MiniHelpdesk_IntegrationTest_Uploads"),
                ["VirusScanner:Provider"] = "BasicSignature",
                ["Notifications:Provider"] = "Log",
                ["SlaEscalation:Enabled"] = "false",
                ["Swagger:Enabled"] = "true"
            });
        });
    }

    private async Task ResetAndInitializeTestDatabaseAsync(string databaseName)
    {
        await using (var masterConn = new SqlConnection(_masterConnectionString))
        {
            await masterConn.OpenAsync();
            var createSql = $"""
                IF DB_ID(N'{databaseName}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{databaseName}];
                END
                CREATE DATABASE [{databaseName}];
                """;
            await using var cmd = new SqlCommand(createSql, masterConn);
            cmd.CommandTimeout = 60;
            await cmd.ExecuteNonQueryAsync();
        }

        var repoRoot = LocateRepositoryRoot();
        var scriptFiles = new[]
        {
            Path.Combine(repoRoot, "database", "002_CreateTables.sql"),
            Path.Combine(repoRoot, "database", "003_CreateIndexes.sql"),
            Path.Combine(repoRoot, "database", "004_CreateStoredProcedures.sql"),
            Path.Combine(repoRoot, "database", "005_SeedData.sql"),
            Path.Combine(repoRoot, "database", "006_EnterpriseFeatures.sql"),
            Path.Combine(repoRoot, "database", "007_CommentReplies.sql")
        };

        await using var testConn = new SqlConnection(TestConnectionString);
        await testConn.OpenAsync();

        foreach (var file in scriptFiles)
        {
            var content = await File.ReadAllTextAsync(file);
            var batches = Regex.Split(content, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            foreach (var batch in batches)
            {
                if (string.IsNullOrWhiteSpace(batch)) continue;
                await using var cmd = new SqlCommand(batch, testConn);
                cmd.CommandTimeout = 60;
                await cmd.ExecuteNonQueryAsync();
            }
        }
    }

    private static string LocateRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "MiniHelpdesk.sln")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate MiniHelpdesk.sln repository root.");
    }
}
