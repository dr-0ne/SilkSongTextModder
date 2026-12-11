using System;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using HarmonyLib;
using TeamCherry.Localization;

namespace SilkSongTextModder;

internal static class I18nCompatibility
{
    internal const string PluginId = "org.silksong-modding.i18n";

    [ThreadStatic] private static int _languageSwitchDepth;
    private static Func<LanguageCode?>? _getLanguageOverride;
    private static Dictionary<string, Dictionary<string, string>>? _appliedSheets;
    private static readonly Dictionary<string, SheetChanges> Changes = new();

    internal static bool Enabled { get; private set; }
    internal static bool IsModSheet(string name) => name.StartsWith("Mods.", StringComparison.Ordinal);
    internal static string GetLanguage(string gameLanguage) => _getLanguageOverride?.Invoke()?.ToString() ?? gameLanguage;

    internal static void TryPatch(Harmony harmony)
    {
        if (!Chainloader.PluginInfos.TryGetValue(PluginId, out var plugin) || plugin.Instance == null) return;

        try
        {
            var pluginType = plugin.Instance.GetType();
            var patches = pluginType.Assembly.GetType("Silksong.I18N.LanguagePatches");
            var reload = patches == null ? null : AccessTools.Method(patches, "LoadAllModSheets", Type.EmptyTypes);
            if (reload == null || !reload.IsStatic || reload.ReturnType != typeof(void))
            {
                TextModderPlugin.TextModderLogger.LogWarning("I18N's sheet reload hook could not be found.");
                return;
            }

            var getter = pluginType.GetProperty("LanguageOverride", typeof(LanguageCode?))?.GetGetMethod();
            if (getter != null)
            {
                _getLanguageOverride = (Func<LanguageCode?>)Delegate.CreateDelegate(typeof(Func<LanguageCode?>), plugin.Instance, getter);
            }

            harmony.Patch(reload,
                prefix: new HarmonyMethod(typeof(I18nCompatibility), nameof(BeforeModReload)),
                postfix: new HarmonyMethod(typeof(I18nCompatibility), nameof(AfterModReload)));
            Enabled = true;
            TextModderPlugin.TextModderLogger.LogInfo("I18N compatibility enabled.");
        }
        catch (Exception exception)
        {
            TextModderPlugin.TextModderLogger.LogWarning($"Could not enable I18N compatibility. {exception.Message}");
        }
    }

    // The main postfix handles language switches. The I18N hook handles its own reloads.
    internal static void BeginLanguageSwitch(out bool __state)
    {
        _languageSwitchDepth++;
        __state = true;
    }

    internal static Exception? EndLanguageSwitch(Exception? __exception, bool __state)
    {
        if (__state) _languageSwitchDepth--;
        return __exception;
    }

    private static void BeforeModReload()
    {
        if (!Enabled || _languageSwitchDepth != 0 || _appliedSheets is not { } tables ||
            !ReferenceEquals(tables, TextModderPlugin.GetCurrentSheets())) return;

        // Remove our old values before I18N reloads, even for sheets it will skip.
        foreach (var change in Changes)
        {
            if (!tables.TryGetValue(change.Key, out var sheet) || !ReferenceEquals(sheet, change.Value.Sheet)) continue;
            foreach (var entry in change.Value.Entries)
            {
                if (!sheet.TryGetValue(entry.Key, out string? current) || current != entry.Replacement) continue;
                if (entry.HadPrevious) sheet[entry.Key] = entry.Previous!;
                else sheet.Remove(entry.Key);
            }

            if (change.Value.Created && sheet.Count == 0) tables.Remove(change.Key);
        }
        Changes.Clear();
    }

    private static void AfterModReload()
    {
        if (Enabled && _languageSwitchDepth == 0) TextModderPlugin.ReloadI18nOverrides();
    }

    internal static void ApplyModOverrides(Dictionary<string, Dictionary<string, string>> currentSheets,
        Dictionary<string, Dictionary<string, string>> overrides, string language)
    {
        // Silksong replaces the entire table on a game language switch.
        _appliedSheets = currentSheets;
        Changes.Clear();
        int entryCount = 0;
        foreach (var sheet in overrides)
        {
            if (!IsModSheet(sheet.Key)) continue;

            bool created = !currentSheets.TryGetValue(sheet.Key, out var currentSheet);
            if (currentSheet == null)
            {
                currentSheet = new Dictionary<string, string>();
                currentSheets.Add(sheet.Key, currentSheet);
            }

            var change = new SheetChanges(currentSheet, created);
            Changes.Add(sheet.Key, change);
            foreach (var entry in sheet.Value)
            {
                bool hadPrevious = currentSheet.TryGetValue(entry.Key, out string? previous);
                change.Entries.Add((entry.Key, entry.Value, previous, hadPrevious));
                currentSheet[entry.Key] = entry.Value;
                entryCount++;
            }
        }

        if (entryCount > 0)
        {
            TextModderPlugin.TextModderLogger.LogInfo($"Applied {entryCount} I18N text overrides in {Changes.Count} sheets for {language}.");
        }
    }

    private sealed class SheetChanges(Dictionary<string, string> sheet, bool created)
    {
        internal Dictionary<string, string> Sheet { get; } = sheet;
        internal bool Created { get; } = created;
        internal List<(string Key, string Replacement, string? Previous, bool HadPrevious)> Entries { get; } = new();
    }
}