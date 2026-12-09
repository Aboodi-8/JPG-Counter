using System;
using System.Collections.Generic;
using System.Globalization;

namespace JpgZaehler
{
    public sealed class ScanOptions
    {
        public string RootPath { get; set; }
        public HashSet<string> Extensions { get; set; }
        public bool IncludeSubfolders { get; set; }
        public bool SkipReparsePoints { get; set; }
        public bool SkipHidden { get; set; }

        public ScanOptions()
        {
            Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IncludeSubfolders = true;
            SkipReparsePoints = true;
            SkipHidden = false;
        }
    }

    public sealed class FolderStat
    {
        public string FullPath { get; set; }
        public string RelativePath { get; set; }
        public bool IsRoot { get; set; }
        public long FileCount { get; set; }
        public long TotalBytes { get; set; }
        public double SharePercent { get; set; }

        public string DisplayPath
        {
            get
            {
                if (IsRoot)
                {
                    return FormatHelper.IsEnglish ? "(Main folder)" : "(Hauptordner)";
                }
                return RelativePath;
            }
        }

        public string FileCountDisplay
        {
            get { return FormatHelper.FormatNumber(FileCount); }
        }

        public string SizeDisplay
        {
            get { return FormatHelper.FormatBytes(TotalBytes); }
        }

        public string ShareDisplay
        {
            get { return string.Format(FormatHelper.ActiveCulture, "{0:N1} %", SharePercent); }
        }
    }

    public sealed class ExtensionStat
    {
        public string Extension { get; set; }
        public long Count { get; set; }
        public long TotalBytes { get; set; }

        public string SummaryDisplay
        {
            get
            {
                return string.Format(
                    FormatHelper.ActiveCulture,
                    "{0}: {1:N0} ({2})",
                    Extension,
                    Count,
                    FormatHelper.FormatBytes(TotalBytes));
            }
        }
    }

    public sealed class ScanProgress
    {
        public long MatchedFiles { get; set; }
        public long TotalBytes { get; set; }
        public long ScannedFolders { get; set; }
        public long SkippedFolders { get; set; }
        public string CurrentFolder { get; set; }
    }

    public sealed class ScanResult
    {
        public string RootPath { get; set; }
        public long MatchedFiles { get; set; }
        public long TotalBytes { get; set; }
        public long ScannedFolders { get; set; }
        public long SkippedFolders { get; set; }
        public double ElapsedSeconds { get; set; }
        public bool Cancelled { get; set; }
        public List<FolderStat> Folders { get; set; }
        public List<ExtensionStat> Extensions { get; set; }

        public ScanResult()
        {
            Folders = new List<FolderStat>();
            Extensions = new List<ExtensionStat>();
        }
    }

    public static class FormatHelper
    {
        public static readonly CultureInfo GermanCulture = CultureInfo.GetCultureInfo("de-DE");
        public static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-US");
        public static bool IsEnglish { get; set; }

        public static CultureInfo ActiveCulture
        {
            get { return IsEnglish ? EnglishCulture : GermanCulture; }
        }

        public static string FormatNumber(long value)
        {
            return value.ToString("N0", ActiveCulture);
        }

        public static string FormatBytes(long bytes)
        {
            CultureInfo culture = ActiveCulture;
            if (bytes < 1024)
            {
                return string.Format(culture, "{0} B", bytes);
            }
            double kb = bytes / 1024.0;
            if (kb < 1024.0)
            {
                return string.Format(culture, "{0:N1} KB", kb);
            }
            double mb = kb / 1024.0;
            if (mb < 1024.0)
            {
                return string.Format(culture, "{0:N1} MB", mb);
            }
            double gb = mb / 1024.0;
            if (gb < 1024.0)
            {
                return string.Format(culture, "{0:N2} GB", gb);
            }
            double tb = gb / 1024.0;
            return string.Format(culture, "{0:N2} TB", tb);
        }

        public static string FormatDuration(double seconds)
        {
            CultureInfo culture = ActiveCulture;
            if (seconds < 1.0)
            {
                return string.Format(culture, "{0:N0} ms", Math.Max(1.0, seconds * 1000.0));
            }
            if (seconds < 60.0)
            {
                return string.Format(culture, IsEnglish ? "{0:N2} sec." : "{0:N2} Sek.", seconds);
            }
            TimeSpan ts = TimeSpan.FromSeconds(seconds);
            return string.Format(culture, "{0}m {1:00}s", (int)ts.TotalMinutes, ts.Seconds);
        }
    }
}
