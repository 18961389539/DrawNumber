using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace DigitalPainting.Api.Data;

public static class DbInitializer
{
    // 兼容早期由 EnsureCreated 创建的数据库：先将首个迁移登记为已应用，再执行后续迁移。
    public static async Task MigrateWithBaselineAsync(AppDbContext db)
    {
        var migrations = db.Database.GetMigrations().ToList();
        if (migrations.Count == 0) return;

        var hasHistory = await TableExistsAsync(db, "__EFMigrationsHistory");
        var hasSchema = await TableExistsAsync(db, "Users");

        if (!hasHistory && hasSchema)
        {
            await db.Database.ExecuteSqlRawAsync(
                """
                CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
                    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
                    "ProductVersion" TEXT NOT NULL
                );
                """);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT OR IGNORE INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ({0}, {1})",
                migrations[0], ProductInfo.GetVersion());
        }

        await db.Database.MigrateAsync();
    }

    private static async Task<bool> TableExistsAsync(AppDbContext db, string tableName)
    {
        var connection = db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose) await connection.OpenAsync();

        try
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(1) FROM sqlite_master WHERE type = 'table' AND name = $name";
            var param = cmd.CreateParameter();
            param.ParameterName = "$name";
            param.Value = tableName;
            cmd.Parameters.Add(param);
            var result = await cmd.ExecuteScalarAsync();
            return Convert.ToInt64(result) > 0;
        }
        finally
        {
            if (shouldClose) await connection.CloseAsync();
        }
    }
}
