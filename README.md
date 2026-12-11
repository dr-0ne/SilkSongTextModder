# Silksong Text Modder

A mod that allows editing, overriding, and creation of new text items of Silksong's internal data. This can be used to change dialogue, names, tutorial text, menu items, etc.

[Original mod](https://www.nexusmods.com/hollowknightsilksong/mods/381) | [Upstream source](https://github.com/KyleNeubarth/SilkSongTextModder)

## FAQ

### How do I change text in my game?

1. Open `Hollow Knight Silksong_Data/Mods/TextModder/` inside the game folder. Thiss mod creates this folder on its first launch as well.
2. Next create a text file and call it whatever you want, for example `giveuptest.txt`.
3. Place the following text inside this newly created file: `EN>MainMenu>MAIN_QUIT>Give Up`.
4. Restart the game or switch languages and then return to English. The main menu's **Quit Game** button should read **Give Up** in English.

Each line follows `LANGUAGE>SHEET>ENTRY>TEXT`. Use a language code supported by Silksong, such as `EN` or `DE`. The sheet and entry IDs must be present. End a line with `>` to clear the text. Any further `>` characters are part of the replacement.

### How do I extract existing text from the game for reference?

1. Launch the game once to create `BepInEx/config/TextModder.cfg`.
2. Set `ExportTextSheets = true` under `[Export]` in that file and restart the game.
3. Open `BepInEx/TextModderExports/<language>.xml` to look up sheet names, entry IDs, and their current text. Switch the in-game language to export another language.

The export includes applied TextModder overrides and any mod entries already in the game's shared localization tables when the snapshot is taken. Each language load refreshes that language's export, so copy the XML out of the export folder before editing it. To reuse an export as an override, copy it into the override folder and keep the entries you want to change.

### Can I use XML files directly?

Absolootly! Put `.xml` and `.txt` files side by side in the same override folder. XML is useful for multiline text, exact whitespace, and blank values. For example, save this as `giveuptest.xml` to make the same change as the TXT example.

```xml
<textmodder language="EN">
  <sheet name="MainMenu">
    <entry name="MAIN_QUIT">Give Up</entry>
  </sheet>
</textmodder>
```

Add more `<sheet>` or `<entry>` elements as needed. For a single sheet, use `<entries language="EN" sheet="MainMenu">` as the root, or name a well-formed file with an `<entries>` root `EN_MainMenu.xml`. For game markup inside an entry, use an XML escape such as `&lt;br&gt;` or wrap the text in CDATA.

<details>
<summary><b>Advanced extraction from the game files</b></summary>  
<br>

Use this method to inspect original text assets directly. Silksong stores localized sheets as Unity TextAssets in `Hollow Knight Silksong_Data/resources.assets`. For example, `EN_Song` contains English text for Needolin songs.

1. Open the asset file in AssetRipper. If AssetRipper asks for a Unity version, use the version shown in the properties of your installed game executable.
2. Export the TextAssets for the language and sheets you want. Decode them with the Text Asset Decrypter. The original implementation was identified by inspecting `Assembly-CSharp.dll` with dnSpy.



The original decoding routine uses Rijndael in ECB mode with PKCS#7 padding.

```csharp
private static readonly byte[] _keyArray =
    Encoding.UTF8.GetBytes("UKu52ePUBwetZ9wNX88o54dnfKRu0T1l");

public static byte[] Decrypt(byte[] encryptedBytes)
{
    using (var cipher = new RijndaelManaged
    {
        Key = _keyArray,
        Mode = CipherMode.ECB,
        Padding = PaddingMode.PKCS7
    })
    {
        return cipher.CreateDecryptor().TransformFinalBlock(encryptedBytes, 0, encryptedBytes.Length);
    }
}
```

Some files in `DecryptedTextSheets` contain raw game markup. Escape it or wrap the replacement in CDATA before importing those sheets as XML. To convert a single-sheet XML file to TXT, drag it onto `sheet_parser.py` with Python installed or run `python sheet_parser.py EN_MainMenu.xml`. Keep the original `LANGUAGE_SHEET.xml` filename so the script can infer the language and sheet. It writes the TXT beside the XML. Use XML directly for multiline values or full in-game exports. [Python XML-to-TXT converter](https://github.com/dr-0ne/SilkSongTextModder/blob/5918b1513f48c8813968d6725258aa9b8ec58037/sheet_parser.py)

[AssetRipper](https://github.com/AssetRipper/AssetRipper) | [Text Asset Decrypter](https://github.com/KyleNeubarth/SilkSongTextAssetDecrypter) | [dnSpy](https://github.com/dnSpy/dnSpy)

</details>

### How do I package a text mod for other players?

1. Create a `.txt` or `.xml` override file the same way you would for your own game.
2. Put the override file at the root of your mod ZIP, beside `manifest.json`.
3. Add a file named exactly `TextModder` in that same folder, with no file extension. It can be empty.

If you publish on Thunderstore, list Text Modder as a dependency in `manifest.json`.

If several files target the same entry in the same language, the last loaded value wins. Text Modder sorts paths within each folder and loads personal overrides from `Hollow Knight Silksong_Data/Mods/TextModder/` after plugin overrides.

### Can I override text added by another mod?

Yes, if the mod puts its text in Silksong's shared localization tables. Use the same language, sheet, and entry IDs as the other mod. You can also define new sheets and entries for a mod to look up by those IDs.

### How do I override text loaded by I18N?

With I18N installed, use `Mods.<plugin ID>` as the sheet name and the entry ID from the mod's `languages` JSON files. For example, `EN>Mods.Example.Mod>ITEM_NAME>New item name` changes the English text for `ITEM_NAME`. XML overrides use the same sheet and entry IDs. [I18N on Thunderstore](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/I18N/)

I18N mod sheets follow I18N's language setting. Game sheets follow Silksong's selected language. Local overrides still take precedence, and XML exports include the resulting mod sheets.