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
        CREATE TABLE IF NOT EXISTS items(id TEXT PRIMARY KEY, position INTEGER DEFAULT 0, watched INTEGER DEFAULT 0, favorite INTEGER DEFAULT 0, duration INTEGER DEFAULT 0);
        CREATE TABLE IF NOT EXISTS settings(key TEXT PRIMARY KEY, value TEXT NOT NULL);
        """;
        cmd.ExecuteNonQuery();
        EnsureDurationColumn();
    }

    void EnsureDurationColumn()
    {
        using var check = db.CreateCommand();
        check.CommandText = "PRAGMA table_info(items)";
        using var reader = check.ExecuteReader();
        while (reader.Read())
            if (string.Equals(reader.GetString(1), "duration", StringComparison.OrdinalIgnoreCase))
                return;
        using var alter = db.CreateCommand();
        alter.CommandText = "ALTER TABLE items ADD COLUMN duration INTEGER DEFAULT 0";
        alter.ExecuteNonQuery();
    }

    public void Record(string id, long ms, long durationMs = 0)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
        INSERT INTO items(id,position,watched,duration) VALUES($id,$p,$t,$d)
        ON CONFLICT(id) DO UPDATE SET position=$p,watched=$t,duration=CASE WHEN $d>0 THEN $d ELSE duration END
        """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$p", ms);
        cmd.Parameters.AddWithValue("$t", DateTime.UtcNow.Ticks);
        cmd.Parameters.AddWithValue("$d", Math.Max(0, durationMs));
        cmd.ExecuteNonQuery();
    }

    public void Toggle(string id)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT INTO items(id,favorite) VALUES($id,1) ON CONFLICT(id) DO UPDATE SET favorite=1-favorite";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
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
        cmd.CommandText = "SELECT id FROM items WHERE " + (favorites ? "favorite=1" : "watched>0") + " ORDER BY watched DESC";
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
