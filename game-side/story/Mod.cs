// Mod "Story": other content for the missions of the game. CastMaker, REALMS, writes them in a folder realms/<name> whose realm.txt
// says change=1: mission*.json (same id as the mission of the game), deck*.json, texts.json and pictures. This same code is in each of these mods.
// Needs BattleREcast 1.18 or newer.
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
        LocalDoors.On(typeof(LocalShelves), "Sort", new Converter<object[], object>(Change));
    }

    static object Change(object[] a)
    {
        Dictionary<string, DefinitionBase> all = (Dictionary<string, DefinitionBase>)a[0];
        string home = Path.Combine(Application.persistentDataPath, "mods/realms");
        string[] folders = Directory.Exists(home) ? Directory.GetDirectories(home) : new string[0];
        Array.Sort(folders, string.CompareOrdinal);
        for (int i = 0; i < folders.Length; i++)
        {
            string sheet = Path.Combine(folders[i], "realm.txt");
            if (!File.Exists(sheet)) continue;
            string[] lines = File.ReadAllLines(sheet);
            if (Array.IndexOf(lines, "change=1") < 0) continue;
            string[] files = Directory.GetFiles(folders[i], "deck*.json");
            for (int j = 0; j < files.Length; j++)
            {
                try { Deck(all, files[j]); }
                catch (Exception e) { Note(home, files[j] + ": " + e.Message); }
            }
            files = Directory.GetFiles(folders[i], "mission*.json");
            for (int j = 0; j < files.Length; j++)
            {
                try { Mission(all, files[j], lines); Note(home, Path.GetFileName(folders[i]) + "/" + Path.GetFileName(files[j]) + " changed"); }
                catch (Exception e) { Note(home, files[j] + ": " + e.Message); }           // this one stays as in the game
            }
        }
        return LocalDoors.Go;
    }

    // The reader that BattleREcast uses for the files of its realms
    static object Read(string file, Type type)
    {
        return typeof(LocalRealms).GetMethod("Read", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).Invoke(null, new object[] { file, type });
    }

    static void Deck(Dictionary<string, DefinitionBase> all, string file)
    {
        DeckDefinition deck = (DeckDefinition)Read(file, typeof(DeckDefinition));
        for (int j = deck.DeckCards.Count - 1; j >= 0; j--) if (!all.ContainsKey(deck.DeckCards[j].CardDefId)) deck.DeckCards.RemoveAt(j);
        all[deck.Id] = deck;
    }

    static void Mission(Dictionary<string, DefinitionBase> all, string file, string[] lines)
    {
        MissionDefinition made = (MissionDefinition)Read(file, typeof(MissionDefinition));
        DefinitionBase found;
        MissionDefinition old = all.TryGetValue(made.Id, out found) ? found as MissionDefinition : null;
        if (old == null) throw new Exception("this mission is not in the game");
        for (int i = 0; i < made.enemyCharacterIDs.Count; i++) if (!all.ContainsKey(made.enemyCharacterIDs[i])) throw new Exception("enemy " + made.enemyCharacterIDs[i] + " is not installed");
        for (int i = 0; i < made.enemyDeckIDs.Count; i++) if (!all.ContainsKey(made.enemyDeckIDs[i])) throw new Exception("deck " + made.enemyDeckIDs[i] + " is missing");
        // The same object is kept, whoever already holds it sees the change
        for (Type t = typeof(MissionDefinition); t != null && t != typeof(object); t = t.BaseType)
        {
            FieldInfo[] f = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            for (int i = 0; i < f.Length; i++) f[i].SetValue(old, f[i].GetValue(made));
        }
        // Stage of a mod: LocalRealms holds the list
        FieldInfo stages = typeof(LocalRealms).GetField("stages", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        Dictionary<string, string> list = stages == null ? null : stages.GetValue(null) as Dictionary<string, string>;
        string start = "stage=" + Path.GetFileNameWithoutExtension(file) + ",";
        for (int i = 0; i < lines.Length; i++) if (list != null && lines[i].StartsWith(start)) list[made.Id] = lines[i].Substring(start.Length).Trim();
    }

    static void Note(string home, string text)
    {
        Debug.Log("STORY: " + text);
        try { File.AppendAllText(Path.Combine(home, "log.txt"), text + "\n"); }
        catch (Exception e) { Debug.LogException(e); }
    }
}
