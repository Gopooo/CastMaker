// Mod "Voices": other sounds and voices. CastMaker, SOUNDS, brings them in sounds/replaced/ with this same code:
//   <event>.wav                this sound of the game, for everyone
//   <event>@<number>.wav       what one Skylander says for this event ("number": its WwiseId). The noise that goes with it stays.
//   spell@<number>.wav      what one Skylander says when a spell is played. spell.txt: the sounds of these spells.
//   <...>#2.wav, #3...         other takes: one is chosen each time
// Needs BattleREcast 1.18 or newer. Only heard by who has the mod: nothing changes in the fight.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BattleMode;
using UnityEngine;

public static class Mod
{
    const string Speaker = "WwisePlayerCharacter";
    static Dictionary<string, int> takes = new Dictionary<string, int>();
    static Dictionary<string, bool> spells = new Dictionary<string, bool>();
    static List<string> waiting = new List<string>();
    static MethodInfo clip;
    static int who = -1, wait;

    public static void Start()
    {
        string folder = Path.Combine(Application.persistentDataPath, "mods/sounds/replaced");
        string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.wav") : new string[0];
        for (int i = 0; i < files.Length; i++)
        {
            string name = Path.GetFileNameWithoutExtension(files[i]);
            int cut = name.IndexOf('#');
            string key = cut < 0 ? name : name.Substring(0, cut);
            int n = 1;
            if (cut >= 0 && !int.TryParse(name.Substring(cut + 1), out n)) continue;
            int before;
            takes.TryGetValue(key, out before);
            takes[key] = Math.Max(before, n);
            waiting.Add("mods/replaced/" + name);
        }
        string list = Path.Combine(folder, "spell.txt");
        if (File.Exists(list)) foreach (string l in File.ReadAllLines(list)) if (l.Trim() != "") spells[l.Trim().ToLowerInvariant()] = true;
        Debug.Log("VOICES: " + files.Length + " files, " + takes.Count + " sounds");
        if (takes.Count == 0) return;
        clip = typeof(LocalMods).GetMethod("Clip", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        LocalDoors.On(typeof(AudioManager), "SetWwiseVariable", new Converter<object[], object>(Listen));
        LocalDoors.On(typeof(AudioManager), "Play", new Converter<object[], object>(Play));
    }

    // They are read one by one while nothing happens: reading a file in the middle of a fight stops the picture for a moment
    public static void Frame()
    {
        if (waiting.Count == 0 || clip == null || ++wait < 10) return;
        wait = 0;
        string name = waiting[waiting.Count - 1];
        waiting.RemoveAt(waiting.Count - 1);
        try { clip.Invoke(null, new object[] { name }); }
        catch (Exception e) { Debug.LogError("VOICES: " + name + ": " + e); }
    }

    // The game says which Skylander is about to make a noise
    static object Listen(object[] a)
    {
        if ((string)a[1] == Speaker) who = Mathf.RoundToInt((float)a[2]);
        return LocalDoors.Go;
    }

    // Play(string name, Transform from, float volume, bool music, string tag): the others all end here
    static object Play(object[] a)
    {
        if (a.Length != 6 || !(a[1] is string) || !(a[4] is bool) || (bool)a[4]) return LocalDoors.Go;
        string name = ((string)a[1]).ToLowerInvariant(), own = name + "@" + who;
        if (!takes.ContainsKey(own) && spells.ContainsKey(name)) own = "spell@" + who;
        bool all = takes.ContainsKey(name), mine = takes.ContainsKey(own);
        if (!all && !mine) return LocalDoors.Go;
        AudioManager m = (AudioManager)a[0];
        float volume = (float)a[3];
        object made = null;
        if (all) Take(m, name, volume);
        else
        {
            // number 0 is nobody: the game plays the noise, without the voice
            AkSoundEngine.SetRTPCValue(Speaker, 0f);
            try { made = LocalDoors.Original(a); }
            finally { AkSoundEngine.SetRTPCValue(Speaker, (float)who); }
        }
        if (mine) Take(m, own, volume);
        return made;
    }

    static void Take(AudioManager m, string key, float volume)
    {
        int n = UnityEngine.Random.Range(1, takes[key] + 1);
        LocalMods.Sound(m, "mods/replaced/" + key + (n == 1 ? "" : "#" + n), volume);
    }
}
