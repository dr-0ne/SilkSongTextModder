using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace SilkSongTextModder;

internal static class XmlTextSheets
{
    private const string EscapedTextEncoding = "xml-name";

    internal static void ReadOverrides(string file, string language, HashSet<string> supportedLanguages,
        List<(string Sheet, string Key, string Value)> fileEntries)
    {
        using var reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        // Keep spaces in replacements and line numbers for warnings.
        var root = XDocument.Load(reader, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo).Root!;
        if (root.Name != "textmodder" && root.Name != "entries")
        {
            Warn(file, root, "Expected a <textmodder> or <entries> root.");
            return;
        }

        string? fileLanguage = (string?)root.Attribute("language");
        string? sheetName = (string?)root.Attribute("sheet");
        if (root.Name == "entries")
        {
            // Older sheets name their language and sheet in the filename.
            string basename = Path.GetFileNameWithoutExtension(file);
            int separator = basename.IndexOf('_');
            if (separator > 0)
            {
                fileLanguage ??= basename.Substring(0, separator);
                sheetName ??= basename.Substring(separator + 1);
            }
        }

        if (string.IsNullOrWhiteSpace(fileLanguage))
        {
            Warn(file, root, "The XML file needs a language code.");
            return;
        }
        fileLanguage = fileLanguage.Trim();
        if (!supportedLanguages.Contains(fileLanguage))
        {
            Warn(file, root, $"Silksong does not support language code '{fileLanguage}'.");
            return;
        }
        if (!string.Equals(fileLanguage, language, StringComparison.OrdinalIgnoreCase)) return;

        // Single-sheet files and full exports share the same entry format.
        if (root.Name == "entries")
        {
            ReadEntries(file, root, sheetName, fileEntries);
            return;
        }

        foreach (var sheet in root.Elements("sheet"))
        {
            ReadEntries(file, sheet, ReadName(sheet), fileEntries);
        }
    }

    private static void ReadEntries(string file, XElement sheet, string? sheetName,
        List<(string Sheet, string Key, string Value)> fileEntries)
    {
        if (string.IsNullOrWhiteSpace(sheetName))
        {
            Warn(file, sheet, "The XML sheet needs a name.");
            return;
        }

        foreach (var entry in sheet.Elements("entry"))
        {
            string? key = ReadName(entry);
            if (string.IsNullOrWhiteSpace(key))
            {
                Warn(file, entry, "The XML entry needs a name.");
                continue;
            }
            if (entry.HasElements)
            {
                Warn(file, entry, "Escape markup in the replacement or put it in CDATA.");
                continue;
            }

            string value = entry.Value;
            if ((string?)entry.Attribute("encoding") == EscapedTextEncoding)
            {
                value = XmlConvert.DecodeName(value);
            }
            fileEntries.Add((sheetName, key, value));
        }
    }

    private static string? ReadName(XElement element) => (string?)element.Attribute("name") ??
        (element.Attribute("encoded-name") is XAttribute encoded ? XmlConvert.DecodeName(encoded.Value) : null);

    private static void Warn(string file, XElement element, string message)
    {
        int line = ((IXmlLineInfo)element).LineNumber;
        TextModderPlugin.TextModderLogger.LogWarning($"{file}:{line}: {message}");
    }

    internal static void Export(string language, Dictionary<string, Dictionary<string, string>> sheets)
    {
        string directory = Path.Combine(BepInEx.Paths.BepInExRootPath, "TextModderExports");
        string destination = Path.Combine(directory, language + ".xml");
        // Write the temporary file beside the export for safe replacement.
        string temporaryPath = Path.Combine(directory, Path.GetRandomFileName() + ".tmp");

        try
        {
            Directory.CreateDirectory(directory);
            var settings = new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                Indent = true,
                NewLineChars = "\n",
                // XML readers normalize literal carriage returns.
                NewLineHandling = NewLineHandling.Entitize
            };

            using (var writer = XmlWriter.Create(temporaryPath, settings))
            {
                writer.WriteStartElement("textmodder");
                writer.WriteAttributeString("language", language);
                foreach (var sheet in sheets.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    writer.WriteStartElement("sheet");
                    WriteName(writer, sheet.Key);
                    foreach (var entry in sheet.Value.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                    {
                        writer.WriteStartElement("entry");
                        WriteName(writer, entry.Key);
                        if (NeedsEncoding(entry.Value))
                        {
                            writer.WriteAttributeString("encoding", EscapedTextEncoding);
                            writer.WriteString(XmlConvert.EncodeName(entry.Value));
                        }
                        else writer.WriteString(entry.Value);
                        writer.WriteEndElement();
                    }
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();
            }

            // Keep the previous export if writing fails.
            if (File.Exists(destination)) File.Replace(temporaryPath, destination, null);
            else File.Move(temporaryPath, destination);
            TextModderPlugin.TextModderLogger.LogInfo($"Exported {sheets.Count} text sheets to '{destination}'.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or XmlException)
        {
            TextModderPlugin.TextModderLogger.LogWarning($"Could not export text sheets to '{destination}'. {exception.Message}");
            try
            {
                File.Delete(temporaryPath);
            }
            catch (Exception cleanupException) when (cleanupException is IOException or UnauthorizedAccessException)
            {
                TextModderPlugin.TextModderLogger.LogWarning($"Could not remove temporary export '{temporaryPath}'. {cleanupException.Message}");
            }
        }
    }

    private static void WriteName(XmlWriter writer, string name)
    {
        if (NeedsEncoding(name)) writer.WriteAttributeString("encoded-name", XmlConvert.EncodeName(name));
        else writer.WriteAttributeString("name", name);
    }

    private static bool NeedsEncoding(string value)
    {
        // Encode characters that XML 1.0 cannot store directly.
        try
        {
            XmlConvert.VerifyXmlChars(value);
            return false;
        }
        catch (XmlException)
        {
            return true;
        }
    }
}
