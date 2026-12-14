using System.Text.RegularExpressions;
using Dapper;
using MySqlConnector;

namespace Bankwise.Api.Data;

/// <summary>
/// Automatically creates tables, constraints, indexes, sample data, views, and stored
/// procedures on an empty MySQL database (e.g., freshly provisioned Railway MySQL).
/// </summary>
public static class DatabaseInitializer
{
    public static async Task EnsureInitializedAsync(
        MySqlConnectionFactory factory,
        string contentRootPath,
        ILogger logger)
    {
        var dbDir = ResolveDatabaseDirectory(contentRootPath);
        if (dbDir is null)
        {
            logger.LogWarning("Database SQL directory not found; skipping auto-initialization.");
            return;
        }

        Exception? lastErr = null;
        for (var attempt = 1; attempt <= 8; attempt++)
        {
            try
            {
                await using var conn = factory.CreateConnection();
                await conn.OpenAsync();

                var hasCustomers = await conn.ExecuteScalarAsync<int>(
                    """
                    SELECT COUNT(*)
                    FROM information_schema.tables
                    WHERE table_schema = DATABASE()
                      AND table_name = 'customers';
                    """);

                if (hasCustomers > 0)
                {
                    logger.LogInformation("Database already initialized; skipping SQL seed.");
                    return;
                }

                logger.LogInformation("Fresh database detected. Running BANKWISE SQL initialization scripts from {Dir}...", dbDir);

                foreach (var scriptName in new[]
                {
                    "02_create_tables.sql",
                    "03_constraints_indexes.sql",
                    "04_sample_data.sql",
                    "06_views.sql"
                })
                {
                    var sql = await File.ReadAllTextAsync(Path.Combine(dbDir, scriptName));
                    var cleaned = StripDatabaseDirective(sql);
                    await ExecuteStatementsAsync(conn, cleaned);
                    logger.LogInformation("Executed {Script}", scriptName);
                }

                var procSql = await File.ReadAllTextAsync(Path.Combine(dbDir, "07_procedures.sql"));
                await ExecuteProceduresScriptAsync(conn, StripDatabaseDirective(procSql));
                logger.LogInformation("Executed 07_procedures.sql");
                return;
            }
            catch (Exception ex)
            {
                lastErr = ex;
                logger.LogWarning(ex, "Database initialization attempt {Attempt}/8 failed; retrying in 3s...", attempt);
                await Task.Delay(3000);
            }
        }

        if (lastErr is not null)
            logger.LogError(lastErr, "Database auto-initialization did not complete.");
    }

    private static string? ResolveDatabaseDirectory(string contentRootPath)
    {
        var localContainer = Path.Combine(contentRootPath, "database");
        if (Directory.Exists(localContainer)) return localContainer;

        var repoRelative = Path.GetFullPath(Path.Combine(contentRootPath, "..", "..", "database"));
        return Directory.Exists(repoRelative) ? repoRelative : null;
    }

    private static string StripDatabaseDirective(string sql)
        => Regex.Replace(sql, @"^\s*USE\s+bankwise_db\s*;\s*$", "", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    private static async Task ExecuteStatementsAsync(MySqlConnection conn, string sql)
    {
        await using var cmd = new MySqlCommand(sql, conn) { CommandTimeout = 180 };
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task ExecuteProceduresScriptAsync(MySqlConnection conn, string sql)
    {
        var normalized = Regex.Replace(sql, @"^\s*DELIMITER\s+\S+\s*$", "", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        var chunks = normalized.Split("$$", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var chunk in chunks)
        {
            var trimmed = chunk.Trim();
            if (string.IsNullOrWhiteSpace(trimmed)) continue;

            // Execute DROP PROCEDURE statements individually before CREATE PROCEDURE
            if (trimmed.Contains("DROP PROCEDURE", StringComparison.OrdinalIgnoreCase) &&
                !trimmed.Contains("CREATE PROCEDURE", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var stmt in trimmed.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (string.IsNullOrWhiteSpace(stmt)) continue;
                    await using var dropCmd = new MySqlCommand(stmt, conn) { CommandTimeout = 60 };
                    await dropCmd.ExecuteNonQueryAsync();
                }
                continue;
            }

            await using var cmd = new MySqlCommand(trimmed, conn) { CommandTimeout = 60 };
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
