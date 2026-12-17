using System;
using System.IO;
using Xunit;
using Microsoft.Data.Sqlite;
using CronPaper;

namespace CronPaper.Tests;

public class ScannerTests
{
    [Fact]
    public void ScanFolder_RetornaApenasImagensSuportadas()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "cronpaper_test_" + Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);

        try
        {
            File.WriteAllBytes(Path.Combine(tempDir, "foto1.jpg"), new byte[] { 0xFF, 0xD8, 0xFF });
            File.WriteAllBytes(Path.Combine(tempDir, "foto2.png"), new byte[] { 0x89, 0x50, 0x4E });
            File.WriteAllBytes(Path.Combine(tempDir, "documento.txt"), new byte[] { 0x48, 0x65, 0x6C });
            File.WriteAllBytes(Path.Combine(tempDir, "foto3.webp"), new byte[] { 0x52, 0x49, 0x46, 0x46 });

            var images = Scanner.ScanFolder(tempDir);

            Assert.Equal(3, images.Count);
            Assert.Contains(Path.Combine(tempDir, "foto1.jpg"), images);
            Assert.Contains(Path.Combine(tempDir, "foto2.png"), images);
            Assert.Contains(Path.Combine(tempDir, "foto3.webp"), images);
            Assert.DoesNotContain(Path.Combine(tempDir, "documento.txt"), images);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ScanFolder_PastaVazia_RetornaListaVazia()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "cronpaper_test_empty_" + Guid.NewGuid().ToString());
        Directory.CreateDirectory(tempDir);

        try
        {
            var images = Scanner.ScanFolder(tempDir);
            Assert.Empty(images);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ScanFolder_PastaNaoExistente_RetornaListaVazia()
    {
        var images = Scanner.ScanFolder("/caminho/que/nao/existe");
        Assert.Empty(images);
    }
}

public class DatabaseTests : IDisposable
{
    private readonly SqliteConnection connection;
    private readonly string dbPath;

    public DatabaseTests()
    {
        dbPath = Path.Combine(Path.GetTempPath(), "cronpaper_db_test_" + Guid.NewGuid().ToString() + ".db");
        connection = new SqliteConnection($"Data Source={dbPath}");
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
CREATE TABLE selected_images (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    file_path TEXT NOT NULL UNIQUE,
    folder_path TEXT NOT NULL,
    file_name TEXT NOT NULL,
    created_at TEXT NOT NULL,
    is_active INTEGER NOT NULL DEFAULT 1
);
CREATE TABLE app_settings (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL
);
";
        cmd.ExecuteNonQuery();
    }

    public void Dispose()
    {
        connection.Close();
        try { File.Delete(dbPath); } catch { }
    }

    [Fact]
    public void AddImage_E_GetActiveImages_RetornaApenasAtivas()
    {
        AddImage(connection, "/img/a.jpg", "a.jpg", true);
        AddImage(connection, "/img/b.jpg", "b.jpg", false);
        AddImage(connection, "/img/c.jpg", "c.jpg", true);

        var active = GetActiveImagesFromDb(connection);

        Assert.Equal(2, active.Count);
        Assert.Contains("/img/a.jpg", active);
        Assert.Contains("/img/c.jpg", active);
        Assert.DoesNotContain("/img/b.jpg", active);
    }

    [Fact]
    public void ImageExists_RetornaCorretamente()
    {
        AddImage(connection, "/img/existe.jpg", "existe.jpg", true);

        Assert.True(ImageExists(connection, "/img/existe.jpg"));
        Assert.False(ImageExists(connection, "/img/nao_existe.jpg"));
    }

    [Fact]
    public void SetImageActive_DesativaECadastroNaoAparece()
    {
        AddImage(connection, "/img/toggle.jpg", "toggle.jpg", true);

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE selected_images SET is_active = 0 WHERE file_path = $path";
        cmd.Parameters.AddWithValue("$path", "/img/toggle.jpg");
        cmd.ExecuteNonQuery();

        var active = GetActiveImagesFromDb(connection);
        Assert.Empty(active);
    }

    [Fact]
    public void GetSetting_E_SetSetting_PersisteValor()
    {
        SetSetting(connection, "test_key", "test_value");
        var result = GetSetting(connection, "test_key");

        Assert.Equal("test_value", result);
    }

    [Fact]
    public void GetSetting_ChaveNaoExistente_RetornaNulo()
    {
        var result = GetSetting(connection, "nao_existe");
        Assert.Null(result);
    }

    private static void AddImage(SqliteConnection conn, string path, string name, bool active)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO selected_images (file_path, folder_path, file_name, created_at, is_active) VALUES ($path, $folder, $name, $date, $active)";
        cmd.Parameters.AddWithValue("$path", path);
        cmd.Parameters.AddWithValue("$folder", Path.GetDirectoryName(path));
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$date", DateTime.Now.ToString("o"));
        cmd.Parameters.AddWithValue("$active", active ? 1 : 0);
        cmd.ExecuteNonQuery();
    }

    private static bool ImageExists(SqliteConnection conn, string path)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(1) FROM selected_images WHERE file_path = $path";
        cmd.Parameters.AddWithValue("$path", path);
        return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
    }

    private static System.Collections.Generic.List<string> GetActiveImagesFromDb(SqliteConnection conn)
    {
        var images = new System.Collections.Generic.List<string>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT file_path FROM selected_images WHERE is_active = 1 ORDER BY created_at";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            images.Add(reader.GetString(0));
        return images;
    }

    private static void SetSetting(SqliteConnection conn, string key, string value)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO app_settings (key, value) VALUES ($key, $value) ON CONFLICT(key) DO UPDATE SET value = $value";
        cmd.Parameters.AddWithValue("$key", key);
        cmd.Parameters.AddWithValue("$value", value);
        cmd.ExecuteNonQuery();
    }

    private static string? GetSetting(SqliteConnection conn, string key)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM app_settings WHERE key = $key";
        cmd.Parameters.AddWithValue("$key", key);
        var result = cmd.ExecuteScalar();
        return result != null ? result.ToString() : null;
    }
}
