using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using TeamCherry.Localization;

namespace SilkSongTextModder;

internal static class TextOverrideLoader
{
    private static readonly char[] FieldSeparator = ['>'];
    private static readonly HashSet<(string File, int LineNumber, string Text)> WarnedTextRows = new();

    internal static Dictionary<string, Dictionary<string, string>> Load(string language, string localDirectory)
    {
        // Read files again on each language load so edits take effect on reload.
        var overrides = new Dictionary<string, Dictionary<string, string>>();
        var supportedLanguages = new HashSet<string>(Language.GetLanguages(), StringComparer.OrdinalIgnoreCase);
        var fileEntries = new List<(string Sheet, string Key, string Value)>();
        string pluginRoot = BepInEx.Paths.PluginPath;
        foreach (string pluginDir in GetSortedPaths(pluginRoot, () => Directory.GetDirectories(pluginRoot)))
        {
            // Only plugins with the marker file opt in.
            if (!File.Exists(Path.Combine(pluginDir, "TextModder"))) continue;

            var options = new EnumerationOptions
            {
                AttributesToSkip = 0,
                IgnoreInaccessible = true,
                MatchType = MatchType.Win32,
                RecurseSubdirectories = true
            };
            foreach (string file in GetSortedPaths(pluginDir, () => Directory.EnumerateFiles(pluginDir, "*", options)
                .Where(path => path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || IsXml(path)).ToArray()))
            {
                ReadOverrideFile(file, language, supportedLanguages, fileEntries, overrides);
            }
        }

        // Local files load last so they win on duplicate entries.
        foreach (string file in GetSortedPaths(localDirectory, () => Directory.GetFiles(localDirectory)))
        {
            ReadOverrideFile(file, language, supportedLanguages, fileEntries, overrides);
        }

        return overrides;
    }

    private static string[] GetSortedPaths(string directory, Func<string[]> enumerate)
    {
        try
        {
            string[] paths = enumerate();
            // Keep duplicate resolution independent of filesystem order.
            Array.Sort(paths, StringComparer.Ordinal);
            return paths;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TextModderPlugin.TextModderLogger.LogWarning($"Could not list text overrides in '{directory}'. {exception.Message}");
            return [];
        }
    }

    private static bool IsXml(string path) => path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);

    private static void ReadOverrideFile(string file, string language, HashSet<string> supportedLanguages,
        List<(string Sheet, string Key, string Value)> fileEntries,
        Dictionary<string, Dictionary<string, string>> overrides)
    {
        // TXT and XML share the same per-file buffer and merge rules.
        fileEntries.Clear();
        try
        {
            if (IsXml(file))
            {
                XmlTextSheets.ReadOverrides(file, language, supportedLanguages, fileEntries);
            }
            else
            {
                ReadTextOverrideFile(file, language, supportedLanguages, fileEntries);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException)
        {
            TextModderPlugin.TextModderLogger.LogWarning($"Could not read text overrides from '{file}'. {exception.Message}");
            return;
        }

        // Commit a file only after it has been read in full.
        foreach (var entry in fileEntries)
        {
            if (!overrides.TryGetValue(entry.Sheet, out var sheet))
            {
                sheet = new Dictionary<string, string>();
                overrides.Add(entry.Sheet, sheet);
            }

            sheet[entry.Key] = entry.Value;
        }
    }

    private static void ReadTextOverrideFile(string file, string language, HashSet<string> supportedLanguages,
        List<(string Sheet, string Key, string Value)> fileEntries)
    {
        int lineNumber = 0;
        foreach (string line in File.ReadLines(file))
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;

            // Split only the first three separators. The value can be empty.
            string[] parts = line.Split(FieldSeparator, 4);
            if (parts.Length != 4)
            {
                WarnBadTextRow(file, lineNumber, line, "Expected language>sheet>entry>text.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1]) ||
                string.IsNullOrWhiteSpace(parts[2]))
            {
                WarnBadTextRow(file, lineNumber, line, "Language, sheet, and entry must be non-empty.");
                continue;
            }

            string entryLanguage = parts[0].Trim();
            if (!supportedLanguages.Contains(entryLanguage))
            {
                WarnBadTextRow(file, lineNumber, line, $"Silksong does not support language code '{entryLanguage}'.");
                continue;
            }

            if (string.Equals(entryLanguage, language, StringComparison.OrdinalIgnoreCase))
            {
                fileEntries.Add((parts[1], parts[2], parts[3]));
            }
        }
    }

    private static void WarnBadTextRow(string file, int lineNumber, string line, string message)
    {
        // Language reloads can read the same bad row many times.
        lock (WarnedTextRows)
        {
            if (!WarnedTextRows.Add((file, lineNumber, line))) return;
        }

        if (line.TrimStart().StartsWith("<", StringComparison.Ordinal))
        {
            message = "Unexpected XML markup in a text override. Use a well-formed .xml file or rewrite the row as language>sheet>entry>text.";
        }

        TextModderPlugin.TextModderLogger.LogWarning($"{file}:{lineNumber}: {message}");
    }
}
