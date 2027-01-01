// Mod "Relics": relics that are not in the game. CastMaker writes the card as usual (cards/<name>.card) and what the relic does in
// cards/<name>_relic.json, a definition like those of the relics of the game. This same code is in each of these mods.
// Needs BattleREcast 1.18 or newer. Online, both players need the same mod.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

public static class Mod
{
    public static void Start()
    {
        // Called by the game with all its definitions, when they are read and before anything uses them
        LocalDoors.On(typeof(LocalShelves), "Sort", new Converter<object[], object>(Add));
    }

    static object Add(object[] a)
    {
        Dictionary<string, DefinitionBase> all = (Dictionary<string, DefinitionBase>)a[0];
        string folder = Path.Combine(Application.persistentDataPath, "mods/cards");
        string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*_relic.json") : new string[0];
        // The reader that BattleREcast uses for the files of its realms
        MethodInfo read = typeof(LocalRealms).GetMethod("Read", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        int count = 0;
        for (int i = 0; i < files.Length; i++)
        {
            try
            {
                RelicDefinition relic = (RelicDefinition)read.Invoke(null, new object[] { files[i], typeof(RelicDefinition) });
                if (relic == null || relic.Id == null || relic.Id.Length != 36 || all.ContainsKey(relic.Id)) continue;
                all.Add(relic.Id, relic);
                count++;
            }
            catch (Exception e) { Debug.LogError("RELICS: " + files[i] + ": " + e); }         // the others still work
        }
        Debug.Log("RELICS: " + count);
        return LocalDoors.Go;
    }
}
