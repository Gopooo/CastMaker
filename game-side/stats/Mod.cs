// Mod "Stats": other health and power for the characters of the game. Each mod made with CastMaker, Stats, brings a list in
// code/stats/<name>.txt and this same code. One line for each character:  <its id>=<health at rank 1,2,3>;<power at rank 1,2,3>
// Needs BattleREcast 1.18 or newer. Online, both players need the same mod.
using System;
using System.Collections.Generic;
using System.IO;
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
        string folder = Path.Combine(Application.persistentDataPath, "mods/code/stats");
        string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.txt") : new string[0];
        Array.Sort(files, string.CompareOrdinal);
        int count = 0;
        for (int i = 0; i < files.Length; i++)
        {
            string[] lines = File.ReadAllLines(files[i]);
            for (int j = 0; j < lines.Length; j++)
            {
                try { if (Line(all, lines[j].Trim())) count++; }
                catch (Exception e) { Debug.LogError("STATS: " + lines[j] + ": " + e.Message); }       // the others still change
            }
        }
        Debug.Log("STATS: " + count + " characters changed");
        return LocalDoors.Go;
    }

    static bool Line(Dictionary<string, DefinitionBase> all, string line)
    {
        int at = line.IndexOf('=');
        DefinitionBase found;
        if (at < 0 || line[0] == '#' || !all.TryGetValue(line.Substring(0, at).Trim(), out found)) return false;
        CharacterDefinition who = found as CharacterDefinition;
        if (who == null) return false;
        string[] part = line.Substring(at + 1).Split(';');
        int[] health = Numbers(part[0]);
        if (health != null) who.base_max_hp = new List<int>(health);
        int[] power = part.Length > 1 ? Numbers(part[1]) : null;
        if (power != null)
        {
            for (int i = 0; i < power.Length; i++) power[i] = -power[i];           // the game writes it as damage: below zero
            who.attackValue = power;
        }
        return true;
    }

    static int[] Numbers(string text)
    {
        if (text.Trim().Length == 0) return null;
        string[] part = text.Split(',');
        int[] n = new int[part.Length];
        for (int i = 0; i < n.Length; i++) n[i] = Math.Abs(int.Parse(part[i].Trim()));
        return n;
    }
}
