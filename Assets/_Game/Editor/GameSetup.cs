using System.Collections.Generic;
using System.IO;
using System.Linq;
using MemeFighter;
using MemeFighter.EditorTools;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

// Menu: SmashFighter > Build Game (menu + fight)
// Turns the project into a playable game using the Meme Fighter menu:
// main menu -> character select -> map select -> fight (Sky Ruins / Frost Peak) -> Esc back to menu.
public static class GameSetup
{
    const string Root = "Assets/_Game";
    const string MenuRoot = Root + "/Menu";
    const string RosterPath = MenuRoot + "/Data/MenuRoster.asset";
    const string PortraitDir = MenuRoot + "/Portraits";
    const string SkyRuinsPreviewPath = MenuRoot + "/Previews/SkyRuins_Preview.png";
    const string FrostPeakPreviewPath = MenuRoot + "/Previews/FrostPeak_Preview.png";
    const string VolcanoPreviewPath = MenuRoot + "/Previews/Volcano_Preview.png";
    const string ControllerPath = Root + "/Animation/Fighter_Animator.controller";
    const string SkyRuinsScene = Root + "/Scenes/SkyRuins.unity";
    const string FrostPeakScene = Root + "/Scenes/FrostPeak.unity";
    const string VolcanoScene = Root + "/Scenes/Volcano.unity";

    static readonly string[] Animals = { "Croc", "Dino", "Corgi", "Golden", "Husky", "Otter" };

    [MenuItem("SmashFighter/Build Game (menu + fight)", priority = 0)]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("Build Game", "Stop Play mode first.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!File.Exists(SkyRuinsScene)) { EditorUtility.DisplayDialog("Build Game", "Run SmashFighter > Build Stage: Sky Ruins first.", "OK"); return; }
        if (!File.Exists(FrostPeakScene)) { EditorUtility.DisplayDialog("Build Game", "Run SmashFighter > Build Stage: Frost Peak first.", "OK"); return; }
        if (!File.Exists(VolcanoScene)) { EditorUtility.DisplayDialog("Build Game", "Run SmashFighter > Build Stage: Volcano first.", "OK"); return; }

        try
        {
            Progress("Fighter prefabs", 0.05f); UpgradeFighterPrefabs();
            Progress("Animator (pick up)", 0.15f); UpgradeAnimator();
            Progress("Portraits", 0.25f); FixPortraits();
            Progress("Stage previews", 0.35f);
            Sprite skyPreview = RenderStagePreview(SkyRuinsScene, SkyRuinsPreviewPath);
            Sprite frostPreview = RenderStagePreview(FrostPeakScene, FrostPeakPreviewPath);
            Sprite volcanoPreview = RenderStagePreview(VolcanoScene, VolcanoPreviewPath);
            Progress("Menu roster", 0.45f); MenuRoster roster = BuildRoster(skyPreview, frostPreview, volcanoPreview);
            Progress("Fight scenes", 0.6f);
            SetupFightScene(SkyRuinsScene, roster);
            SetupFightScene(FrostPeakScene, roster);
            SetupFightScene(VolcanoScene, roster);
            Progress("Main menu", 0.75f); MainMenuBuilder.Build(false);
            Progress("Build scene list", 0.95f); SetBuildScenes();
            AssetDatabase.SaveAssets();
            EditorUtility.ClearProgressBar();
            EditorUtility.DisplayDialog("Smash Fighter",
                "Game built.\n\nThe MainMenu scene is open: press Play.\n\n" +
                "Character select: P1 WASD + F pick / G undo, P2 Arrows + Num1 pick / Num2 undo, Tab = VS CPU.\n" +
                "Fight: P1 WASD move, F pick up, G hit. P2 Arrows move, Num1 pick up, Num2 hit. Esc = menu.", "Play!");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[SmashFighter] Build Game stopped: " + e.Message + "\n" + e.StackTrace);
            EditorUtility.DisplayDialog("Build Game", "Stopped: " + e.Message + "\n\nSee the Console for details.", "OK");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static void Progress(string label, float p) { EditorUtility.DisplayProgressBar("Building Smash Fighter", label, p); }

    // ---------- 1. fighter prefabs ----------
    static void UpgradeFighterPrefabs()
    {
        foreach (string path in FighterPrefabPaths())
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            foreach (var pi in root.GetComponentsInChildren<PlayerInput>(true)) Object.DestroyImmediate(pi);
            if (root.GetComponent<PlayerInputHandler>() == null) root.AddComponent<PlayerInputHandler>();
            var fa = root.GetComponent<FighterAnimator>();
            if (fa == null) fa = root.AddComponent<FighterAnimator>();
            if (fa.animator == null) fa.animator = root.GetComponentInChildren<Animator>();
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static IEnumerable<string> FighterPrefabPaths()
    {
        string dir = Root + "/Prefabs";
        if (!Directory.Exists(dir)) yield break;
        foreach (string f in Directory.GetFiles(dir, "Fighter_*.prefab"))
            yield return f.Replace('\\', '/');
    }

    // ---------- 2. animator ----------
    static void UpgradeAnimator()
    {
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (ac == null) throw new System.Exception("Missing " + ControllerPath + ". Run SmashFighter > Setup Croc first.");

        if (!ac.parameters.Any(p => p.name == "PickUp"))
        {
            AnimationClip pickUpClip = FindClip(Root + "/Art/Characters/Croc", "PickUp");
            ac.AddParameter("PickUp", AnimatorControllerParameterType.Trigger);
            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState pick = sm.AddState("PickUp", new Vector3(250, 420, 0));
            pick.motion = pickUpClip;
            AnimatorState loco = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Locomotion");

            AnimatorStateTransition t = sm.AddAnyStateTransition(pick);
            t.hasExitTime = false; t.hasFixedDuration = true; t.duration = 0.05f; t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0, "PickUp");
            if (loco != null)
            {
                AnimatorStateTransition back = pick.AddTransition(loco);
                back.hasExitTime = true; back.exitTime = 0.85f; back.hasFixedDuration = true; back.duration = 0.1f;
            }
            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
        }

        AddActionState(ac, "Throw", new Vector3(500, 420, 0));

        foreach (string guid in AssetDatabase.FindAssets("t:AnimatorOverrideController", new[] { Root + "/Animation" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var aoc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            string name = Path.GetFileNameWithoutExtension(path).Replace("_Animator", "");
            Dictionary<string, AnimationClip> own = ClipsIn(Root + "/Art/Characters/" + name);
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            aoc.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
            {
                AnimationClip clip;
                if (pairs[i].Key != null && own.TryGetValue(pairs[i].Key.name, out clip))
                    pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, clip);
            }
            aoc.ApplyOverrides(pairs);
            EditorUtility.SetDirty(aoc);
        }
    }

    static void AddActionState(AnimatorController ac, string stateName, Vector3 pos)
    {
        AnimatorStateMachine sm = ac.layers[0].stateMachine;
        if (sm.states.Any(s => s.state.name == stateName)) return;
        AnimatorState state = sm.AddState(stateName, pos);
        state.motion = FindClip(Root + "/Art/Characters/Croc", stateName);
        AnimatorState loco = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Locomotion");
        if (loco != null)
        {
            AnimatorStateTransition back = state.AddTransition(loco);
            back.hasExitTime = true; back.exitTime = 0.85f; back.hasFixedDuration = true; back.duration = 0.1f;
        }
        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
    }

    static AnimationClip FindClip(string dir, string clipName)
    {
        AnimationClip clip;
        ClipsIn(dir).TryGetValue(clipName, out clip);
        if (clip == null) Debug.LogWarning("[SmashFighter] No '" + clipName + "' clip found in " + dir);
        return clip;
    }

    static Dictionary<string, AnimationClip> ClipsIn(string dir)
    {
        var result = new Dictionary<string, AnimationClip>();
        if (!Directory.Exists(dir)) return result;
        foreach (string f in Directory.GetFiles(dir, "*@*.fbx"))
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(f.Replace('\\', '/')).OfType<AnimationClip>())
                if (!c.name.StartsWith("__preview__")) result[c.name] = c;
        return result;
    }

    // ---------- 3. portraits + roster ----------
    static void FixPortraits()
    {
        if (!AssetDatabase.IsValidFolder(PortraitDir)) return;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { PortraitDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null || (ti.textureType == TextureImporterType.Sprite && ti.spriteImportMode == SpriteImportMode.Single)) continue;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.SaveAndReimport();
        }
    }

    static Sprite Portrait(string animal)
    {
        string path = PortraitDir + "/" + animal + "_Portrait.png";
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
    }

    static MenuRoster BuildRoster(Sprite skyPreview, Sprite frostPreview, Sprite volcanoPreview)
    {
        EnsureFolder(MenuRoot + "/Data");
        var roster = AssetDatabase.LoadAssetAtPath<MenuRoster>(RosterPath);
        if (roster == null)
        {
            roster = ScriptableObject.CreateInstance<MenuRoster>();
            AssetDatabase.CreateAsset(roster, RosterPath);
        }

        roster.fighters.Clear();
        foreach (string animal in Animals)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/Fighter_" + animal + ".prefab");
            roster.fighters.Add(new MenuRoster.Fighter
            {
                displayName = animal.ToUpperInvariant(),
                portrait = Portrait(animal),
                prefab = prefab,
                locked = prefab == null
            });
        }

        roster.stages.Clear();
        roster.stages.Add(new MenuRoster.Stage
        {
            displayName = "SKY RUINS",
            description = "Floating ruins above the clouds: a cave below, islands on both sides, an elevator on the right.",
            sceneName = "SkyRuins",
            preview = skyPreview,
            previewColor = new Color(0.45f, 0.68f, 0.95f),
            platformColor = new Color(0.36f, 0.62f, 0.23f),
            previewPlatforms = new[]
            {
                PreviewRect(-10f, 12f, 0f, 3f),
                PreviewRect(-21f, -15f, 1f, 2f),
                PreviewRect(12f, 21f, -1f, 1.5f),
                PreviewRect(-14f, 5f, -7f, 2f),
                PreviewRect(1f, 6f, 5.5f, 0.6f),
            }
        });
        roster.stages.Add(new MenuRoster.Stage
        {
            displayName = "FROST PEAK",
            description = "Slippery frozen glacier with low friction everywhere, twin ice elevators and a crystal cavern below.",
            sceneName = "FrostPeak",
            preview = frostPreview,
            previewColor = new Color(0.55f, 0.80f, 0.98f),
            platformColor = new Color(0.75f, 0.93f, 1.0f),
            previewPlatforms = new[]
            {
                PreviewRect(-11f, 11f, 0f, 3f),
                PreviewRect(-21f, -14f, 0.5f, 2f),
                PreviewRect(14f, 21f, 0.5f, 2f),
                PreviewRect(-9f, 9f, -6.5f, 2f),
                PreviewRect(-3.5f, 3.5f, 3.5f, 0.6f),
            }
        });
        roster.stages.Add(new MenuRoster.Stage
        {
            displayName = "VOLCANO ARENA",
            description = "A shattered basalt arena above a glowing lava pit, with an erupting vent and a moving obsidian lift.",
            sceneName = "Volcano",
            preview = volcanoPreview,
            previewColor = new Color(0.34f, 0.14f, 0.11f),
            platformColor = new Color(0.25f, 0.17f, 0.19f),
            previewPlatforms = new[]
            {
                PreviewRect(-10f, 10f, 0f, 3f),
                PreviewRect(-20f, -13f, 1f, 3f),
                PreviewRect(13f, 20f, 0.5f, 3f),
                PreviewRect(-8f, -2f, 4.4f, 0.35f),
                PreviewRect(2f, 8f, 5.5f, 0.35f),
            }
        });
        roster.stages.Add(new MenuRoster.Stage
        {
            displayName = "RANDOM",
            description = "Let fate pick the stage.",
            isRandom = true,
            previewColor = new Color(0.29f, 0.25f, 0.59f),
            platformColor = new Color(0.19f, 0.16f, 0.45f),
            previewPlatforms = new[] { new Rect(260, 300, 250, 70) }
        });

        EditorUtility.SetDirty(roster);
        AssetDatabase.SaveAssets();
        return roster;
    }

    static Rect PreviewRect(float x0, float x1, float top, float h)
    {
        const float scale = 14f;
        return new Rect(34f + (x0 + 24f) * scale, 40f + (9f - top) * scale, (x1 - x0) * scale, h * scale);
    }

    static Sprite RenderStagePreview(string scenePath, string previewPath)
    {
        Sprite result = null;
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        var go = new GameObject("PreviewCamera");
        RenderTexture rt = null;
        try
        {
            var cam = go.AddComponent<Camera>();
            cam.transform.position = new Vector3(1.5f, 1f, -62f);
            cam.transform.rotation = Quaternion.Euler(4f, 0f, 0f);
            cam.fieldOfView = 30f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.Skybox;
            rt = new RenderTexture(768, 512, 24);
            cam.targetTexture = rt;
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(768, 512, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 768, 512), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            Color c = tex.GetPixel(384, 400);
            if (c.r + c.g + c.b > 0.05f)
            {
                EnsureFolder(Path.GetDirectoryName(previewPath).Replace('\\', '/'));
                File.WriteAllBytes(previewPath, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(previewPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(previewPath);
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.SaveAndReimport();
                result = AssetDatabase.LoadAllAssetsAtPath(previewPath).OfType<Sprite>().FirstOrDefault();
            }
            else Debug.LogWarning("[SmashFighter] Stage preview render came out black for " + scenePath);
            Object.DestroyImmediate(tex);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[SmashFighter] Could not render stage preview (" + e.Message + "); using drawn boxes.");
        }
        finally
        {
            if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
            Object.DestroyImmediate(go);
        }
        return result;
    }

    // ---------- 4. fight scene ----------
    static void SetupFightScene(string scenePath, MenuRoster roster)
    {
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        foreach (var fc in Object.FindObjectsByType<FighterController>())
            if (fc && fc.transform.parent == null) Object.DestroyImmediate(fc.gameObject);

        Camera cam = Camera.main;
        FightCamera fightCam = null;
        if (cam != null)
        {
            var old = cam.GetComponent<FighterCamera>();
            if (old) Object.DestroyImmediate(old);
            fightCam = cam.GetComponent<FightCamera>();
            if (fightCam == null) fightCam = cam.gameObject.AddComponent<FightCamera>();
        }

        var boot = Object.FindAnyObjectByType<FightBootstrap>();
        if (boot == null) boot = new GameObject("FightBootstrap").AddComponent<FightBootstrap>();
        boot.roster = roster;
        boot.fightCamera = fightCam;
        boot.menuScene = "MainMenu";

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // ---------- 5. build scene list ----------
    static void SetBuildScenes()
    {
        string menu = MenuRoot + "/Scenes/MainMenu.unity";
        var list = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(menu, true),
            new EditorBuildSettingsScene(SkyRuinsScene, true),
            new EditorBuildSettingsScene(FrostPeakScene, true),
            new EditorBuildSettingsScene(VolcanoScene, true)
        };
        foreach (var s in EditorBuildSettings.scenes)
            if (s.path != menu && s.path != SkyRuinsScene && s.path != FrostPeakScene && s.path != VolcanoScene) list.Add(s);
        EditorBuildSettings.scenes = list.ToArray();
        if (File.Exists(menu)) EditorSceneManager.OpenScene(menu, OpenSceneMode.Single);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
