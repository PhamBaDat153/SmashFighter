using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Sets up any Mixamo character the same way as the Croc, reusing the Croc's Animator Controller:
// Humanoid import, materials + textures, animation clips, an Animator Override Controller with this
// character's own clips, fighter data, prefab Fighter_<Name> and a test scene.
// Files expected in Assets/_Game/Art/Characters/<Name>: <Model>.fbx, <Model>@<Animation>.fbx,
// and the original textures (<Material>_TXTR.tga) in TexturesSource.
public static class CharacterSetup
{
    const string Root = "Assets/_Game";
    const string BaseControllerPath = Root + "/Animation/Fighter_Animator.controller";
    const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

    public class Config
    {
        public string name;          // "Dino"
        public string model;         // "Dino0" (file name without .fbx)
        public float walkSpeed = 7f, jumpHeight = 3.5f, gravity = 55f, weight = 100f;
    }

    // Mixamo animation name -> clip name used by the Animator, loop, bake Y, bake XZ
    struct ClipRule { public string clip; public bool loop, bakeY, bakeXZ; }
    static readonly Dictionary<string, ClipRule> Rules = new Dictionary<string, ClipRule>
    {
        { "Standing W_Briefcase Idle", R("HoldIdle", true,  true,  true)  },
        { "Breathing Idle",            R("HoldIdle", true,  true,  true)  },
        { "Walking",                   R("Walk",     true,  true,  false) },
        { "Running",                   R("Run",      true,  true,  false) },
        { "Jumping",                   R("Jump",     false, false, false) },
        { "Jumping Up",                R("Jump",     false, false, false) },
        { "Falling",                   R("Fall",     true,  true,  true)  },
        { "Falling To Landing",        R("Land",     false, true,  true)  },
        { "Knocked Out",               R("Launched", false, true,  false) },
        { "Lifting",                   R("PickUp",   false, true,  true)  },
        { "Throw In",                  R("Throw",    false, true,  true)  },
        { "Heavy Weapon Swing",        R("Swing",    false, true,  true)  },
        { "Smash",                     R("Smash",    false, true,  true)  },
    };
    static ClipRule R(string clip, bool loop, bool bakeY, bool bakeXZ)
    { return new ClipRule { clip = clip, loop = loop, bakeY = bakeY, bakeXZ = bakeXZ }; }

    [MenuItem("SmashFighter/Setup Dino (model, animations, prefab)")]
    public static void SetupDino()
    {
        Run(new Config { name = "Dino", model = "Dino0", walkSpeed = 6.5f, jumpHeight = 3.5f, gravity = 50f, weight = 110f });
    }

    [MenuItem("SmashFighter/Setup Otter (model, prefab)")]
    public static void SetupOtter()
    {
        Run(new Config { name = "Otter", model = "Otter", walkSpeed = 7f, jumpHeight = 3.5f, gravity = 55f, weight = 100f });
    }

    public static void Run(Config cfg)
    {
        string dir = Root + "/Art/Characters/" + cfg.name;
        string modelPath = dir + "/" + cfg.model + ".fbx";
        if (!File.Exists(modelPath)) { EditorUtility.DisplayDialog("Setup " + cfg.name, "Can't find " + modelPath, "OK"); return; }
        var baseController = AssetDatabase.LoadAssetAtPath<AnimatorController>(BaseControllerPath);
        if (baseController == null) { EditorUtility.DisplayDialog("Setup " + cfg.name, "Run SmashFighter > Setup Croc first (it creates the shared Animator).", "OK"); return; }
        if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("Setup " + cfg.name, "Stop Play mode first.", "OK"); return; }

        try
        {
            Progress(cfg, "Model (Humanoid)", 0.1f);
            Avatar avatar = SetupModel(modelPath);
            Progress(cfg, "Materials and textures", 0.25f);
            SetupMaterials(modelPath, dir);
            Progress(cfg, "Animation clips", 0.4f);
            Dictionary<string, AnimationClip> clips = SetupAnimations(dir, cfg.model, avatar);
            Progress(cfg, "Animator override", 0.7f);
            AnimatorOverrideController aoc = MakeOverride(cfg, baseController, clips);
            Progress(cfg, "Fighter data", 0.8f);
            FighterData data = MakeData(cfg);
            Progress(cfg, "Prefab", 0.85f);
            GameObject prefab = BuildPrefab(cfg, modelPath, avatar, aoc, data);
            Progress(cfg, "Test scene", 0.95f);
            BuildTestScene(cfg, prefab);
            AssetDatabase.SaveAssets();
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
            Debug.Log("[SmashFighter] " + cfg.name + " is ready: " + Root + "/Prefabs/Fighter_" + cfg.name + ".prefab");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[SmashFighter] Setup " + cfg.name + " stopped: " + e.Message + "\n" + e.StackTrace);
            EditorUtility.DisplayDialog("Setup " + cfg.name, "Stopped: " + e.Message + "\n\nSee the Console for details.", "OK");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static void Progress(Config cfg, string label, float p) { EditorUtility.DisplayProgressBar("Setting up " + cfg.name, label, p); }

    static Avatar SetupModel(string modelPath)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = false;
        mi.SaveAndReimport();
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
            throw new System.Exception(Path.GetFileName(modelPath) + " did not make a valid Humanoid avatar. Select it > Rig > Configure... and fix the red bones.");
        return avatar;
    }

    // Pull the materials out of the FBX (so they can be edited), then give each its texture.
    static void SetupMaterials(string modelPath, string dir)
    {
        string matDir = dir + "/Materials";
        EnsureFolder(matDir);
        bool extracted = false;
        foreach (Material m in AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>().ToArray())
        {
            string dst = matDir + "/" + m.name + ".mat";
            if (File.Exists(dst)) continue;
            string err = AssetDatabase.ExtractAsset(m, dst);
            if (string.IsNullOrEmpty(err)) extracted = true;
            else Debug.LogWarning("[SmashFighter] Could not extract material " + m.name + ": " + err);
        }
        if (extracted)
        {
            AssetDatabase.WriteImportSettingsIfDirty(modelPath);
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceUpdate);
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        string texDir = dir + "/TexturesSource";
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { dir }))
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (mat == null) continue;
            if (lit != null && mat.shader != lit)
            {
                Texture old = mat.mainTexture;
                mat.shader = lit;
                if (old != null) mat.SetTexture("_BaseMap", old);
            }
            if (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") == null)
            {
                Texture2D tex = FindTexture(texDir, mat.name);
                if (tex != null)
                {
                    mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                }
                else Debug.LogWarning("[SmashFighter] No texture found for material " + mat.name);
            }
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
    }

    static Texture2D FindTexture(string texDir, string materialName)
    {
        if (!AssetDatabase.IsValidFolder(texDir)) return null;
        foreach (string candidate in new[] { materialName + "_TXTR", materialName })
            foreach (string guid in AssetDatabase.FindAssets(candidate + " t:Texture2D", new[] { texDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == candidate)
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
        return null;
    }

    static Dictionary<string, AnimationClip> SetupAnimations(string dir, string model, Avatar avatar)
    {
        var result = new Dictionary<string, AnimationClip>();
        foreach (string path in Directory.GetFiles(dir, model + "@*.fbx").Select(p => p.Replace('\\', '/')))
        {
            string animName = Path.GetFileNameWithoutExtension(path).Substring(model.Length + 1);
            ClipRule rule;
            if (!Rules.TryGetValue(animName, out rule)) rule = R(animName.Replace(" ", ""), false, true, true);

            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) continue;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            mi.sourceAvatar = avatar;
            mi.importAnimation = true;
            mi.clipAnimations = new ModelImporterClipAnimation[0];
            mi.SaveAndReimport();

            ModelImporterClipAnimation[] defaults = mi.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0) { Debug.LogWarning("[SmashFighter] No animation in " + path); continue; }
            ModelImporterClipAnimation c = defaults[0];
            c.name = rule.clip;
            c.loopTime = rule.loop;
            c.loopPose = rule.loop;
            c.lockRootRotation = true;          c.keepOriginalOrientation = true;
            c.lockRootHeightY = rule.bakeY;     c.keepOriginalPositionY = true; c.heightFromFeet = false;
            c.lockRootPositionXZ = rule.bakeXZ; c.keepOriginalPositionXZ = true;
            mi.clipAnimations = new[] { c };
            mi.SaveAndReimport();

            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(a => a.name == rule.clip);
            if (clip != null) result[rule.clip] = clip;
        }
        return result;
    }

    // Same Animator as the Croc, but every clip that this character has is swapped for its own version.
    static AnimatorOverrideController MakeOverride(Config cfg, AnimatorController baseController, Dictionary<string, AnimationClip> clips)
    {
        string path = Root + "/Animation/" + cfg.name + "_Animator.overrideController";
        AssetDatabase.DeleteAsset(path);
        var aoc = new AnimatorOverrideController(baseController);
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        aoc.GetOverrides(pairs);
        int swapped = 0;
        for (int i = 0; i < pairs.Count; i++)
        {
            AnimationClip own;
            if (pairs[i].Key != null && clips.TryGetValue(pairs[i].Key.name, out own))
            {
                pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, own);
                swapped++;
            }
        }
        aoc.ApplyOverrides(pairs);
        AssetDatabase.CreateAsset(aoc, path);
        Debug.Log("[SmashFighter] " + cfg.name + " uses its own version of " + swapped + " of " + pairs.Count + " animations (the rest come from the Croc).");
        return aoc;
    }

    static FighterData MakeData(Config cfg)
    {
        EnsureFolder(Root + "/Data/Fighters");
        string path = Root + "/Data/Fighters/" + cfg.name + "_Data.asset";
        var data = AssetDatabase.LoadAssetAtPath<FighterData>(path);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<FighterData>();
            data.fighterName = cfg.name;
            data.walkSpeed = cfg.walkSpeed;
            data.jumpHeight = cfg.jumpHeight;
            data.gravity = cfg.gravity;
            data.weight = cfg.weight;
            AssetDatabase.CreateAsset(data, path);
        }
        return data;
    }

    static GameObject BuildPrefab(Config cfg, string modelPath, Avatar avatar, RuntimeAnimatorController controller, FighterData data)
    {
        EnsureFolder(Root + "/Prefabs");
        var root = new GameObject("Fighter_" + cfg.name);
        int fighterLayer = LayerMask.NameToLayer("Fighter");
        if (fighterLayer >= 0) root.layer = fighterLayer;

        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.9f, 0f);
        box.size = new Vector3(1.0f, 1.8f, 0.9f);

        root.AddComponent<PlayerInputHandler>();   // keyboard controls (P1 by default)

        var fc = root.AddComponent<FighterController>();
        var motor = root.GetComponent<FighterMotor>();
        motor.solidMask = LayerMask.GetMask("Ground");
        motor.platformMask = LayerMask.GetMask("Platform");

        var pivot = new GameObject("Model").transform;
        pivot.SetParent(root.transform, false);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
        model.transform.SetParent(pivot, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        FitToHeight(model, 1.8f);

        Animator anim = model.GetComponent<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.avatar = avatar;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        fc.data = data;
        fc.model = pivot;
        root.AddComponent<FighterAnimator>().animator = anim;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/Fighter_" + cfg.name + ".prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    static void FitToHeight(GameObject go, float height)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = Combined(rs);
        if (b.size.y > 0.0001f)
        {
            float s = height / b.size.y;
            if (Mathf.Abs(s - 1f) > 0.02f) go.transform.localScale *= s;
        }
        // no vertical shift: Humanoid animations already put the feet at the model's origin
        // (FighterAnimator keeps them on the ground while standing)
    }

    static Bounds Combined(Renderer[] rs)
    {
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static void BuildTestScene(Config cfg, GameObject prefab)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EnsureFolder(Root + "/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 2.5f, -14f);
            cam.transform.rotation = Quaternion.Euler(5f, 0f, 0f);
            cam.fieldOfView = 35f;
        }
        var stageGo = new GameObject("Stage_" + cfg.name + "Test");
        var stage = stageGo.AddComponent<Stage>();
        Block(stageGo.transform, "MainGround", new Vector3(0f, -1f, 0f), new Vector3(16f, 2f, 4f), "Ground");
        Block(stageGo.transform, "Platform_Left", new Vector3(-4f, 2.5f, 0f), new Vector3(3.5f, 0.2f, 2f), "Platform");
        Block(stageGo.transform, "Platform_Right", new Vector3(4f, 2.5f, 0f), new Vector3(3.5f, 0.2f, 2f), "Platform");
        var spawn = new GameObject("Spawn_P1").transform;
        spawn.SetParent(stageGo.transform, false);
        spawn.position = new Vector3(0f, 0.5f, 0f);
        stage.spawnPoints = new[] { spawn };
        var fighter = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        fighter.transform.position = new Vector3(0f, 0.5f, 0f);
        EditorSceneManager.SaveScene(scene, Root + "/Scenes/" + cfg.name + "Test.unity");
    }

    static void Block(Transform parent, string name, Vector3 pos, Vector3 scale, string layer)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        g.transform.localScale = scale;
        int l = LayerMask.NameToLayer(layer);
        if (l >= 0) g.layer = l;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
