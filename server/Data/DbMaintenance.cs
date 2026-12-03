using Microsoft.Data.Sqlite;

namespace DigitalPainting.Api.Data;

// 离线备份前置步骤：把 WAL 内容合并回主库，生成可直接复制的单文件快照。
public static class DbMaintenance
{
    public static async Task<bool> CheckpointAsync(string databasePath)
    {
        if (!File.Exists(databasePath))
        {
            Console.Error.WriteLine($"数据库不存在：{databasePath}");
            return false;
        }

        await using var conn = new SqliteConnection($"Data Source={databasePath}");
        await conn.OpenAsync();

        await using (var busy = conn.CreateCommand())
        {
            busy.CommandText = "PRAGMA busy_timeout = 5000;";
            await busy.ExecuteNonQueryAsync();
        }

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
        var raw = Convert.ToString(await cmd.ExecuteScalarAsync()) ?? "";
        var parts = raw.Split(',');
        if (parts.Length < 3)
        {
            Console.Error.WriteLine($"wal_checkpoint 返回格式异常：{raw}");
            return false;
        }

        var busyFlag = int.Parse(parts[0]);
        var logFrames = int.Parse(parts[1]);
        var checkpointed = int.Parse(parts[2]);

        // logFrames = -1 表示当前库不是 WAL 模式，没有需要合并的 WAL。
        if (logFrames >= 0 && (busyFlag != 0 || checkpointed != logFrames))
        {
            Console.Error.WriteLine($"wal_checkpoint 未完成：busy={busyFlag}, log={logFrames}, checkpointed={checkpointed}");
            return false;
        }

        var walPath = databasePath + "-wal";
        if (File.Exists(walPath) && new FileInfo(walPath).Length > 0)
        {
            Console.Error.WriteLine("WAL 中仍有未合并数据，离线备份中止。");
            return false;
        }

        Console.WriteLine($"ok checkpoint busy={busyFlag} log={logFrames} checkpointed={checkpointed}");
        return true;
    }
}
