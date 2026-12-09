using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace JpgZaehler
{
    public sealed class FastDirectoryScanner
    {
        private sealed class ExtAccumulator
        {
            public long Count;
            public long Bytes;
        }

        public ScanResult Scan(ScanOptions options, IProgress<ScanProgress> progress, CancellationToken cancellationToken)
        {
            Stopwatch sw = Stopwatch.StartNew();
            string root = options.RootPath.TrimEnd('\\');
            if (root.Length == 2 && root[1] == ':')
            {
                root = root + "\\";
            }

            long matchedFiles = 0;
            long totalBytes = 0;
            long scannedFolders = 0;
            long skippedFolders = 0;
            string currentFolder = root;

            ConcurrentQueue<string> queue = new ConcurrentQueue<string>();
            ConcurrentBag<FolderStat> folderResults = new ConcurrentBag<FolderStat>();
            ConcurrentDictionary<string, ExtAccumulator> extStats =
                new ConcurrentDictionary<string, ExtAccumulator>(StringComparer.OrdinalIgnoreCase);

            int pendingDirs = 1;
            queue.Enqueue(root);

            int workerCount = options.IncludeSubfolders
                ? Math.Max(2, Math.Min(Environment.ProcessorCount, 8))
                : 1;

            SemaphoreSlim workAvailable = new SemaphoreSlim(1);
            object currentFolderLock = new object();

            // Background progress timer avoids flooding the UI thread on fast SSDs
            Timer progressTimer = null;
            if (progress != null)
            {
                progressTimer = new Timer(delegate
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }
                    string snapshotFolder;
                    lock (currentFolderLock)
                    {
                        snapshotFolder = currentFolder;
                    }
                    progress.Report(new ScanProgress
                    {
                        MatchedFiles = Interlocked.Read(ref matchedFiles),
                        TotalBytes = Interlocked.Read(ref totalBytes),
                        ScannedFolders = Interlocked.Read(ref scannedFolders),
                        SkippedFolders = Interlocked.Read(ref skippedFolders),
                        CurrentFolder = snapshotFolder
                    });
                }, null, 60, 80);
            }

            try
            {
                Task[] workers = new Task[workerCount];
                for (int i = 0; i < workerCount; i++)
                {
                    workers[i] = Task.Factory.StartNew(delegate
                    {
                        while (!cancellationToken.IsCancellationRequested)
                        {
                            try
                            {
                                workAvailable.Wait(cancellationToken);
                            }
                            catch (OperationCanceledException)
                            {
                                break;
                            }

                            if (Volatile.Read(ref pendingDirs) == 0)
                            {
                                break;
                            }

                            string dir;
                            if (!queue.TryDequeue(out dir))
                            {
                                continue;
                            }

                            try
                            {
                                lock (currentFolderLock)
                                {
                                    currentFolder = dir;
                                }

                                long dirFiles = 0;
                                long dirBytes = 0;
                                bool accessible = EnumerateDirectoryFast(
                                    dir,
                                    options,
                                    cancellationToken,
                                    extStats,
                                    out dirFiles,
                                    out dirBytes,
                                    delegate(string subDir)
                                    {
                                        Interlocked.Increment(ref pendingDirs);
                                        queue.Enqueue(subDir);
                                        workAvailable.Release();
                                    });

                                if (accessible)
                                {
                                    Interlocked.Increment(ref scannedFolders);
                                    if (dirFiles > 0)
                                    {
                                        Interlocked.Add(ref matchedFiles, dirFiles);
                                        Interlocked.Add(ref totalBytes, dirBytes);

                                        bool isRootDir = string.Equals(dir.TrimEnd('\\'), root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
                                        folderResults.Add(new FolderStat
                                        {
                                            FullPath = dir,
                                            RelativePath = GetRelativeLabel(root, dir),
                                            IsRoot = isRootDir,
                                            FileCount = dirFiles,
                                            TotalBytes = dirBytes
                                        });
                                    }
                                }
                                else
                                {
                                    Interlocked.Increment(ref skippedFolders);
                                }
                            }
                            finally
                            {
                                if (Interlocked.Decrement(ref pendingDirs) == 0)
                                {
                                    workAvailable.Release(workerCount);
                                }
                            }
                        }
                    }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                }

                Task.WaitAll(workers);
            }
            finally
            {
                if (progressTimer != null)
                {
                    progressTimer.Dispose();
                }
                workAvailable.Dispose();
            }

            sw.Stop();

            List<FolderStat> sortedFolders = new List<FolderStat>(folderResults);
            long finalCount = Interlocked.Read(ref matchedFiles);
            for (int i = 0; i < sortedFolders.Count; i++)
            {
                FolderStat fs = sortedFolders[i];
                fs.SharePercent = finalCount > 0 ? (fs.FileCount * 100.0) / finalCount : 0.0;
            }
            sortedFolders.Sort(delegate(FolderStat a, FolderStat b)
            {
                int cmp = b.FileCount.CompareTo(a.FileCount);
                if (cmp != 0)
                {
                    return cmp;
                }
                return string.Compare(a.RelativePath, b.RelativePath, StringComparison.CurrentCultureIgnoreCase);
            });

            List<ExtensionStat> sortedExts = new List<ExtensionStat>();
            foreach (KeyValuePair<string, ExtAccumulator> kvp in extStats)
            {
                long count = Interlocked.Read(ref kvp.Value.Count);
                long bytes = Interlocked.Read(ref kvp.Value.Bytes);
                if (count > 0)
                {
                    sortedExts.Add(new ExtensionStat
                    {
                        Extension = kvp.Key,
                        Count = count,
                        TotalBytes = bytes
                    });
                }
            }
            sortedExts.Sort(delegate(ExtensionStat a, ExtensionStat b)
            {
                return b.Count.CompareTo(a.Count);
            });

            return new ScanResult
            {
                RootPath = root,
                MatchedFiles = finalCount,
                TotalBytes = Interlocked.Read(ref totalBytes),
                ScannedFolders = Interlocked.Read(ref scannedFolders),
                SkippedFolders = Interlocked.Read(ref skippedFolders),
                ElapsedSeconds = sw.Elapsed.TotalSeconds,
                Cancelled = cancellationToken.IsCancellationRequested,
                Folders = sortedFolders,
                Extensions = sortedExts
            };
        }

        private static bool EnumerateDirectoryFast(
            string directoryPath,
            ScanOptions options,
            CancellationToken cancellationToken,
            ConcurrentDictionary<string, ExtAccumulator> extStats,
            out long matchedCount,
            out long matchedBytes,
            Action<string> onSubdirectory)
        {
            matchedCount = 0;
            matchedBytes = 0;

            string pattern = NativeMethods.CombineSearchPattern(directoryPath);
            NativeMethods.WIN32_FIND_DATA findData;

            IntPtr handle = NativeMethods.FindFirstFileExW(
                pattern,
                NativeMethods.FINDEX_INFO_LEVELS.FindExInfoBasic,
                out findData,
                NativeMethods.FINDEX_SEARCH_OPS.FindExSearchNameMatch,
                IntPtr.Zero,
                NativeMethods.FIND_FIRST_EX_LARGE_FETCH);

            if (handle == NativeMethods.INVALID_HANDLE_VALUE)
            {
                int err = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                if (err == 87) // ERROR_INVALID_PARAMETER fallback on legacy filesystems
                {
                    handle = NativeMethods.FindFirstFileExW(
                        pattern,
                        NativeMethods.FINDEX_INFO_LEVELS.FindExInfoStandard,
                        out findData,
                        NativeMethods.FINDEX_SEARCH_OPS.FindExSearchNameMatch,
                        IntPtr.Zero,
                        0);
                }
                if (handle == NativeMethods.INVALID_HANDLE_VALUE)
                {
                    return false;
                }
            }

            try
            {
                do
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }

                    string name = findData.cFileName;
                    if (string.IsNullOrEmpty(name) ||
                        (name.Length == 1 && name[0] == '.') ||
                        (name.Length == 2 && name[0] == '.' && name[1] == '.'))
                    {
                        continue;
                    }

                    uint attrs = findData.dwFileAttributes;
                    bool isHiddenOrSystem = (attrs & (NativeMethods.FILE_ATTRIBUTE_HIDDEN | NativeMethods.FILE_ATTRIBUTE_SYSTEM)) != 0;
                    if (options.SkipHidden && isHiddenOrSystem)
                    {
                        continue;
                    }

                    bool isDir = (attrs & NativeMethods.FILE_ATTRIBUTE_DIRECTORY) != 0;
                    if (isDir)
                    {
                        if (!options.IncludeSubfolders)
                        {
                            continue;
                        }
                        if (options.SkipReparsePoints && (attrs & NativeMethods.FILE_ATTRIBUTE_REPARSE_POINT) != 0)
                        {
                            continue;
                        }
                        onSubdirectory(NativeMethods.CombineChildPath(directoryPath, name));
                        continue;
                    }

                    int dotIndex = name.LastIndexOf('.');
                    if (dotIndex < 0 || dotIndex == name.Length - 1)
                    {
                        continue;
                    }

                    string ext = name.Substring(dotIndex);
                    if (!options.Extensions.Contains(ext))
                    {
                        continue;
                    }

                    long size = (((long)findData.nFileSizeHigh) << 32) | (uint)findData.nFileSizeLow;
                    matchedCount++;
                    matchedBytes += size;

                    string normalizedExt = ext.ToLowerInvariant();
                    ExtAccumulator acc = extStats.GetOrAdd(normalizedExt, delegate
                    {
                        return new ExtAccumulator();
                    });
                    Interlocked.Increment(ref acc.Count);
                    Interlocked.Add(ref acc.Bytes, size);
                }
                while (NativeMethods.FindNextFileW(handle, out findData));
            }
            finally
            {
                NativeMethods.FindClose(handle);
            }

            return true;
        }

        private static string GetRelativeLabel(string root, string folderPath)
        {
            string normalizedRoot = root.TrimEnd('\\');
            string normalizedFolder = folderPath.TrimEnd('\\');
            if (string.Equals(normalizedRoot, normalizedFolder, StringComparison.OrdinalIgnoreCase))
            {
                return "(Hauptordner)";
            }
            if (normalizedFolder.Length > normalizedRoot.Length + 1 &&
                normalizedFolder.StartsWith(normalizedRoot + "\\", StringComparison.OrdinalIgnoreCase))
            {
                return normalizedFolder.Substring(normalizedRoot.Length + 1);
            }
            return folderPath;
        }
    }
}
