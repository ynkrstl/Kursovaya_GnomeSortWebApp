using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;

public class DBManager
{
    private string _dbPath;

    public DBManager()
    {
        _dbPath = Path.Combine(AppContext.BaseDirectory, "user_DB.db");
    }

    public void InitializeDatabase(string dbPath = null)
    {
        if (!string.IsNullOrEmpty(dbPath))
            _dbPath = dbPath;

        using var connection = new SqliteConnection($"Data Source={_dbPath}");
        connection.Open();

        var users = @"
        CREATE TABLE IF NOT EXISTS users (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            login TEXT UNIQUE NOT NULL,
            password_hash TEXT NOT NULL
        );";

        var history = @"
        CREATE TABLE IF NOT EXISTS sort_history (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            user_id INTEGER NOT NULL,
            input_array TEXT NOT NULL,
            result_array TEXT NOT NULL,
            execution_time_ms INTEGER NOT NULL
        );";

        new SqliteCommand(users, connection).ExecuteNonQuery();
        new SqliteCommand(history, connection).ExecuteNonQuery();
    }

    private static string Hash(string value)
    {
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
    }

    public bool RegisterUser(string login, string password)
    {
        try
        {
            using var c = new SqliteConnection($"Data Source={Path.GetFullPath(_dbPath)}");
            c.Open();

            var cmd = new SqliteCommand(
                "INSERT INTO users(login, password_hash) VALUES(@l,@p)", c);

            cmd.Parameters.AddWithValue("@l", login);
            cmd.Parameters.AddWithValue("@p", Hash(password));
            cmd.ExecuteNonQuery();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public int? AuthenticateUser(string login, string password)
    {
        using var c = new SqliteConnection($"Data Source={Path.GetFullPath(_dbPath)}");
        c.Open();

        var cmd = new SqliteCommand(
            "SELECT id FROM users WHERE login=@l AND password_hash=@p", c);

        cmd.Parameters.AddWithValue("@l", login);
        cmd.Parameters.AddWithValue("@p", Hash(password));

        var result = cmd.ExecuteScalar();
        return result == null ? null : Convert.ToInt32(result);
    }

    public bool ChangePassword(int userId, string newPassword)
    {
        using var c = new SqliteConnection($"Data Source={Path.GetFullPath(_dbPath)}");
        c.Open();

        var cmd = new SqliteCommand(
            "UPDATE users SET password_hash=@p WHERE id=@id", c);
        cmd.Parameters.AddWithValue("@p", Hash(newPassword));
        cmd.Parameters.AddWithValue("@id", userId);

        return cmd.ExecuteNonQuery() > 0;
    }

    public void SaveSortHistory(int userId, string input, string result, long time)
    {
        using var c = new SqliteConnection($"Data Source={Path.GetFullPath(_dbPath)}");
        c.Open();

        var cmd = new SqliteCommand(
            "INSERT INTO sort_history(user_id,input_array,result_array,execution_time_ms) VALUES(@u,@i,@r,@t)", c);

        cmd.Parameters.AddWithValue("@u", userId);
        cmd.Parameters.AddWithValue("@i", input);
        cmd.Parameters.AddWithValue("@r", result);
        cmd.Parameters.AddWithValue("@t", time);
        cmd.ExecuteNonQuery();
    }

    public List<(string Input, string Result, long Time)> GetSortHistory(int userId)
    {
        var list = new List<(string, string, long)>();
        using var c = new SqliteConnection($"Data Source={Path.GetFullPath(_dbPath)}");
        c.Open();

        var cmd = new SqliteCommand(
            "SELECT input_array, result_array, execution_time_ms FROM sort_history WHERE user_id=@id", c);
        cmd.Parameters.AddWithValue("@id", userId);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add((reader.GetString(0), reader.GetString(1), reader.GetInt64(2)));
        }
        return list;
    }

    public void DeleteSortHistory(int userId)
    {
        using var c = new SqliteConnection($"Data Source={Path.GetFullPath(_dbPath)}");
        c.Open();

        var cmd = new SqliteCommand(
            "DELETE FROM sort_history WHERE user_id=@id", c);
        cmd.Parameters.AddWithValue("@id", userId);
        cmd.ExecuteNonQuery();
    }
}
