using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Menu: SmashFighter > Setup Husky (model, animations, prefab)
// Dựng nhân vật Husky từ các file Mixamo trong Assets/_Game/Art/Characters/Husky:
// Humanoid avatar, vật liệu URP Lit, animation clips, Husky_Animator.overrideController,
// Husky_Data.asset và prefab Fighter_Husky.prefab.
public static class HuskySetup
{
    const string Root = "Assets/_Game";
    const string CharDir = Root + "/Art/Characters/Husky";
    const string ModelPath = CharDir + "/Husky.fbx";
    const string TexSourceDir = CharDir + "/TexturesSource";
    const string BaseControllerPath = Root + "/Animation/Fighter_Animator.controller";
    const string OverridePath = Root + "/Animation/Husky_Animator.overrideController";
    const string DataPath = Root + "/Data/Fighters/Husky_Data.asset";
    const string PrefabPath = Root + "/Prefabs/Fighter_Husky.prefab";

    class ClipSpec
    {
        public string file, clip; public bool loop, bakeY, bakeXZ;
        public ClipSpec(string file, string clip, bool loop, bool bakeY, bool bakeXZ)
        { this.file = file; this.clip = clip; this.loop = loop; this.bakeY = bakeY; this.bakeXZ = bakeXZ; }
    }

    // Ghép tên file Mixamo của Husky sang đúng tên clip chuẩn trong Fighter_Animator.controller
    static readonly ClipSpec[] Clips =
    {
        new ClipSpec("Idle",                      "HoldIdle", true,  true,  true),
        new ClipSpec("Holding Walk",              "Walk",     true,  true,  false),
        new ClipSpec("Run",                       "Run",      true,  true,  false),
        new ClipSpec("Jumping",                   "Jump",     false, false, false),
        new ClipSpec("Falling",                   "Fall",     true,  true,  true),
        new ClipSpec("Falling To Landing",        "Land",     false, true,  true),
        new ClipSpec("Knocked Down",              "Launched", false, true,  false),
        new ClipSpec("Lifting",                   "PickUp",   false, true,  true),
        new ClipSpec("Goalkeeper Overhand Throw", "Throw",    false, true,  true),
        new ClipSpec("Hook",                      "Smash",    false, true,  true),
    };

    [MenuItem("SmashFighter/Setup Husky (model, animations, prefab)")]
    public static void Run()
    {
        if (!File.Exists(ModelPath))
        {
            EditorUtility.DisplayDialog("Setup Husky",
                "Không tìm thấy model gốc tại:\n" + ModelPath + "\n\nHãy kiểm tra lại tên file Husky.fbx.", "OK");
            return;
        }

        var baseController = AssetDatabase.LoadAssetAtPath<AnimatorController>(BaseControllerPath);
        if (baseController == null)
        {
            EditorUtility.DisplayDialog("Setup Husky",
                "Chưa có " + BaseControllerPath + ".\nHãy chạy SmashFighter > Setup Croc trước.", "OK");
            return;
        }

        try
        {
            Progress("Husky model (Humanoid)", 0.15f); Avatar avatar = SetupModel();
            Progress("Textures on materials", 0.30f); SetupMaterials();
            Progress("Animation clips", 0.50f); Dictionary<string, AnimationClip> clips = SetupAnimations(avatar);
            Progress("Animator Override", 0.72f); AnimatorOverrideController aoc = BuildOverrideController(baseController, clips);
            Progress("Fighter data", 0.84f); FighterData data = MakeData();
            Progress("Prefab Fighter_Husky", 0.94f); GameObject prefab = BuildPrefab(avatar, aoc, data);

            AssetDatabase.SaveAssets();
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
            EditorUtility.DisplayDialog("Setup Husky",
                "Đã tạo xong Fighter_Husky.prefab (" + clips.Count + " clip animation).\n\n" +
                "Bước tiếp theo: chạy SmashFighter > Build Game (menu + fight) để mở khóa Husky trên màn hình chọn tướng!", "OK");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[SmashFighter] Setup Husky stopped: " + e.Message + "\n" + e.StackTrace);
            EditorUtility.DisplayDialog("Setup Husky", "Stopped: " + e.Message + "\n\nSee the Console for details.", "OK");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    static void Progress(string label, float p) { EditorUtility.DisplayProgressBar("Setting up Husky", label, p); }

    static Avatar SetupModel()
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = false;
        mi.SaveAndReimport();

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
            throw new System.Exception("Husky.fbx không tạo được Humanoid avatar hợp lệ. Hãy chọn Husky.fbx > Rig > Configure... để kiểm tra xương bị đỏ.");
        return avatar;
    }

    static void SetupMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { CharDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;

            if (lit != null && mat.shader != lit)
            {
                Texture old = mat.mainTexture;
                mat.shader = lit;
                if (old != null) mat.SetTexture("_BaseMap", old);
            }
            if (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") == null)
            {
                Texture2D tex = FindTexture(mat.name);
                if (tex != null)
                {
                    mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                }
            }
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
    }

    static Texture2D FindTexture(string materialName)
    {
        var searchDirs = new List<string>();
        if (AssetDatabase.IsValidFolder(TexSourceDir)) searchDirs.Add(TexSourceDir);
        searchDirs.Add(CharDir);

        foreach (string dir in searchDirs)
        {
            foreach (string candidate in new[] { materialName + "_TXTR", materialName })
            {
                foreach (string guid in AssetDatabase.FindAssets(candidate + " t:Texture2D", new[] { dir }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileNameWithoutExtension(path) == candidate)
                        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
            }
        }
        return null;
    }

    static Dictionary<string, AnimationClip> SetupAnimations(Avatar avatar)
    {
        var result = new Dictionary<string, AnimationClip>();
        foreach (ClipSpec spec in Clips)
        {
            string path = CharDir + "/Husky@" + spec.file + ".fbx";
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null)
            {
                Debug.Log("[SmashFighter] Husky bỏ qua file không có: " + path + " (sẽ dùng clip Humanoid mặc định).");
                continue;
            }

            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            mi.sourceAvatar = avatar;
            mi.importAnimation = true;
            mi.clipAnimations = new ModelImporterClipAnimation[0];
            mi.SaveAndReimport();

            ModelImporterClipAnimation[] defaults = mi.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0)
            {
                Debug.LogWarning("[SmashFighter] No animation found in " + path);
                continue;
            }

            ModelImporterClipAnimation c = defaults[0];
            c.name = spec.clip;
            c.loopTime = spec.loop;
            c.loopPose = spec.loop;
            c.lockRootRotation = true; c.keepOriginalOrientation = true;
            c.lockRootHeightY = spec.bakeY; c.keepOriginalPositionY = true; c.heightFromFeet = false;
            c.lockRootPositionXZ = spec.bakeXZ; c.keepOriginalPositionXZ = true;
            mi.clipAnimations = new[] { c };
            mi.SaveAndReimport();

            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(a => a.name == spec.clip);
            if (clip != null) result[spec.clip] = clip;
            else Debug.LogWarning("[SmashFighter] Clip '" + spec.clip + "' not found after import of " + path);
        }
        return result;
    }

    static AnimatorOverrideController BuildOverrideController(AnimatorController baseController, Dictionary<string, AnimationClip> clips)
    {
        EnsureFolder(Root + "/Animation");
        var aoc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(OverridePath);
        if (aoc == null)
        {
            aoc = new AnimatorOverrideController(baseController);
            AssetDatabase.CreateAsset(aoc, OverridePath);
        }
        else
        {
            aoc.runtimeAnimatorController = baseController;
        }

        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        aoc.GetOverrides(pairs);
        for (int i = 0; i < pairs.Count; i++)
        {
            AnimationClip ownClip;
            if (pairs[i].Key != null && clips.TryGetValue(pairs[i].Key.name, out ownClip))
                pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, ownClip);
        }
        aoc.ApplyOverrides(pairs);
        EditorUtility.SetDirty(aoc);
        AssetDatabase.SaveAssets();
        return aoc;
    }

    static FighterData MakeData()
    {
        EnsureFolder(Root + "/Data/Fighters");
        var data = AssetDatabase.LoadAssetAtPath<FighterData>(DataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<FighterData>();
            data.fighterName = "Husky";
            data.walkSpeed = 7.8f;
            data.airSpeed = 6.2f;
            data.jumpHeight = 3.7f;
            data.doubleJumpHeight = 3.0f;
            data.gravity = 54f;
            data.weight = 90f;
            AssetDatabase.CreateAsset(data, DataPath);
        }
        return data;
    }

    static GameObject BuildPrefab(Avatar avatar, AnimatorOverrideController aoc, FighterData data)
    {
        EnsureFolder(Root + "/Prefabs");
        var root = new GameObject("Fighter_Husky");
        int fighterLayer = LayerMask.NameToLayer("Fighter");
        if (fighterLayer >= 0) root.layer = fighterLayer;

        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.9f, 0f);
        box.size = new Vector3(1.0f, 1.8f, 0.9f);

        root.AddComponent<PlayerInputHandler>();

        var fc = root.AddComponent<FighterController>();
        var motor = root.GetComponent<FighterMotor>();
        motor.solidMask = LayerMask.GetMask("Ground");
        motor.platformMask = LayerMask.GetMask("Platform");

        var pivot = new GameObject("Model").transform;
        pivot.SetParent(root.transform, false);

        var huskyAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var husky = (GameObject)PrefabUtility.InstantiatePrefab(huskyAsset);
        husky.transform.SetParent(pivot, false);
        husky.transform.localPosition = Vector3.zero;
        husky.transform.localRotation = Quaternion.identity;
        FitToHeight(husky, 1.8f);

        Animator anim = husky.GetComponent<Animator>();
        if (anim == null) anim = husky.AddComponent<Animator>();
        anim.runtimeAnimatorController = aoc;
        anim.avatar = avatar;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        fc.data = data;
        fc.model = pivot;
        var fa = root.AddComponent<FighterAnimator>();
        fa.animator = anim;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static void FitToHeight(GameObject go, float height)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        if (b.size.y > 0.0001f)
        {
            float s = height / b.size.y;
            if (Mathf.Abs(s - 1f) > 0.02f) go.transform.localScale *= s;
        }
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}