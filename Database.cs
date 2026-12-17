using CronPaper.Models;
using Microsoft.Data.Sqlite;

namespace CronPaper.Infrastructure;

public class Database
{
    private readonly string _connectionString;

    public Database(string connectionString)
    {
        _connectionString = connectionString;
        Initialize();
    }

    private void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS selected_images (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    file_path TEXT NOT NULL UNIQUE,
    folder_path TEXT NOT NULL,
    file_name TEXT NOT NULL,
    file_size_bytes INTEGER NOT NULL,
    width_px INTEGER NOT NULL,
    height_px INTEGER NOT NULL,
    aspect_ratio TEXT NOT NULL,
    orientation TEXT NOT NULL,
    created_at TEXT NOT NULL,
    is_active INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE IF NOT EXISTS app_settings (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS wallpaper_log (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    executed_at TEXT NOT NULL,
    image_path TEXT NOT NULL,
    success INTEGER NOT NULL,
    error_message TEXT
);
";
        cmd.ExecuteNonQuery();
    }

    public List<SelectedImage> GetActiveImages()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"SELECT id, file_path, folder_path, file_name, file_size_bytes,
            width_px, height_px, aspect_ratio, orientation, created_at, is_active
            FROM selected_images WHERE is_active = 1 ORDER BY created_at";

        var images = new List<SelectedImage>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            images.Add(new SelectedImage
            {
                Id = reader.GetInt32(0),
                FilePath = reader.GetString(1),
                FolderPath = reader.GetString(2),
                FileName = reader.GetString(3),
                FileSizeBytes = reader.GetInt64(4),
                WidthPx = reader.GetInt32(5),
                HeightPx = reader.GetInt32(6),
                AspectRatio = reader.GetString(7),
                Orientation = reader.GetString(8),
                CreatedAt = DateTime.Parse(reader.GetString(9)),
                IsActive = reader.GetInt32(10) == 1
            });
        }
        return images;
    }

    public List<SelectedImage> GetAllImages()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"SELECT id, file_path, folder_path, file_name, file_size_bytes,
            width_px, height_px, aspect_ratio, orientation, created_at, is_active
            FROM selected_images ORDER BY created_at";

        var images = new List<SelectedImage>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            images.Add(new SelectedImage
            {
                Id = reader.GetInt32(0),
                FilePath = reader.GetString(1),
                FolderPath = reader.GetString(2),
                FileName = reader.GetString(3),
                FileSizeBytes = reader.GetInt64(4),
                WidthPx = reader.GetInt32(5),
                HeightPx = reader.GetInt32(6),
                AspectRatio = reader.GetString(7),
                Orientation = reader.GetString(8),
                CreatedAt = DateTime.Parse(reader.GetString(9)),
                IsActive = reader.GetInt32(10) == 1
            });
        }
        return images;
    }

    public bool ImageExists(string filePath)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(1) FROM selected_images WHERE file_path = @filePath";
        cmd.Parameters.AddWithValue("@filePath", filePath);

        var result = cmd.ExecuteScalar();
        return result != null && Convert.ToInt32(result) > 0;
    }

    public void AddImage(SelectedImage image)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO selected_images
(file_path, folder_path, file_name, file_size_bytes,
width_px, height_px, aspect_ratio, orientation,
created_at, is_active)
VALUES (@filePath, @folderPath, @fileName, @fileSizeBytes,
@widthPx, @heightPx, @aspectRatio, @orientation,
@createdAt, @isActive)";

        cmd.Parameters.AddWithValue("@filePath", image.FilePath);
        cmd.Parameters.AddWithValue("@folderPath", image.FolderPath);
        cmd.Parameters.AddWithValue("@fileName", image.FileName);
        cmd.Parameters.AddWithValue("@fileSizeBytes", image.FileSizeBytes);
        cmd.Parameters.AddWithValue("@widthPx", image.WidthPx);
        cmd.Parameters.AddWithValue("@heightPx", image.HeightPx);
        cmd.Parameters.AddWithValue("@aspectRatio", image.AspectRatio);
        cmd.Parameters.AddWithValue("@orientation", image.Orientation);
        cmd.Parameters.AddWithValue("@createdAt", image.CreatedAt.ToString("o"));
        cmd.Parameters.AddWithValue("@isActive", image.IsActive ? 1 : 0);

        cmd.ExecuteNonQuery();
    }

    public void SetImageActive(string filePath, bool isActive)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE selected_images SET is_active = @isActive WHERE file_path = @filePath";
        cmd.Parameters.AddWithValue("@isActive", isActive ? 1 : 0);
        cmd.Parameters.AddWithValue("@filePath", filePath);
        cmd.ExecuteNonQuery();
    }

    public void SetAllImagesInactive()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE selected_images SET is_active = 0";
        cmd.ExecuteNonQuery();
    }

    public string? GetSetting(string key)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT value FROM app_settings WHERE key = @key";
        cmd.Parameters.AddWithValue("@key", key);

        var result = cmd.ExecuteScalar();
        return result != null ? result.ToString() : null;
    }

    public void SetSetting(string key, string value)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO app_settings (key, value) VALUES (@key, @value)
ON CONFLICT(key) DO UPDATE SET value = @value";
        cmd.Parameters.AddWithValue("@key", key);
        cmd.Parameters.AddWithValue("@value", value);
        cmd.ExecuteNonQuery();
    }

    public int GetActiveImagesCount()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(1) FROM selected_images WHERE is_active = 1";
        var result = cmd.ExecuteScalar();
        return result != null ? Convert.ToInt32(result) : 0;
    }

    public void LogWallpaper(string imagePath, bool success, string? errorMessage = null)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
INSERT INTO wallpaper_log
(executed_at, image_path, success, error_message)
VALUES (@executedAt, @imagePath, @success, @errorMessage)";
        cmd.Parameters.AddWithValue("@executedAt", DateTime.UtcNow.ToString("o"));
        cmd.Parameters.AddWithValue("@imagePath", imagePath);
        cmd.Parameters.AddWithValue("@success", success ? 1 : 0);
        cmd.Parameters.AddWithValue("@errorMessage", (object?)errorMessage ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }
}
