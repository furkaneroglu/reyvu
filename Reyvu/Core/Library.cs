using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Text;
namespace Reyvu.Core;

public sealed class Library : IDisposable
{
    readonly SqliteConnection db;
    public Library(string path)
    {
        db = new(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
        CREATE TABLE IF NOT EXISTS items(id TEXT PRIMARY KEY, position INTEGER DEFAULT 0, watched INTEGER DEFAULT 0, favorite INTEGER DEFAULT 0, duration INTEGER DEFAULT 0, favorited_at INTEGER DEFAULT 0);
        CREATE TABLE IF NOT EXISTS settings(key TEXT PRIMARY KEY, value TEXT NOT NULL);
        """;
        cmd.ExecuteNonQuery();
        EnsureColumns();
    }

    void EnsureColumns()
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var check = db.CreateCommand())
        {
            check.CommandText = "PRAGMA table_info(items)";
            using var reader = check.ExecuteReader();
            while (reader.Read())
                existing.Add(reader.GetString(1));
        }
        if (!existing.Contains("duration"))
        {
            using var alter = db.CreateCommand();
            alter.CommandText = "ALTER TABLE items ADD COLUMN duration INTEGER DEFAULT 0";
            alter.ExecuteNonQuery();
        }
        if (!existing.Contains("favorited_at"))
        {
            using var alter = db.CreateCommand();
            alter.CommandText = "ALTER TABLE items ADD COLUMN favorited_at INTEGER DEFAULT 0";
            alter.ExecuteNonQuery();
        }
        if (!existing.Contains("series_id"))
        {
            using var alter = db.CreateCommand();
            alter.CommandText = "ALTER TABLE items ADD COLUMN series_id TEXT NOT NULL DEFAULT ''";
            alter.ExecuteNonQuery();
        }
    }

    public void Record(string id, long ms, long durationMs = 0, string seriesId = "")
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
        INSERT INTO items(id,position,watched,duration,series_id) VALUES($id,$p,$t,$d,$series)
        ON CONFLICT(id) DO UPDATE SET position=$p,watched=$t,duration=CASE WHEN $d>0 THEN $d ELSE duration END,
            series_id=CASE WHEN $series<>'' THEN $series ELSE series_id END
        """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$p", ms);
        cmd.Parameters.AddWithValue("$t", DateTime.UtcNow.Ticks);
        cmd.Parameters.AddWithValue("$series", seriesId);
        cmd.Parameters.AddWithValue("$d", Math.Max(0, durationMs));
        cmd.ExecuteNonQuery();
    }

    public void Toggle(string id)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
        INSERT INTO items(id,favorite,favorited_at) VALUES($id,1,$t)
        ON CONFLICT(id) DO UPDATE SET
            favorite=1-favorite,
            favorited_at=CASE WHEN favorite=0 THEN $t ELSE 0 END
        """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$t", DateTime.UtcNow.Ticks);
        cmd.ExecuteNonQuery();
    }

    public void RemoveFromHistory(string id)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "UPDATE items SET watched=0, position=0 WHERE id=$id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public void RemoveSeriesHistory(string seriesId, IEnumerable<string> legacyIds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(seriesId);
        using var transaction = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "UPDATE items SET watched=0, position=0 WHERE id=$id OR series_id=$id";
        var id = cmd.Parameters.AddWithValue("$id", seriesId);
        cmd.ExecuteNonQuery();
        cmd.CommandText = "UPDATE items SET watched=0, position=0 WHERE id=$id AND series_id=''";
        foreach (var episodeId in legacyIds.Distinct())
        {
            id.Value = episodeId;
            cmd.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public void ClearHistory()
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "UPDATE items SET watched=0, position=0 WHERE watched>0";
        cmd.ExecuteNonQuery();
    }

    public static bool IsCompleted((long Position, long Duration) progress) =>
        progress.Duration > 0 && progress.Position > 0 && (double)progress.Position / progress.Duration >= 0.95;

    public HashSet<string> GetFavoritesSet()
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id FROM items WHERE favorite=1";
        using var rows = cmd.ExecuteReader();
        while (rows.Read()) set.Add(rows.GetString(0));
        return set;
    }

    public Dictionary<string, (long Position, long Duration)> GetProgressMap()
    {
        var map = new Dictionary<string, (long Position, long Duration)>(StringComparer.Ordinal);
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id, position, duration FROM items WHERE watched>0 OR position>0";
        using var rows = cmd.ExecuteReader();
        while (rows.Read())
            map[rows.GetString(0)] = (rows.GetInt64(1), rows.GetInt64(2));
        return map;
    }

    public bool IsCompleted(string id)
    {
        long dur = Duration(id);
        if (dur <= 0) return false;
        long pos = Position(id);
        return pos > 0 && (double)pos / dur >= 0.95;
    }

    public long Position(string id)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT position FROM items WHERE id=$id";
        cmd.Parameters.AddWithValue("$id", id);
        return (long?)cmd.ExecuteScalar() ?? 0;
    }

    public long Duration(string id)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT duration FROM items WHERE id=$id";
        cmd.Parameters.AddWithValue("$id", id);
        return (long?)cmd.ExecuteScalar() ?? 0;
    }

    public List<string> Ids(bool favorites = false)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = favorites
            ? "SELECT id FROM items WHERE favorite=1 ORDER BY favorited_at DESC, watched DESC"
            : "SELECT id FROM items WHERE watched>0 ORDER BY watched DESC";
        using var rows = cmd.ExecuteReader();
        var list = new List<string>();
        while (rows.Read()) list.Add(rows.GetString(0));
        return list;
    }

    public string? GetSetting(string key)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT value FROM settings WHERE key=$k";
        cmd.Parameters.AddWithValue("$k", key);
        return cmd.ExecuteScalar() as string;
    }

    public void SetSetting(string key, string value)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT INTO settings(key,value) VALUES($k,$v) ON CONFLICT(key) DO UPDATE SET value=$v";
        cmd.Parameters.AddWithValue("$k", key);
        cmd.Parameters.AddWithValue("$v", value);
        cmd.ExecuteNonQuery();
    }

    public void SetSettings(IEnumerable<(string Key, string Value)> pairs)
    {
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "INSERT INTO settings(key,value) VALUES($k,$v) ON CONFLICT(key) DO UPDATE SET value=$v";
        var kParam = cmd.Parameters.Add("$k", SqliteType.Text);
        var vParam = cmd.Parameters.Add("$v", SqliteType.Text);
        foreach (var (key, value) in pairs)
        {
            kParam.Value = key;
            vParam.Value = value;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public static string Normalize(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";

        bool allAscii = true;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] >= 128)
            {
                allAscii = false;
                break;
            }
        }

        if (allAscii)
        {
            Span<char> buf = s.Length <= 256 ? stackalloc char[s.Length] : new char[s.Length];
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                buf[i] = c is >= 'A' and <= 'Z' ? (char)(c + 32) : c;
            }
            return new string(buf);
        }

        var mapped = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            mapped.Append(c switch
            {
                'ı' or 'İ' or 'I' => 'i',
                >= 'A' and <= 'Z' => (char)(c + 32),
                _ => char.ToLowerInvariant(c)
            });
        }

        var decomposed = mapped.ToString().Normalize(NormalizationForm.FormD);
        var result = new StringBuilder(decomposed.Length);
        for (int i = 0; i < decomposed.Length; i++)
        {
            char c = decomposed[i];
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                result.Append(c);
        }
        return result.ToString();
    }
    public void Dispose() => db.Dispose();
}
