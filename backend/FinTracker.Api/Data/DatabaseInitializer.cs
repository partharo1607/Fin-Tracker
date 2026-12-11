using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace FinTracker.Api.Data;

/// <summary>
/// On startup (when Database:AutoInitialize = true) creates the database if it
/// does not exist and runs the embedded 02_schema.sql, which is idempotent.
/// </summary>
public static class DatabaseInitializer
{
    public static async Task InitializeAsync(string connectionString, ILogger logger)
    {
        var csb = new SqlConnectionStringBuilder(connectionString);
        var dbName = csb.InitialCatalog;
        if (string.IsNullOrWhiteSpace(dbName))
            throw new InvalidOperationException("The connection string must specify a Database / Initial Catalog.");

        // 1. Create the database if needed (connect to master).
        var masterCsb = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };
        await using (var master = new SqlConnection(masterCsb.ConnectionString))
        {
            await master.OpenAsync();
            await using var cmd = master.CreateCommand();
            cmd.CommandText = $"IF DB_ID(@name) IS NULL EXEC('CREATE DATABASE [' + @safe + ']')";
            cmd.Parameters.AddWithValue("@name", dbName);
            cmd.Parameters.AddWithValue("@safe", dbName.Replace("]", "]]"));
            await cmd.ExecuteNonQueryAsync();
        }

        // 2. Run the schema script, batch by batch (split on GO lines).
        var script = ReadEmbeddedSchema();
        var batches = Regex.Split(script, @"^\s*GO\s*;?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)
                           .Where(b => !string.IsNullOrWhiteSpace(b));

        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();
        foreach (var batch in batches)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = batch;
            await cmd.ExecuteNonQueryAsync();
        }

        logger.LogInformation("Database '{Db}' is ready.", dbName);
    }

    private static string ReadEmbeddedSchema()
    {
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream("FinTracker.Schema.sql")
            ?? throw new InvalidOperationException("Embedded schema script not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
