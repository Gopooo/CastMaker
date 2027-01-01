// Mod "Skins": new pictures for the models. Each mod made with CastMaker, Textures, brings its pictures in
// battlemode/textures/<file of the character>/<name of the picture>.png and this same code. Needs BattleREcast 1.18 or newer.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class Mod
{
    static string root;
    static Dictionary<string, Texture2D> made = new Dictionary<string, Texture2D>();
    static string[] slots = { "_MainTex", "_SpecTex", "_BumpMap", "_Illum", "_GlowTex", "_Decal" };

    public static void Start()
    {
        root = Path.Combine(Application.persistentDataPath, "mods/battlemode/textures");
        if (Directory.Exists(root)) LocalDoors.On(typeof(AssetBundleManager), "LoadAssetBundleWithDependencies", new Converter<object[], object>(Load));
    }

    // AssetBundleManager.LoadAssetBundleWithDependencies(string name): the first file is the one asked for
    static object Load(object[] a)
    {
        AssetBundle[] all = (AssetBundle[])LocalDoors.Original(a);
        try
        {
            string name = ((string)a[1]).ToLowerInvariant();
            if (name.StartsWith("battlemode/characters/") && all.Length > 0 && all[0] != null)
            {
                name = name.Substring(22);
                if (name.EndsWith(".slq") || name.EndsWith(".shq")) name = name.Substring(0, name.Length - 4);
                string folder = Path.Combine(root, name);
                if (Directory.Exists(folder)) Paint(all[0], folder);
            }
        }
        catch (Exception e) { Debug.LogError("SKINS: " + e); }              // the character keeps its own pictures
        return all;
    }

    static void Paint(AssetBundle bundle, string folder)
    {
        GameObject[] models = bundle.LoadAllAssets<GameObject>();
        for (int i = 0; i < models.Length; i++)
        {
            Renderer[] parts = models[i].GetComponentsInChildren<Renderer>(true);
            for (int j = 0; j < parts.Length; j++)
            {
                Material[] materials = parts[j].sharedMaterials;
                for (int k = 0; k < materials.Length; k++)
                    for (int s = 0; s < slots.Length && materials[k] != null; s++)
                    {
                        if (!materials[k].HasProperty(slots[s])) continue;
                        Texture old = materials[k].GetTexture(slots[s]);
                        Texture2D now = old == null ? null : Picture(folder, old);
                        if (now != null && now != old) materials[k].SetTexture(slots[s], now);
                    }
            }
        }
    }

    static Texture2D Picture(string folder, Texture old)
    {
        string file = Path.Combine(folder, Clean(old.name) + ".png");
        Texture2D t;
        if (made.TryGetValue(file, out t) && (t != null || !File.Exists(file))) return t;
        t = null;
        if (File.Exists(file))
        {
            t = new Texture2D(4, 4, TextureFormat.ARGB32, true);
            t.LoadImage(File.ReadAllBytes(file));
            t.name = old.name;
            t.wrapMode = old.wrapMode;
            t.filterMode = old.filterMode;
            t.anisoLevel = old.anisoLevel;
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
        }
        made[file] = t;
        return t;
    }

    // Same rule in CastMaker: letters, digits, space . _ -
    static string Clean(string name)
    {
        char[] c = name.ToCharArray();
        for (int i = 0; i < c.Length; i++) if (!(c[i] >= 'a' && c[i] <= 'z' || c[i] >= 'A' && c[i] <= 'Z' || c[i] >= '0' && c[i] <= '9' || c[i] == ' ' || c[i] == '.' || c[i] == '_' || c[i] == '-')) c[i] = '_';
        return new string(c);
    }
}
