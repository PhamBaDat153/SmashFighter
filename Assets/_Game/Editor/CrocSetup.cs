using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: SmashFighter > Setup Croc
// Sets up the Croc from the Mixamo files in Assets/_Game/Art/Characters/Croc:
// layers + timestep, Humanoid import, textures on materials, animation clips,
// Animator Controller, Croc_Data, prefab Fighter_Croc and a test scene.
// Safe to run again: it updates what exists and rebuilds the controller/prefab/scene.
public static class CrocSetup
{
    const string Root = "Assets/_Game";
    const string CharDir = Root + "/Art/Characters/Croc";
    const string ModelPath = CharDir + "/Croc.fbx";
    const string TexSourceDir = CharDir + "/TexturesSource";
    const string ControllerPath = Root + "/Animation/Fighter_Animator.controller";
    const string DataPath = Root + "/Data/Fighters/Croc_Data.asset";
    const string PrefabPath = Root + "/Prefabs/Fighter_Croc.prefab";
    const string ScenePath = Root + "/Scenes/CrocTest.unity";
    const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

    class ClipSpec
    {
        public string file, clip; public bool loop, bakeY, bakeXZ;
        public ClipSpec(string file, string clip, bool loop, bool bakeY, bool bakeXZ)
        { this.file = file; this.clip = clip; this.loop = loop; this.bakeY = bakeY; this.bakeXZ = bakeXZ; }
    }

    // bakeY / bakeXZ = "Bake Into Pose". Clips that travel (walk, run, jump, knocked out) are NOT baked
    // on that axis, so the body stays on the fighter's collider; the code moves the fighter instead.
    static readonly ClipSpec[] Clips =
    {
        new ClipSpec("Standing W_Briefcase Idle", "HoldIdle", true,  true,  true),
        new ClipSpec("Walking",                   "Walk",     true,  true,  false),
        new ClipSpec("Running",                   "Run",      true,  true,  false),
        new ClipSpec("Jumping",                   "Jump",     false, false, false),
        new ClipSpec("Falling",                   "Fall",     true,  true,  true),
        new ClipSpec("Falling To Landing",        "Land",     false, true,  true),
        new ClipSpec("Knocked Out",               "Launched", false, true,  false),
        new ClipSpec("Lifting",                   "PickUp",   false, true,  true),
        new ClipSpec("Throw In",                  "Throw",    false, true,  true),
        new ClipSpec("Heavy Weapon Swing",        "Swing",    false, true,  true),
        new ClipSpec("Smash",                     "Smash",    false, true,  true),
    };

    [MenuItem("SmashFighter/Setup Croc (model, animations, prefab)")]
    public static void Run()
    {
        if (!File.Exists(ModelPath))
        {
            EditorUtility.DisplayDialog("Setup Croc", "Can't find " + ModelPath, "OK");
            return;
        }
        try
        {
            Progress("Layers and timestep", 0.05f); SetupProjectSettings();
            Progress("Croc model (Humanoid)", 0.15f); Avatar avatar = SetupModel();
            Progress("Textures on materials", 0.30f); SetupMaterials();
            Progress("Animation clips", 0.45f); Dictionary<string, AnimationClip> clips = SetupAnimations(avatar);
            Progress("Animator Controller", 0.70f); AnimatorController ac = BuildController(clips);
            Progress("Fighter data", 0.80f); FighterData data = MakeData();
            Progress("Prefab Fighter_Croc", 0.85f); GameObject prefab = BuildPrefab(avatar, ac, data);
            Progress("Test scene", 0.95f); BuildTestScene(prefab);
            AssetDatabase.SaveAssets();
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
            Debug.Log("[SmashFighter] Croc is ready. Open " + ScenePath + " and press Play: A/D run, Space jump, left mouse = attack.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[SmashFighter] Setup Croc stopped: " + e.Message + "\n" + e.StackTrace);
            EditorUtility.DisplayDialog("Setup Croc", "Stopped: " + e.Message + "\n\nSee the Console for details.", "OK");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    static void Progress(string label, float p) { EditorUtility.DisplayProgressBar("Setting up Croc", label, p); }

    // ---------- project settings ----------
    static void SetupProjectSettings()
    {
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");
        SetLayer(layers, 6, "Ground");
        SetLayer(layers, 7, "Platform");
        SetLayer(layers, 8, "Fighter");
        tagManager.ApplyModifiedProperties();

        // 60 physics ticks per second
        var timeManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0]);
        SerializedProperty step = timeManager.FindProperty("Fixed Timestep");
        if (step != null && step.propertyType == SerializedPropertyType.Float)
        {
            step.floatValue = 1f / 60f;
            timeManager.ApplyModifiedProperties();
        }
        Time.fixedDeltaTime = 1f / 60f;
    }

    static void SetLayer(SerializedProperty layers, int index, string name)
    {
        SerializedProperty p = layers.GetArrayElementAtIndex(index);
        if (string.IsNullOrEmpty(p.stringValue)) p.stringValue = name;
        else if (p.stringValue != name)
            Debug.LogWarning("[SmashFighter] Layer " + index + " is '" + p.stringValue + "'; expected '" + name + "'. Using the layer named '" + name + "' if it exists.");
    }

    // ---------- model ----------
    static Avatar SetupModel()
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = false;
        mi.SaveAndReimport();

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
            throw new System.Exception("Croc.fbx did not make a valid Humanoid avatar. Select Croc.fbx > Rig > Configure... and fix the red bones.");
        return avatar;
    }

    // Materials were already extracted next to the model; give each one its texture
    // (material "Croc4" gets "Croc4_TXTR") and make sure it uses URP Lit.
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
        if (!AssetDatabase.IsValidFolder(TexSourceDir)) return null;
        foreach (string candidate in new[] { materialName + "_TXTR", materialName })
        {
            foreach (string guid in AssetDatabase.FindAssets(candidate + " t:Texture2D", new[] { TexSourceDir }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == candidate)
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
        }
        return null;
    }

    // ---------- animations ----------
    static Dictionary<string, AnimationClip> SetupAnimations(Avatar avatar)
    {
        var result = new Dictionary<string, AnimationClip>();
        foreach (ClipSpec spec in Clips)
        {
            string path = CharDir + "/Croc@" + spec.file + ".fbx";
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) { Debug.LogWarning("[SmashFighter] Missing animation file: " + path); continue; }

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
            c.lockRootRotation = true;        c.keepOriginalOrientation = true;
            c.lockRootHeightY = spec.bakeY;   c.keepOriginalPositionY = true; c.heightFromFeet = false;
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

    // ---------- animator controller ----------
    static AnimatorController BuildController(Dictionary<string, AnimationClip> clips)
    {
        EnsureFolder(Root + "/Animation");
        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
        ac.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
        ac.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("Launched", AnimatorControllerParameterType.Trigger);
        ac.AddParameter("PickUp", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = ac.layers[0].stateMachine;

        // Locomotion: idle (0) -> walk (3) -> run (7), blended by Speed
        BlendTree tree;
        AnimatorState loco = ac.CreateBlendTreeInController("Locomotion", out tree, 0);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        AddChild(tree, clips, "HoldIdle", 0f);
        AddChild(tree, clips, "Walk", 3f);
        AddChild(tree, clips, "Run", 7f);
        sm.defaultState = loco;

        AnimatorState jump = AddState(sm, clips, "Jump", new Vector3(500, 0, 0));
        AnimatorState fall = AddState(sm, clips, "Fall", new Vector3(750, 100, 0));
        AnimatorState land = AddState(sm, clips, "Land", new Vector3(500, 200, 0));
        AnimatorState attack = AddState(sm, clips, "Smash", new Vector3(250, 300, 0));
        attack.name = "Attack";
        AnimatorState launched = AddState(sm, clips, "Launched", new Vector3(750, 300, 0));
        AnimatorState pickUp = AddState(sm, clips, "PickUp", new Vector3(250, 420, 0));

        AnimatorStateTransition t;
        t = AnyTo(sm, jump, 0.05f, true);          t.AddCondition(AnimatorConditionMode.If, 0, "Jump");
        t = Link(jump, fall, 0.15f);               t.AddCondition(AnimatorConditionMode.Less, 0f, "VerticalSpeed");
        t = Link(loco, fall, 0.10f);               t.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
                                                   t.AddCondition(AnimatorConditionMode.Less, -0.5f, "VerticalSpeed");
        t = Link(jump, land, 0.05f);               t.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        t = Link(fall, land, 0.05f);               t.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        Link(land, loco, 0.10f, 0.6f);
        t = AnyTo(sm, attack, 0.05f, false);       t.AddCondition(AnimatorConditionMode.If, 0, "Attack");
        Link(attack, loco, 0.10f, 0.85f);
        t = AnyTo(sm, launched, 0.05f, false);     t.AddCondition(AnimatorConditionMode.If, 0, "Launched");
        Link(launched, fall, 0.20f, 0.8f);
        t = AnyTo(sm, pickUp, 0.05f, false);       t.AddCondition(AnimatorConditionMode.If, 0, "PickUp");
        Link(pickUp, loco, 0.10f, 0.85f);

        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
        return ac;
    }

    static void AddChild(BlendTree tree, Dictionary<string, AnimationClip> clips, string name, float threshold)
    {
        AnimationClip clip;
        if (clips.TryGetValue(name, out clip)) tree.AddChild(clip, threshold);
        else Debug.LogWarning("[SmashFighter] Locomotion is missing clip " + name);
    }

    static AnimatorState AddState(AnimatorStateMachine sm, Dictionary<string, AnimationClip> clips, string clipName, Vector3 pos)
    {
        AnimatorState s = sm.AddState(clipName, pos);
        AnimationClip clip;
        if (clips.TryGetValue(clipName, out clip)) s.motion = clip;
        else Debug.LogWarning("[SmashFighter] State " + clipName + " has no clip");
        return s;
    }

    static AnimatorStateTransition Link(AnimatorState from, AnimatorState to, float duration, float exitTime = -1f)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = exitTime >= 0f;
        if (t.hasExitTime) t.exitTime = exitTime;
        t.hasFixedDuration = true;
        t.duration = duration;
        return t;
    }

    static AnimatorStateTransition AnyTo(AnimatorStateMachine sm, AnimatorState to, float duration, bool canRestart)
    {
        AnimatorStateTransition t = sm.AddAnyStateTransition(to);
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = duration;
        t.canTransitionToSelf = canRestart;
        return t;
    }

    // ---------- fighter data ----------
    static FighterData MakeData()
    {
        EnsureFolder(Root + "/Data/Fighters");
        var data = AssetDatabase.LoadAssetAtPath<FighterData>(DataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<FighterData>();
            data.fighterName = "Croc";
            data.walkSpeed = 6f;        // heavy bruiser
            data.jumpHeight = 3f;
            data.gravity = 60f;
            data.weight = 120f;
            AssetDatabase.CreateAsset(data, DataPath);
        }
        return data;
    }

    // ---------- prefab ----------
    static GameObject BuildPrefab(Avatar avatar, AnimatorController ac, FighterData data)
    {
        EnsureFolder(Root + "/Prefabs");
        var root = new GameObject("Fighter_Croc");
        int fighterLayer = LayerMask.NameToLayer("Fighter");
        if (fighterLayer >= 0) root.layer = fighterLayer;

        var box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.9f, 0f);
        box.size = new Vector3(1.0f, 1.8f, 0.9f);

        root.AddComponent<PlayerInputHandler>();   // keyboard controls (P1 by default)

        var fc = root.AddComponent<FighterController>();   // also adds FighterMotor + PlayerInputHandler
        var motor = root.GetComponent<FighterMotor>();
        motor.solidMask = LayerMask.GetMask("Ground");
        motor.platformMask = LayerMask.GetMask("Platform");

        var pivot = new GameObject("Model").transform;
        pivot.SetParent(root.transform, false);

        var crocAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var croc = (GameObject)PrefabUtility.InstantiatePrefab(crocAsset);
        croc.transform.SetParent(pivot, false);
        croc.transform.localPosition = Vector3.zero;
        croc.transform.localRotation = Quaternion.identity;
        FitToHeight(croc, 1.8f);

        Animator anim = croc.GetComponent<Animator>();
        if (anim == null) anim = croc.AddComponent<Animator>();
        anim.runtimeAnimatorController = ac;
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

    // Scale the model so it is `height` tall.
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

    // ---------- test scene ----------
    static void BuildTestScene(GameObject prefab)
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

        var stageGo = new GameObject("Stage_CrocTest");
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

        EditorSceneManager.SaveScene(scene, ScenePath);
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
