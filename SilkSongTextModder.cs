using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TeamCherry.Localization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilkSongTextModder;

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency(I18nCompatibility.PluginId, BepInDependency.DependencyFlags.SoftDependency)]
public class TextModderPlugin : BaseUnityPlugin
{
    internal static readonly ManualLogSource TextModderLogger = new ManualLogSource(MyPluginInfo.PLUGIN_NAME);
    private static readonly string ModDir = Path.Combine(Application.dataPath, "Mods", "TextModder");
    private static FieldInfo? _entrySheetsField;
    private static TextModderPlugin? _instance;
    private ConfigEntry<bool>? _exportTextSheets;
    private Coroutine? _pendingExport;

    private void Awake()
    {
        BepInEx.Logging.Logger.Sources.Add(TextModderLogger);
        _instance = this;
        _exportTextSheets = Config.Bind("Export", "ExportTextSheets", false,
            "Write the active language's text sheets to BepInEx/TextModderExports when localization loads.");
        try
        {
            Directory.CreateDirectory(ModDir);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            TextModderLogger.LogWarning($"Could not create the local override directory '{ModDir}'. {exception.Message}");
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Wait for Unity before patching localization once.
        SceneManager.sceneLoaded -= OnSceneLoaded;
        DoPatch();
    }

    private static void DoPatch()
    {
        try
        {
            // Check patch compatibility.
            var target = AccessTools.Method(typeof(Language), "DoSwitch", [typeof(LanguageCode)]);
            var field = typeof(Language).GetField("_currentEntrySheets", BindingFlags.NonPublic | BindingFlags.Static);
            if (target is null || target.ReturnType != typeof(void) || !target.IsStatic ||
                field?.FieldType != typeof(Dictionary<string, Dictionary<string, string>>))
            {
                TextModderLogger.LogError("This Silksong build has an incompatible localization API. Text overrides are disabled.");
                return;
            }

            // Cache the field for later language switches.
            _entrySheetsField = field;
            var harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            I18nCompatibility.TryPatch(harmony);
            var postfix = new HarmonyMethod(typeof(TextModderPlugin), nameof(ApplyOverrides))
            {
                after = [I18nCompatibility.PluginId]
            };
            harmony.Patch(target, postfix: postfix,
                prefix: I18nCompatibility.Enabled ? new HarmonyMethod(typeof(I18nCompatibility), nameof(I18nCompatibility.BeginLanguageSwitch)) : null,
                finalizer: I18nCompatibility.Enabled ? new HarmonyMethod(typeof(I18nCompatibility), nameof(I18nCompatibility.EndLanguageSwitch)) : null);
            TextModderLogger.LogInfo("Harmony patching complete");
        }
        catch (Exception exception)
        {
            TextModderLogger.LogError($"Could not patch Silksong localization. Text overrides are disabled. {exception.Message}");
        }
    }

    private static void ApplyOverrides(LanguageCode __0)
    {
        // Harmony passes the newly selected language as __0.
        // The game has already rebuilt its sheets.
        if (GetCurrentSheets() is not { } currentSheets)
        {
            TextModderLogger.LogWarning("Silksong did not initialize its localization sheets. Skipping text overrides.");
            return;
        }

        string language = __0.ToString();
        var overrides = TextOverrideLoader.Load(language, ModDir);
        if (I18nCompatibility.Enabled)
        {
            // I18N can use a language different from the one used by the game.
            string modLanguage = I18nCompatibility.GetLanguage(language);
            var modOverrides = modLanguage == language ? overrides : TextOverrideLoader.Load(modLanguage, ModDir);
            I18nCompatibility.ApplyModOverrides(currentSheets, modOverrides, modLanguage);
        }

        int entryCount = 0;
        int sheetCount = 0;
        // Merge into the live sheets so unrelated entries stay available.
        foreach (var sheet in overrides)
        {
            if (I18nCompatibility.Enabled && I18nCompatibility.IsModSheet(sheet.Key)) continue;

            sheetCount++;
            entryCount += sheet.Value.Count;
            // A new sheet already contains all its entries.
            if (!currentSheets.TryGetValue(sheet.Key, out var currentSheet))
            {
                currentSheets.Add(sheet.Key, sheet.Value);
                continue;
            }

            foreach (var entry in sheet.Value)
            {
                currentSheet[entry.Key] = entry.Value;
            }
        }

        TextModderLogger.LogInfo($"Applied {entryCount} text overrides in {sheetCount} sheets for {language}.");
        _instance?.QueueExport(language);
    }

    internal static Dictionary<string, Dictionary<string, string>>? GetCurrentSheets() =>
        _entrySheetsField?.GetValue(null) as Dictionary<string, Dictionary<string, string>>;

    internal static void ReloadI18nOverrides()
    {
        if (GetCurrentSheets() is not { } currentSheets) return;

        string gameLanguage = Language.CurrentLanguage().ToString();
        string modLanguage = I18nCompatibility.GetLanguage(gameLanguage);
        I18nCompatibility.ApplyModOverrides(currentSheets, TextOverrideLoader.Load(modLanguage, ModDir), modLanguage);
        _instance?.QueueExport(gameLanguage);
    }

    private void QueueExport(string language)
    {
        if (_exportTextSheets?.Value != true) return;
        // Keep only the latest pending export when languages change quickly.
        if (_pendingExport != null) StopCoroutine(_pendingExport);
        _pendingExport = StartCoroutine(ExportAfterReload(language));
    }

    private IEnumerator ExportAfterReload(string language)
    {
        // Let other language patches finish first.
        yield return null;
        _pendingExport = null;
        if (_exportTextSheets?.Value == true && Language.CurrentLanguage().ToString() == language &&
            GetCurrentSheets() is { } sheets)
        {
            XmlTextSheets.Export(language, sheets);
        }
    }
}