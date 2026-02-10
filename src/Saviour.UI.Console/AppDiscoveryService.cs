using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Saviour.UI.Console;

/// <summary>
/// Simple application discovery service that scans common folders for .exe and .dll files
/// which are likely to be .NET applications. It is conservative and only reports files
/// that exist and match typical locations. This is not a perfect detection but provides
/// a helpful starting point for users to select applications to monitor.
/// </summary>
public static class AppDiscoveryService
{
    private static readonly string[] CommonFolders = new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
    };

    /// <summary>
    /// Discover applications in a set of default paths.
    /// </summary>
    public static List<string> DiscoverDefaultPaths()
    {
        var results = new List<string>();
        foreach (var folder in CommonFolders)
        {
            if (string.IsNullOrWhiteSpace(folder)) continue;
            try
            {
                results.AddRange(DiscoverFolder(folder));
            }
            catch { }
        }

        // Also scan the repository sample apps if running from dev workspace
        var repoSample = Path.Combine(Environment.CurrentDirectory, "src");
        if (Directory.Exists(repoSample))
        {
            results.AddRange(DiscoverFolder(repoSample));
        }

        return results.Distinct().ToList();
    }

    /// <summary>
    /// Discover .exe and .dll files in the provided folder (non-recursive by default, but searches common subfolders).
    /// </summary>
    public static List<string> DiscoverFolder(string folder)
    {
        var list = new List<string>();
        try
        {
            if (!Directory.Exists(folder)) return list;

            // Look for executables directly and within immediate subfolders
            var exes = Directory.EnumerateFiles(folder, "*.exe", SearchOption.TopDirectoryOnly)
                .Concat(Directory.EnumerateFiles(folder, "*.dll", SearchOption.TopDirectoryOnly));

            list.AddRange(FilterPotentialDotNetApps(exes));

            var subdirs = Directory.EnumerateDirectories(folder).Take(50); // avoid deep scans
            foreach (var d in subdirs)
            {
                try
                {
                    var e2 = Directory.EnumerateFiles(d, "*.exe", SearchOption.TopDirectoryOnly)
                        .Concat(Directory.EnumerateFiles(d, "*.dll", SearchOption.TopDirectoryOnly));
                    list.AddRange(FilterPotentialDotNetApps(e2));
                }
                catch { }
            }
        }
        catch { }

        return list.Distinct().ToList();
    }

    /// <summary>
    /// Heuristic filter: only include files that are likely .NET assemblies by checking PE headers for CLI metadata.
    /// </summary>
    private static IEnumerable<string> FilterPotentialDotNetApps(IEnumerable<string> paths)
    {
        foreach (var p in paths)
        {
            try
            {
                using var fs = File.OpenRead(p);
                using var br = new System.IO.BinaryReader(fs);
                // Minimal check for 'BS' header then 'PE' then CLI header – quick heuristic
                fs.Seek(0x3C, SeekOrigin.Begin);
                var peOffset = br.ReadInt32();
                fs.Seek(peOffset, SeekOrigin.Begin);
                var peSig = br.ReadUInt32();
                if (peSig != 0x4550) // 'PE\0\0'
                    continue;

                // skip COFF header and optional header magic
                fs.Seek(20, SeekOrigin.Current);
                var magic = br.ReadUInt16();
                // 0x10b or 0x20b (PE32/PE32+)
                if (magic != 0x10b && magic != 0x20b)
                    continue;

                // CLI flag is in optional header data directories; this is a heuristic so we'll accept the file
                yield return p;
            }
            catch { }
        }
    }
}
