namespace CronPaper.Models;

public record SelectedImage
{
    public int Id { get; init; }
    public string FilePath { get; init; } = string.Empty;
    public string FolderPath { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public int WidthPx { get; init; }
    public int HeightPx { get; init; }
    public string AspectRatio { get; init; } = string.Empty;
    public string Orientation { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public bool IsActive { get; init; } = true;
}

public record AppSetting
{
    public string Key { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
}

public record WallpaperLogEntry
{
    public int Id { get; init; }
    public DateTime ExecutedAt { get; init; }
    public string ImagePath { get; init; } = string.Empty;
    public bool Success { get; init; }
    public string? ErrorMessage { get; init; }
}

public record ScannedImage
{
    public string FilePath { get; init; } = string.Empty;
    public string FolderPath { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public int WidthPx { get; init; }
    public int HeightPx { get; init; }
    public string AspectRatio { get; init; } = string.Empty;
    public string Orientation { get; init; } = string.Empty;
}
