using MySqlConnector;

namespace Bankwise.Api.Data;

/// <summary>
/// Provides parameterized MySQL connections from BANKWISE_DB_CONN, Railway MYSQL* env vars,
/// MYSQL_URL, or ConnectionStrings:BankwiseDb.
/// </summary>
public sealed class MySqlConnectionFactory
{
    private readonly string _connectionString;

    public MySqlConnectionFactory(IConfiguration configuration)
    {
        _connectionString = ResolveConnectionString(configuration);
    }

    public MySqlConnection CreateConnection() => new(_connectionString);

    private static string ResolveConnectionString(IConfiguration configuration)
    {
        var envConn = Environment.GetEnvironmentVariable("BANKWISE_DB_CONN");
        if (!string.IsNullOrWhiteSpace(envConn))
            return envConn;

        var host = Environment.GetEnvironmentVariable("MYSQLHOST");
        var user = Environment.GetEnvironmentVariable("MYSQLUSER");
        var pass = Environment.GetEnvironmentVariable("MYSQLPASSWORD")
                   ?? Environment.GetEnvironmentVariable("MYSQL_ROOT_PASSWORD");
        var db = Environment.GetEnvironmentVariable("MYSQLDATABASE")
                 ?? Environment.GetEnvironmentVariable("MYSQL_DATABASE")
                 ?? "railway";
        var portStr = Environment.GetEnvironmentVariable("MYSQLPORT") ?? "3306";

        if (!string.IsNullOrWhiteSpace(host) && !string.IsNullOrWhiteSpace(user) && pass is not null)
        {
            var builder = new MySqlConnectionStringBuilder
            {
                Server = host,
                Port = uint.TryParse(portStr, out var p) ? p : 3306,
                Database = db,
                UserID = user,
                Password = pass,
                AllowUserVariables = true,
                ConnectionTimeout = 30
            };
            return builder.ConnectionString;
        }

        var mysqlUrl = Environment.GetEnvironmentVariable("MYSQL_URL");
        if (!string.IsNullOrWhiteSpace(mysqlUrl) && Uri.TryCreate(mysqlUrl, UriKind.Absolute, out var uri))
        {
            var userInfo = uri.UserInfo.Split(':', 2);
            var builder = new MySqlConnectionStringBuilder
            {
                Server = uri.Host,
                Port = uri.Port > 0 ? (uint)uri.Port : 3306,
                Database = uri.AbsolutePath.TrimStart('/'),
                UserID = Uri.UnescapeDataString(userInfo[0]),
                Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "",
                AllowUserVariables = true,
                ConnectionTimeout = 30
            };
            return builder.ConnectionString;
        }

        return configuration.GetConnectionString("BankwiseDb")
               ?? throw new InvalidOperationException("No MySQL connection configuration found.");
    }
}
