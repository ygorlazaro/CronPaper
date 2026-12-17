using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CronPaper
{
    public static class Scanner
    {
        private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".bmp", ".webp"
        };

        public static List<string> ScanFolder(string folderPath, bool recursive = true)
        {
            var images = new List<string>();

            if (!Directory.Exists(folderPath))
                return images;

            var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            var files = Directory.GetFiles(folderPath, "*.*", searchOption)
                .Where(f => SupportedExtensions.Contains(Path.GetExtension(f).ToLower()));

            return files.ToList();
        }
    }
}
