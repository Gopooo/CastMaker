// Mod "Characters": characters made in Blender. CastMaker, CHARACTERS, writes one file for each in battlemode/characters3d/<name>.bin
// (model, bones, pictures, moves), its card in cards/<name>.txt, a copy of a Skylander of the game, and this same code.
// The game loads the Skylander that is copied, as usual; then its model is hidden and the new one takes its place, held by the same bones, or by
// its own: these move with the moves of the file, at the pace of the hidden ones. Attacks, sounds and effects stay those of the game.
// Needs BattleREcast 1.18 or newer. Online, both players need the same mod.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BattleMode;
using UnityEngine;

public static class Mod
{
    static Dictionary<string, string> files = new Dictionary<string, string>();     // id of the character -> its file
    static Dictionary<string, Figure> ready = new Dictionary<string, Figure>();
    static FieldInfo body, sheet;

    public static void Start()
    {
        string folder = Path.Combine(Application.persistentDataPath, "mods/battlemode/characters3d");
        string[] all = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.bin") : new string[0];
        for (int i = 0; i < all.Length; i++)
        {
            try { files[Figure.IdOf(all[i])] = all[i]; }
            catch (Exception e) { Debug.LogError("CHARACTERS: " + all[i] + ": " + e.Message); }
        }
        Debug.Log("CHARACTERS: " + files.Count);
        if (files.Count == 0) return;
        body = typeof(CharacterBase).GetField("m_currentCharacter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        sheet = typeof(AnimatedCharacter).GetField("m_characterDefinition", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        LocalDoors.On(typeof(CharacterBase), "OnCharacterPrefabLoaded", new Converter<object[], object>(Loaded));
        Voices.Start();
    }

    // CharacterBase.OnCharacterPrefabLoaded(GameObject prefab, string state): the character has just been put in the scene
    static object Loaded(object[] a)
    {
        object answer = LocalDoors.Original(a);
        CharacterDefinition d = sheet.GetValue(a[0]) as CharacterDefinition;
        GameObject prefab = a[1] as GameObject;
        string file;
        if (d == null || d.Id == null || prefab == null || !files.TryGetValue(d.Id, out file)) return answer;
        // Not when a spell turns it into something else (a sheep): only its own model
        string own = d.PrefabName == null ? "" : d.PrefabName.Replace(".prefab", "");
        if (!string.Equals(prefab.name, own, StringComparison.OrdinalIgnoreCase)) return answer;
        GameObject now = body.GetValue(a[0]) as GameObject;
        if (now == null) return answer;
        try
        {
            Figure f;
            if (!ready.TryGetValue(file, out f) || !f.Alive) ready[file] = f = new Figure(File.ReadAllBytes(file));
            f.Dress(now);
        }
        catch (Exception e) { Debug.LogError("CHARACTERS: " + file + ": " + e); }       // the Skylander that it copies is seen
        return answer;
    }
}

/// <summary>A character with its own voice (voice= in its card). BattleREcast plays its files by itself, and keeps the one that it copies quiet, except
/// where the noise and the voice are in the same event of the game: the spells, a gear, a relic. There, the noise is played without the voice.</summary>
public static class Voices
{
    const string Speaker = "WwisePlayerCharacter";
    static Dictionary<string, bool> spells = new Dictionary<string, bool>();        // the events of the spells, in lower case
    static Dictionary<string, int> takes = new Dictionary<string, int>();           // voice -> how many Spell.wav
    static List<string> names;                                                      // LocalMods: number of a voice - 10000 -> its folder
    static List<float> lenders;                                                     // and the number of the Skylander whose noises it uses
    static FieldInfo namesField, lendersField;
    static int who = -1;

    public static void Start()
    {
        string root = Path.Combine(Application.persistentDataPath, "mods/sounds");
        string[] all = Directory.Exists(root) ? Directory.GetDirectories(root, "mk3d_*") : new string[0];
        for (int i = 0; i < all.Length; i++)
        {
            string list = Path.Combine(all[i], "spell.txt");
            if (!File.Exists(list)) continue;
            foreach (string l in File.ReadAllLines(list)) if (l.Trim() != "") spells[l.Trim().ToLowerInvariant()] = true;
            int n = 0;
            while (File.Exists(Path.Combine(all[i], n == 0 ? "Spell.wav" : "Spell_" + (n + 1) + ".wav"))) n++;
            takes[Path.GetFileName(all[i])] = n;
        }
        if (takes.Count == 0) return;
        spells["play_gear_vo"] = spells["play_relic_vo"] = spells["play_portalspell_vo"] = spells["play_character_idle"] = false;       // only a voice: no Spell.wav for them
        namesField = typeof(LocalMods).GetField("voices", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        lendersField = typeof(LocalMods).GetField("lenders", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (namesField == null || lendersField == null) return;
        LocalDoors.On(typeof(AudioManager), "SetWwiseVariable", new Converter<object[], object>(Listen));
        LocalDoors.On(typeof(AudioManager), "Play", new Converter<object[], object>(Play));
        Debug.Log("CHARACTERS: " + takes.Count + " voices");
    }

    static object Listen(object[] a)
    {
        if ((string)a[1] == Speaker) who = Mathf.RoundToInt((float)a[2]);
        return LocalDoors.Go;
    }

    // Play(string name, Transform from, float volume, bool music, string tag): the others all end here
    static object Play(object[] a)
    {
        int i = who - 10000;
        if (i < 0 || a.Length != 6 || !(a[1] is string) || !(a[4] is bool) || (bool)a[4]) return LocalDoors.Go;
        bool spell;
        if (!spells.TryGetValue(((string)a[1]).ToLowerInvariant(), out spell)) return LocalDoors.Go;
        names = namesField.GetValue(null) as List<string>;
        lenders = lendersField.GetValue(null) as List<float>;
        int n;
        if (names == null || lenders == null || i >= names.Count || i >= lenders.Count || !takes.TryGetValue(names[i], out n)) return LocalDoors.Go;
        object made;
        AkSoundEngine.SetRTPCValue(Speaker, 0f);        // number 0 is nobody: the noise, without the voice
        try { made = LocalDoors.Original(a); }
        finally { AkSoundEngine.SetRTPCValue(Speaker, lenders[i]); }
        if (spell && n > 0)
        {
            int k = UnityEngine.Random.Range(1, n + 1);
            LocalMods.Sound((AudioManager)a[0], "mods/" + names[i] + "/Spell" + (k == 1 ? "" : "_" + k), (float)a[3]);
        }
        return made;
    }
}

/// <summary>What is in a file.</summary>
public class Figure
{
    class Bone { public int Node; public string Path; public Matrix4x4 Bind; }
    class Cloth { public string Name; public bool Clear; public int Picture, Relief; }
    class Part { public int Cloth; public Mesh Mesh; }

    string[] remove, flames, names, tieTo;
    int[] up, tieBy;
    float[][] local;
    Bone[] bones;
    Cloth[] cloths;
    Texture2D[] pictures;
    Part[] parts;
    Quaternion[] tieTurn;
    Texture2D dark, flat;
    float grow;
    bool own, noFlames;
    public FigureMove[] Moves;

    public static string IdOf(string file)
    {
        using (BinaryReader i = new BinaryReader(File.OpenRead(file))) { Head(i); return Text(i); }
    }
    static void Head(BinaryReader i)
    {
        if (i.ReadByte() != 'B' || i.ReadByte() != 'C' || i.ReadByte() != '3' || i.ReadByte() != 'D' || i.ReadInt32() != 1) throw new Exception("made with a newer version of CastMaker");
    }
    static string Text(BinaryReader i) { return Encoding.UTF8.GetString(i.ReadBytes(i.ReadInt32())); }
    static string[] Texts(BinaryReader i) { string[] t = new string[i.ReadInt32()]; for (int k = 0; k < t.Length; k++) t[k] = Text(i); return t; }
    static float[] Many(BinaryReader i, int n) { float[] f = new float[n]; Buffer.BlockCopy(i.ReadBytes(n * 4), 0, f, 0, n * 4); return f; }

    // The game empties the memory between two scenes: what was made here is asked to stay, and made again if it is gone
    public bool Alive
    {
        get
        {
            for (int k = 0; k < parts.Length; k++) if (parts[k].Mesh == null) return false;
            for (int k = 0; k < pictures.Length; k++) if (pictures[k] == null) return false;
            return dark != null && flat != null;
        }
    }

    public Figure(byte[] data)
    {
        BinaryReader i = new BinaryReader(new MemoryStream(data));
        Head(i); Text(i); Text(i);
        int flags = i.ReadInt32();
        own = (flags & 1) != 0; noFlames = (flags & 2) != 0;
        grow = i.ReadSingle();
        remove = Texts(i); flames = Texts(i);
        int n = i.ReadInt32();
        names = new string[n]; up = new int[n]; local = new float[n][];
        for (int k = 0; k < n; k++) { names[k] = Text(i); up[k] = i.ReadInt32(); local[k] = Many(i, 10); }
        bones = new Bone[i.ReadInt32()];
        for (int k = 0; k < bones.Length; k++)
        {
            Bone b = bones[k] = new Bone();
            b.Node = i.ReadInt32(); b.Path = Text(i);
            float[] f = Many(i, 12);
            Matrix4x4 m = Matrix4x4.identity;
            for (int r = 0; r < 3; r++) for (int c = 0; c < 4; c++) m[r, c] = f[r * 4 + c];
            b.Bind = m;
        }
        byte[][] files = new byte[i.ReadInt32()][];
        for (int k = 0; k < files.Length; k++) files[k] = i.ReadBytes(i.ReadInt32());
        cloths = new Cloth[i.ReadInt32()];
        bool[] relief = new bool[files.Length];
        for (int k = 0; k < cloths.Length; k++)
        {
            Cloth c = cloths[k] = new Cloth();
            c.Name = Text(i); c.Clear = i.ReadInt32() != 0; c.Picture = i.ReadInt32(); c.Relief = i.ReadInt32();
            if (c.Relief >= 0) relief[c.Relief] = true;
        }
        pictures = new Texture2D[files.Length];
        for (int k = 0; k < files.Length; k++)
        {
            Texture2D t = new Texture2D(4, 4, TextureFormat.ARGB32, true, relief[k]);
            t.LoadImage(files[k]);
            t.wrapMode = TextureWrapMode.Repeat;
            t.anisoLevel = 2;
            pictures[k] = Keep(t);
        }
        dark = Plain(new Color(0.12f, 0.12f, 0.12f, 0.5f), false);
        flat = Plain(new Color(0.5f, 0.5f, 1f, 1f), true);
        parts = new Part[i.ReadInt32()];
        for (int k = 0; k < parts.Length; k++) parts[k] = Read(i);
        Moves = new FigureMove[i.ReadInt32()];
        for (int k = 0; k < Moves.Length; k++)
        {
            FigureMove v = Moves[k] = new FigureMove();
            v.Slot = Text(i); v.Length = i.ReadSingle(); v.Frames = i.ReadInt32();
            int lanes = i.ReadInt32();
            v.Node = new int[lanes]; v.Path = new string[lanes]; v.Mask = new int[lanes]; v.Data = new float[lanes][];
            for (int j = 0; j < lanes; j++) { v.Node[j] = i.ReadInt32(); v.Path[j] = Text(i); v.Mask[j] = i.ReadInt32(); v.Data[j] = Many(i, i.ReadInt32()); }
        }
        n = i.ReadInt32();
        tieTo = new string[n]; tieBy = new int[n]; tieTurn = new Quaternion[n];
        for (int k = 0; k < n; k++) { tieTo[k] = Text(i); tieBy[k] = i.ReadInt32(); float[] q = Many(i, 4); tieTurn[k] = new Quaternion(q[0], q[1], q[2], q[3]); }
    }

    static T Keep<T>(T o) where T : UnityEngine.Object { o.hideFlags = HideFlags.DontUnloadUnusedAsset; return o; }
    static Texture2D Plain(Color c, bool linear)
    {
        Texture2D t = new Texture2D(4, 4, TextureFormat.ARGB32, false, linear);
        Color[] all = new Color[16];
        for (int k = 0; k < 16; k++) all[k] = c;
        t.SetPixels(all);
        t.Apply();
        return Keep(t);
    }

    Part Read(BinaryReader i)
    {
        Part p = new Part();
        p.Cloth = i.ReadInt32();
        int n = i.ReadInt32();
        float[] place = Many(i, n * 3), way = Many(i, n * 3), side = Many(i, n * 4), uv = Many(i, n * 2), weight = Many(i, n * 4);
        byte[] touch = i.ReadBytes(n * 8);
        Vector3[] v = new Vector3[n], w = new Vector3[n];
        Vector4[] s = new Vector4[n];
        Vector2[] u = new Vector2[n];
        BoneWeight[] b = new BoneWeight[n];
        for (int k = 0; k < n; k++)
        {
            v[k] = new Vector3(place[k * 3], place[k * 3 + 1], place[k * 3 + 2]);
            w[k] = new Vector3(way[k * 3], way[k * 3 + 1], way[k * 3 + 2]);
            s[k] = new Vector4(side[k * 4], side[k * 4 + 1], side[k * 4 + 2], side[k * 4 + 3]);
            u[k] = new Vector2(uv[k * 2], uv[k * 2 + 1]);
            BoneWeight h = new BoneWeight();
            h.boneIndex0 = BitConverter.ToUInt16(touch, k * 8); h.boneIndex1 = BitConverter.ToUInt16(touch, k * 8 + 2);
            h.boneIndex2 = BitConverter.ToUInt16(touch, k * 8 + 4); h.boneIndex3 = BitConverter.ToUInt16(touch, k * 8 + 6);
            h.weight0 = weight[k * 4]; h.weight1 = weight[k * 4 + 1]; h.weight2 = weight[k * 4 + 2]; h.weight3 = weight[k * 4 + 3];
            b[k] = h;
        }
        int[] t = new int[i.ReadInt32()];
        for (int k = 0; k < t.Length; k++) t[k] = i.ReadUInt16();
        Matrix4x4[] bind = new Matrix4x4[bones.Length];
        for (int k = 0; k < bind.Length; k++) bind[k] = bones[k].Bind;
        Mesh m = new Mesh();
        m.vertices = v; m.normals = w; m.tangents = s; m.uv = u; m.boneWeights = b; m.bindposes = bind; m.triangles = t;
        m.RecalculateBounds();
        p.Mesh = Keep(m);
        return p;
    }

    /// <summary>The new model on this character of the game, just put in the scene.</summary>
    public void Dress(GameObject who)
    {
        Transform root = who.transform;
        // How the model of the game is drawn: the new one is drawn the same way
        Material solid = null, clear = null;
        SkinnedMeshRenderer like = null;
        Renderer[] all = who.GetComponentsInChildren<Renderer>(true);
        for (int k = 0; k < all.Length; k++)
        {
            Material[] ms = all[k].sharedMaterials;
            for (int j = 0; j < ms.Length; j++)
            {
                if (ms[j] == null || ms[j].shader == null || !ms[j].HasProperty("_MainTex")) continue;
                bool shine = ms[j].HasProperty("_SpecTex");
                if (shine && (solid == null || Rank(ms[j]) > Rank(solid))) solid = ms[j];
                if (!shine && clear == null && ms[j].shader.name.IndexOf("Alpha", StringComparison.OrdinalIgnoreCase) >= 0) clear = ms[j];
            }
        }
        if (clear == null)
        {
            Shader s = Shader.Find("Mobile/Particles/Alpha Blended");
            if (s != null) clear = new Material(s);
        }

        for (int k = 0; k < remove.Length; k++)
        {
            Transform t = Find(root, remove[k]);
            Renderer r = t == null ? null : t.GetComponent<Renderer>();
            if (r == null) continue;
            if (like == null) like = r as SkinnedMeshRenderer;
            if (solid == null && r.sharedMaterial != null) solid = r.sharedMaterial;
        }
        if (solid == null) throw new InvalidOperationException("no material to copy in " + who.name);
        int layer = like != null ? like.gameObject.layer : who.layer;

        // Its own bones
        Transform[] mine = new Transform[names.Length];
        GameObject holder = new GameObject("Model of the mod");
        holder.layer = layer;
        holder.transform.SetParent(root, false);
        if (own)
        {
            // straight, whatever the turn and the size of the model that it replaces
            Vector3 z = root.localScale;
            holder.transform.localRotation = Quaternion.Inverse(root.localRotation);
            holder.transform.localScale = new Vector3(grow / z.x, grow / z.y, grow / z.z);
        }
        for (int k = 0; k < names.Length; k++)
        {
            mine[k] = new GameObject(names[k] + " (mod)").transform;
            mine[k].SetParent(up[k] < 0 ? holder.transform : mine[up[k]], false);
            Put(mine[k], local[k]);
        }
        Transform[] hold = new Transform[bones.Length];
        for (int k = 0; k < bones.Length; k++)
        {
            hold[k] = bones[k].Node >= 0 ? mine[bones[k].Node] : Find(root, bones[k].Path);
            if (hold[k] == null) throw new InvalidOperationException("the bone " + bones[k].Path + " is missing from " + who.name);
        }

        Material[] looks = new Material[cloths.Length];
        for (int k = 0; k < cloths.Length; k++)
        {
            bool through = cloths[k].Clear && clear != null;
            Material m = looks[k] = new Material(through ? clear : solid);
            m.name = cloths[k].Name;
            m.SetTexture("_MainTex", pictures[cloths[k].Picture]);
            m.SetTextureScale("_MainTex", Vector2.one);
            m.SetTextureOffset("_MainTex", Vector2.zero);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (through) continue;
            if (m.HasProperty("_SpecTex")) m.SetTexture("_SpecTex", dark);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", cloths[k].Relief >= 0 ? pictures[cloths[k].Relief] : flat);
            if (m.HasProperty("_Illum")) m.SetTexture("_Illum", null);
            if (m.HasProperty("_EmissionLM")) m.SetFloat("_EmissionLM", 0);
            if (m.HasProperty("_GlowStrength")) m.SetFloat("_GlowStrength", 0);
        }
        for (int k = 0; k < parts.Length; k++)
        {
            GameObject o = new GameObject(looks[parts[k].Cloth].name + " (mod)");
            o.layer = layer;
            o.transform.SetParent(holder.transform, false);
            SkinnedMeshRenderer r = o.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = parts[k].Mesh;
            r.bones = hold;
            r.quality = SkinQuality.Bone4;
            r.updateWhenOffscreen = true;
            r.sharedMaterial = looks[parts[k].Cloth];
            if (like == null) continue;
            r.shadowCastingMode = like.shadowCastingMode;
            r.receiveShadows = like.receiveShadows;
            r.useLightProbes = like.useLightProbes;
            r.probeAnchor = like.probeAnchor;
            r.reflectionProbeUsage = like.reflectionProbeUsage;
        }

        // Everything is ready: the model of the game goes away
        for (int k = 0; k < remove.Length; k++) Hide(Find(root, remove[k]));
        if (noFlames)
        {
            for (int k = 0; k < flames.Length; k++) Hide(Find(root, flames[k]));
            ParticleSystem[] smoke = who.GetComponentsInChildren<ParticleSystem>(false);
            for (int k = 0; k < smoke.Length; k++) if (smoke[k].playOnAwake && smoke[k].loop) Hide(smoke[k].transform);
        }

        // The game stops the moves of a model that nobody sees: it only looks at the parts that were hidden
        Animator animator = who.GetComponentInChildren<Animator>();
        if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (Moves.Length == 0 && tieTo.Length == 0) return;
        FigureDriver d = who.AddComponent<FigureDriver>();
        d.Begin(Moves, animator, root, mine, local, own);
        List<Transform> follow = new List<Transform>(), lead = new List<Transform>();
        List<Quaternion> turn = new List<Quaternion>();
        for (int k = 0; k < tieTo.Length; k++)
        {
            Transform t = Find(root, tieTo[k]);
            if (t == null) continue;
            follow.Add(t); lead.Add(mine[tieBy[k]]); turn.Add(tieTurn[k]);
        }
        d.Tie(follow.ToArray(), lead.ToArray(), turn.ToArray());
    }

    // The shader of the bodies is better than that of the eyes, which is lit from inside
    static int Rank(Material m)
    {
        return (m.HasProperty("_BumpMap") ? 1 : 0) + (m.HasProperty("_EmissionLM") ? 0 : 2) + (m.HasProperty("_decal_strength") ? 4 : 0);
    }
    static Transform Find(Transform root, string path) { return path.Length == 0 ? root : root.Find(path); }
    static void Hide(Transform t)
    {
        Renderer r = t == null ? null : t.GetComponent<Renderer>();
        if (r != null) UnityEngine.Object.DestroyImmediate(r);
    }
    public static void Put(Transform t, float[] l)
    {
        t.localPosition = new Vector3(l[0], l[1], l[2]);
        t.localRotation = new Quaternion(l[3], l[4], l[5], l[6]);
        t.localScale = new Vector3(l[7], l[8], l[9]);
    }
}

/// <summary>A move of the file: what each bone does, image by image.</summary>
public class FigureMove
{
    public string Slot;
    public float Length;
    public int Frames;
    public int[] Node, Mask;
    public string[] Path;
    public float[][] Data;
}

/// <summary>Plays the moves of the file while the Skylander of the game, hidden, plays its own: same move, same moment.</summary>
public class FigureDriver : MonoBehaviour
{
    // The states of CharacterBattleCtrl_low, the controller of the battle, and the move that each one plays
    static string[] states = { "Idle", "BasicAttack", "NormalHit", "HeavyHit", "NormalHitToIdle", "HeavyHitTransitToIdle", "GenericKnockedOut", "RankUp", "PortalCast", "SelfCast", "VictoryIntro", "VictoryLoop",
        "CharacterSpell1Cast", "CharacterSpell2Cast", "CharacterSpell3Cast", "CharacterSpell4Cast", "CharacterSpell5Cast", "CharacterSpell6Cast", "CharacterSpell7Cast", "TouchReaction", "Prepare", "SwapIn", "SwapOut" };
    static string[] plays = { "Idle", "Attack", "Hit", "Hit", "HitToIdle", "HitToIdle", "KnockedOut", "RankUp", "RankUp", "RankUp", "RankUp", "RankUp",
        "Spell1", "Spell2", "Spell3", "Spell4", "Spell5", "Spell6", "Spell6", "RankUp", "Idle", "Idle", "Idle" };
    static int[] hashes;

    FigureMove[] moves;
    Transform[][] bones;
    Animator animator;
    Transform[] mine, follow, lead;
    float[][] rest;
    Quaternion[] turn;
    int[] played;                       // for each state, the move of the file, or -1
    int idle = -1;
    bool own;

    public void Begin(FigureMove[] all, Animator a, Transform root, Transform[] nodes, float[][] local, bool skeleton)
    {
        moves = all; animator = a; mine = nodes; rest = local; own = skeleton;
        bones = new Transform[all.Length][];
        for (int m = 0; m < all.Length; m++)
        {
            bones[m] = new Transform[all[m].Node.Length];
            for (int k = 0; k < bones[m].Length; k++) bones[m][k] = all[m].Node[k] >= 0 ? nodes[all[m].Node[k]] : root.Find(all[m].Path[k]);
            if (all[m].Slot == "Idle") idle = m;
        }
        if (hashes == null)
        {
            hashes = new int[states.Length];
            for (int s = 0; s < states.Length; s++) hashes[s] = Animator.StringToHash(states[s]);
        }
        played = new int[states.Length];
        for (int s = 0; s < states.Length; s++)
        {
            played[s] = -1;
            for (int m = 0; m < all.Length; m++) if (all[m].Slot == plays[s]) played[s] = m;
        }
    }
    public void Tie(Transform[] a, Transform[] b, Quaternion[] q) { follow = a; lead = b; turn = q; }

    int Of(AnimatorStateInfo s)
    {
        for (int k = 0; k < hashes.Length; k++) if (s.shortNameHash == hashes[k]) return played[k] >= 0 || !own ? played[k] : idle;
        return own ? idle : -1;
    }

    // After the moves of the game
    void LateUpdate()
    {
        if (animator == null || moves == null) return;
        if (moves.Length > 0 && animator.runtimeAnimatorController != null && animator.isInitialized)
        {
            AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
            int m = Of(now), n = -1;
            float mix = 0, later = 0;
            if (animator.IsInTransition(0))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
                n = Of(next); later = next.normalizedTime;
                mix = Mathf.Clamp01(animator.GetAnimatorTransitionInfo(0).normalizedTime);
            }
            if (own)
            {
                for (int k = 0; k < mine.Length; k++) Figure.Put(mine[k], rest[k]);
                if (m >= 0) Play(m, now.normalizedTime, 1);
                if (mix > 0 && n >= 0) Play(n, later, mix);
            }
            else
            {
                // Only some moves are new: the game has already blended its own in the bones
                if (m >= 0) Play(m, now.normalizedTime, 1 - mix);
                if (n >= 0) Play(n, later, mix);
            }
        }
        if (follow != null) for (int k = 0; k < follow.Length; k++) if (follow[k] != null)
        {
            follow[k].position = lead[k].position;
            follow[k].rotation = lead[k].rotation * turn[k];
        }
    }

    void Play(int which, float time, float mix)
    {
        FigureMove v = moves[which];
        float t = v.Slot == "Idle" ? time - Mathf.Floor(time) : Mathf.Clamp01(time);
        float x = t * (v.Frames - 1);
        int a = Mathf.Min((int)x, v.Frames - 1), b = Mathf.Min(a + 1, v.Frames - 1);
        x -= a;
        for (int k = 0; k < bones[which].Length; k++)
        {
            Transform o = bones[which][k];
            if (o == null) continue;
            float[] d = v.Data[k];
            int row = d.Length / v.Frames, i = a * row, j = b * row, mask = v.Mask[k];
            if ((mask & 1) != 0)
            {
                Vector3 p = Vector3.Lerp(new Vector3(d[i], d[i + 1], d[i + 2]), new Vector3(d[j], d[j + 1], d[j + 2]), x);
                o.localPosition = mix >= 1 ? p : Vector3.Lerp(o.localPosition, p, mix);
                i += 3; j += 3;
            }
            if ((mask & 2) != 0)
            {
                Quaternion q = Quaternion.Slerp(new Quaternion(d[i], d[i + 1], d[i + 2], d[i + 3]), new Quaternion(d[j], d[j + 1], d[j + 2], d[j + 3]), x);
                o.localRotation = mix >= 1 ? q : Quaternion.Slerp(o.localRotation, q, mix);
                i += 4; j += 4;
            }
            if ((mask & 4) != 0)
            {
                Vector3 p = Vector3.Lerp(new Vector3(d[i], d[i + 1], d[i + 2]), new Vector3(d[j], d[j + 1], d[j + 2]), x);
                o.localScale = mix >= 1 ? p : Vector3.Lerp(o.localScale, p, mix);
            }
        }
    }
}
