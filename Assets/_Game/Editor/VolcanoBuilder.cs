using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds a compact volcanic arena with basalt ledges, a moving lift, a bounce pad and a lava pit.
public static class VolcanoBuilder
{
    const string Root = "Assets/_Game";
    const string ScenePath = Root + "/Scenes/Volcano.unity";
    const string PrefabPath = Root + "/Prefabs/Stages/Stage_Volcano.prefab";
    const string DataPath = Root + "/Data/Stages/Volcano_Data.asset";
    const string MaterialDir = Root + "/Art/Materials";
    const string RosterPath = Root + "/Menu/Data/MenuRoster.asset";

    [MenuItem("SmashFighter/Build Stage: Volcano")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Volcano", "Stop Play mode before building the stage.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        try
        {
            Material basalt = MakeMaterial("M_VolcanoBasalt", new Color(0.12f, 0.10f, 0.14f), Color.black);
            Material hotRock = MakeMaterial("M_VolcanoHotRock", new Color(0.25f, 0.12f, 0.12f), new Color(0.32f, 0.035f, 0.008f));
            Material lava = MakeMaterial("M_VolcanoLava", new Color(1f, 0.20f, 0.015f), new Color(1f, 0.11f, 0.005f));
            Material ember = MakeMaterial("M_VolcanoEmber", new Color(1f, 0.48f, 0.04f), new Color(1f, 0.30f, 0.015f));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var stageRoot = new GameObject("Stage_Volcano");
            var stage = stageRoot.AddComponent<Stage>();
            int ground = LayerMask.NameToLayer("Ground");
            int platform = LayerMask.NameToLayer("Platform");
            int fighter = LayerMask.NameToLayer("Fighter");
            if (ground < 0 || platform < 0 || fighter < 0)
                Debug.LogWarning("[SmashFighter] Ground/Platform/Fighter layers are missing. Run the game setup first.");

            var arena = Child(stageRoot.transform, "Arena");
            int g = ground < 0 ? 0 : ground;
            int p = platform < 0 ? 0 : platform;

            // Main island and two separated side ledges.
            Solid(arena, "Basalt_Main", new Vector3(0f, -1.5f, 0f), new Vector3(20f, 3f, 4f), g, basalt);
            Solid(arena, "Basalt_LeftLedge", new Vector3(-17.5f, -0.5f, 0f), new Vector3(9f, 3f, 4f), g, hotRock);
            Solid(arena, "Basalt_RightLedge", new Vector3(17.5f, -1f, 0f), new Vector3(9f, 3f, 4f), g, hotRock);
            Solid(arena, "Lower_Rescue_Island", new Vector3(0f, -7.1f, 0f), new Vector3(7f, 0.5f, 3f), g, basalt);

            // Pass-through platforms above the lava.
            Platform(arena, "Platform_Left", new Vector3(-5f, 4.4f, 0f), new Vector3(6f, 0.35f, 3f), p, basalt);
            Platform(arena, "Platform_Right", new Vector3(5f, 5.5f, 0f), new Vector3(6f, 0.35f, 3f), p, basalt);
            Platform(arena, "Platform_Crater_Rim", new Vector3(0f, 7.8f, 0f), new Vector3(4.5f, 0.4f, 3f), p, hotRock);

            // A moving obsidian lift and an eruption pad make the center route risky.
            var lift = new GameObject("Obsidian_Lift");
            lift.transform.SetParent(arena, false);
            lift.transform.position = new Vector3(10.5f, -5f, 0f);
            lift.layer = p;
            var liftCollider = lift.AddComponent<BoxCollider>();
            liftCollider.size = new Vector3(4f, 0.45f, 3f);
            var mover = lift.AddComponent<MovingPlatform>();
            mover.pointA = Vector3.zero;
            mover.pointB = new Vector3(0f, 8f, 0f);
            mover.speed = 2.2f;
            mover.waitTime = 0.8f;
            SolidVisual(lift.transform, "Lift_Visual", Vector3.zero, new Vector3(4f, 0.45f, 3f), basalt);

            int fighterMask = fighter < 0 ? 0 : 1 << fighter;
            var geyser = new GameObject("Eruption_Pad");
            geyser.transform.SetParent(arena, false);
            geyser.transform.position = new Vector3(-11.2f, 1.15f, 0f);
            var pad = geyser.AddComponent<BouncePad>();
            pad.launchSpeed = 24f;
            pad.size = new Vector3(2.4f, 0.8f, 2.5f);
            pad.fighterMask = fighterMask;
            SolidVisual(geyser.transform, "Glowing_Vent", Vector3.zero, new Vector3(2.1f, 0.3f, 2.4f), ember);

            // Emissive lava is visual only; falling into the pit leads to the blast zone below it.
            SolidVisual(arena, "Lava_Pit", new Vector3(0f, -10.2f, 1.5f), new Vector3(48f, 1.1f, 5f), lava);
            for (int i = -3; i <= 3; i++)
                SolidVisual(arena, "Lava_Spout_" + i, new Vector3(i * 5.5f, -9.45f, 1f), new Vector3(0.8f, 0.45f, 3.8f), ember);

            // A dark volcano silhouette and crater glow sit behind the playable geometry.
            var backdrop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            backdrop.name = "Volcano_Silhouette";
            backdrop.transform.SetParent(stageRoot.transform, false);
            backdrop.transform.position = new Vector3(0f, -5.2f, 17f);
            backdrop.transform.localScale = new Vector3(47f, 26f, 5f);
            backdrop.GetComponent<Renderer>().sharedMaterial = basalt;
            Object.DestroyImmediate(backdrop.GetComponent<Collider>());
            SolidVisual(stageRoot.transform, "Crater_Glow", new Vector3(0f, 6.8f, 13.8f), new Vector3(6f, 0.35f, 1f), lava);

            var spawns = new List<Transform>();
            AddSpawn(stageRoot.transform, spawns, "Spawn_P1", new Vector3(-5.5f, 0.15f, 0f));
            AddSpawn(stageRoot.transform, spawns, "Spawn_P2", new Vector3(5.5f, 0.15f, 0f));
            AddSpawn(stageRoot.transform, spawns, "Spawn_P3", new Vector3(-16f, 1.1f, 0f));
            AddSpawn(stageRoot.transform, spawns, "Spawn_P4", new Vector3(16f, 0.6f, 0f));
            stage.spawnPoints = spawns.ToArray();
            stage.blastZone = new Rect(-31f, -16f, 62f, 37f);
            stage.cameraBounds = new Rect(-23f, -7f, 46f, 21f);

            var cam = Camera.main;
            if (cam)
            {
                cam.transform.position = new Vector3(0f, 3f, -24f);
                cam.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
                cam.fieldOfView = 35f;
                cam.farClipPlane = 300f;
                if (!cam.GetComponent<FightCamera>()) cam.gameObject.AddComponent<FightCamera>();
            }
            var light = Object.FindFirstObjectByType<Light>();
            if (light && light.type == LightType.Directional)
            {
                light.color = new Color(1f, 0.72f, 0.48f);
                light.intensity = 1.15f;
                light.transform.rotation = Quaternion.Euler(38f, -25f, 0f);
                RenderSettings.sun = light;
            }

            EnsureFolder(Root + "/Prefabs/Stages");
            EnsureFolder(Root + "/Data/Stages");
            GameObject stagePrefab = PrefabUtility.SaveAsPrefabAsset(stageRoot, PrefabPath);
            StageData data = AssetDatabase.LoadAssetAtPath<StageData>(DataPath);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<StageData>();
                AssetDatabase.CreateAsset(data, DataPath);
            }
            data.stageName = "Volcano Arena";
            data.description = "A shattered basalt arena above a glowing lava pit, with an erupting vent and a moving obsidian lift.";
            data.stagePrefab = stagePrefab;
            EditorUtility.SetDirty(data);
            var savedStage = stagePrefab.GetComponent<Stage>();
            if (savedStage) { savedStage.data = data; PrefabUtility.SavePrefabAsset(stagePrefab); }
            stage.data = data;
            EditorUtility.SetDirty(stage);

            SetupFightBootstrap();
            EnsureFolder(Root + "/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild();
            AssetDatabase.SaveAssets();
            Debug.Log("[SmashFighter] Volcano Arena built at " + ScenePath + ". Run Build Game to add it to the menu.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[SmashFighter] Volcano build stopped: " + e.Message + "\n" + e.StackTrace);
            EditorUtility.DisplayDialog("Volcano", "Build stopped: " + e.Message + "\nSee the Console for details.", "OK");
        }
    }

    static void SetupFightBootstrap()
    {
        var cam = Camera.main;
        var boot = Object.FindAnyObjectByType<FightBootstrap>();
        if (!boot) boot = new GameObject("FightBootstrap").AddComponent<FightBootstrap>();
        boot.roster = AssetDatabase.LoadAssetAtPath<MemeFighter.MenuRoster>(RosterPath);
        boot.fightCamera = cam ? cam.GetComponent<FightCamera>() : null;
        boot.menuScene = "MainMenu";
    }

    static Material MakeMaterial(string name, Color color, Color emission)
    {
        EnsureFolder(MaterialDir);
        string path = MaterialDir + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Standard");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        else material.color = color;
        if (material.HasProperty("_EmissionColor"))
        {
            material.SetColor("_EmissionColor", emission);
            if (emission.maxColorComponent > 0f) material.EnableKeyword("_EMISSION");
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    static void Solid(Transform parent, string name, Vector3 center, Vector3 size, int layer, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.localScale = size;
        go.layer = layer;
        go.GetComponent<Renderer>().sharedMaterial = material;
    }

    static void Platform(Transform parent, string name, Vector3 center, Vector3 size, int layer, Material material)
    {
        Solid(parent, name, center, size, layer, material);
    }

    static void SolidVisual(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static void AddSpawn(Transform parent, List<Transform> list, string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        list.Add(go.transform);
    }

    static void AddSceneToBuild()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        int index = scenes.FindIndex(s => s.path == ScenePath);
        var scene = new EditorBuildSettingsScene(ScenePath, true);
        if (index >= 0) scenes[index] = scene; else scenes.Add(scene);
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
