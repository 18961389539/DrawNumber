using Microsoft.Data.Sqlite;

namespace DigitalPainting.Api.Data;

// 供运维脚本在备份/恢复后验证数据库可实际打开、结构完整。
public static class DbVerifier
{
    private static readonly string[] RequiredTables = ["Users", "Courses", "ResourceFiles", "Exams", "ExamRecords"];

    public static async Task<bool> VerifyAsync(string databasePath)
    {
        if (!File.Exists(databasePath))
        {
            Console.Error.WriteLine($"数据库不存在：{databasePath}");
            return false;
        }

        await using var conn = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly");
        await conn.OpenAsync();

        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA integrity_check;";
            var result = Convert.ToString(await cmd.ExecuteScalarAsync());
            if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine($"integrity_check 失败：{result}");
                return false;
            }
        }

        foreach (var table in RequiredTables)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name";
            cmd.Parameters.AddWithValue("$name", table);
            var exists = Convert.ToInt64(await cmd.ExecuteScalarAsync()) > 0;
            if (!exists)
            {
                Console.Error.WriteLine($"缺少关键表：{table}");
                return false;
            }
        }

        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT (SELECT COUNT(*) FROM Users), (SELECT COUNT(*) FROM __EFMigrationsHistory);";
            await using var reader = await cmd.ExecuteReaderAsync();
            await reader.ReadAsync();
            Console.WriteLine($"ok users={reader.GetInt64(0)} migrations={reader.GetInt64(1)}");
        }

        return true;
    }
}
