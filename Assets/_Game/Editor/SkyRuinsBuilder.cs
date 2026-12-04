using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: SmashFighter > Build Stage: Sky Ruins
// Builds a large multi-level floating-island stage from the Kenney Platformer Kit:
// invisible collision boxes for gameplay + Kenney blocks, earth, ruins and clouds for looks.
// Creates Stage_SkyRuins.prefab, SkyRuins_Data.asset and the scene SkyRuins.unity with Fighter_Croc.
public static class SkyRuinsBuilder
{
    const string Root = "Assets/_Game";
    const string Kenney = "Assets/ThirdParty/Kenney_PlatformerKit";
    const string MatDir = Root + "/Art/Materials";
    const string StagePrefabPath = Root + "/Prefabs/Stages/Stage_SkyRuins.prefab";
    const string DataPath = Root + "/Data/Stages/SkyRuins_Data.asset";
    const string ScenePath = Root + "/Scenes/SkyRuins.unity";
    const string RosterPath = Root + "/Menu/Data/MenuRoster.asset";

    // ---- layout (x from left to right, top of each surface) ----
    class Solid
    {
        public string name; public float x0, x1, bottom, top; public string look; public bool roots;
        public Solid(string name, float x0, float x1, float bottom, float top, string look, bool roots)
        { this.name = name; this.x0 = x0; this.x1 = x1; this.bottom = bottom; this.top = top; this.look = look; this.roots = roots; }
    }
    class Plat
    {
        public string name; public float x0, x1, top;
        public Plat(string name, float x0, float x1, float top) { this.name = name; this.x0 = x0; this.x1 = x1; this.top = top; }
    }

    static readonly Solid[] Solids =
    {
        new Solid("MainDeck",     -10f, 12f,  -3f,   0f,  "grass", false), // big central island (cave below)
        new Solid("Ruins",          7f, 11f,   0f,   3f,  "stone", false), // ruined building on the deck
        new Solid("RightLedge",    12f, 21f,  -2.5f, -1f, "grass", true),  // long lower ledge to the right
        new Solid("LeftIsland",   -21f, -15f, -1f,   1f,  "grass", true),  // small island to the left
        new Solid("LowerFloor",   -14f,  5f,  -9f,  -7f,  "grass", true),  // cave floor under the deck
        new Solid("BottomIsland",  15f, 20f, -11f,  -9f,  "grass", true),  // small island bottom right
    };

    static readonly Plat[] Plats =
    {
        new Plat("Platform_Left",    -7f, -2f,  3.5f),
        new Plat("Platform_Mid",      1f,  6f,  5.5f),
        new Plat("Platform_Ruins",    7f, 11f,  6.5f),
        new Plat("Platform_Island", -20f, -16f, 4.5f),
        new Plat("Platform_Cave",   -14f, -11f, -3.5f),
    };

    static readonly Vector2[] Spawns = { new Vector2(-6f, 0.5f), new Vector2(4f, 0.5f), new Vector2(-2f, 0.5f), new Vector2(1f, 0.5f) };

    const float Depth = 4f;          // collision depth (z from -2 to 2)
    static float kenneyScale = 1f;   // corrected if the Kenney models import at another size

    static Material earth, earthDark, rock, stone, stoneDark, stoneFar, cloud;
    static System.Random rnd;

    [MenuItem("SmashFighter/Build Stage: Sky Ruins")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Kenney))
        {
            EditorUtility.DisplayDialog("Sky Ruins", "Can't find the Kenney pack at " + Kenney, "OK");
            return;
        }
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Sky Ruins", "Stop Play mode first, then run this again.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            EditorUtility.DisplayProgressBar("Sky Ruins", "Materials", 0.05f);
            MakeMaterials();
            MeasureKenney();
            rnd = new System.Random(12345);   // same "random" details every time

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorUtility.DisplayProgressBar("Sky Ruins", "Stage", 0.2f);
            GameObject stageGo = BuildStage();

            EditorUtility.DisplayProgressBar("Sky Ruins", "Prefab and data", 0.8f);
            EnsureFolder(Root + "/Prefabs/Stages");
            GameObject stagePrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(stageGo, StagePrefabPath, InteractionMode.AutomatedAction);
            MakeStageData(stagePrefab);

            EditorUtility.DisplayProgressBar("Sky Ruins", "Camera, light, fighter", 0.9f);
            SetupSceneExtras();

            EnsureFolder(Root + "/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[SmashFighter] Sky Ruins built: " + ScenePath + ". Press Play to test.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[SmashFighter] Build Sky Ruins stopped: " + e.Message + "\n" + e.StackTrace);
            EditorUtility.DisplayDialog("Sky Ruins", "Stopped: " + e.Message, "OK");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // ---------------- stage ----------------
    static GameObject BuildStage()
    {
        var root = new GameObject("Stage_SkyRuins");
        var stage = root.AddComponent<Stage>();
        Transform collision = Child(root.transform, "Collision");
        Transform spawns = Child(root.transform, "SpawnPoints");
        Transform hazards = Child(root.transform, "Hazards");
        Transform visuals = Child(root.transform, "Visuals");
        Transform islands = Child(visuals, "Islands");
        Transform deco = Child(visuals, "Decoration");
        Transform background = Child(visuals, "Background");

        int ground = LayerMask.NameToLayer("Ground");
        int platform = LayerMask.NameToLayer("Platform");

        // solid ground: invisible box + art
        foreach (Solid s in Solids)
        {
            float w = s.x1 - s.x0, h = s.top - s.bottom;
            Vector3 center = new Vector3((s.x0 + s.x1) * 0.5f, (s.top + s.bottom) * 0.5f, 0f);
            ColliderBox(collision, s.name, center, new Vector3(w, h, Depth), ground);
            Transform art = Child(islands, "Art_" + s.name);
            if (s.look == "stone") StoneBlock(art, s); else GrassBlock(art, s);
            if (s.roots) Roots(art, s);
        }

        // pass-through platforms
        foreach (Plat p in Plats)
        {
            float w = p.x1 - p.x0;
            Vector3 center = new Vector3((p.x0 + p.x1) * 0.5f, p.top - 0.15f, 0f);
            ColliderBox(collision, p.name, center, new Vector3(w, 0.3f, 2f), platform);
            Transform art = Child(islands, "Art_" + p.name);
            for (float x = p.x0 + 0.5f; x < p.x1; x += 1f)
                for (float z = -0.5f; z <= 0.5f; z += 1f)
                    PlaceKenney("block-grass-low", art, new Vector3(x, 0f, z), p.top - 0.5f, Vector3.one, false);
            Box(art, "Underside", new Vector3((p.x0 + p.x1) * 0.5f, p.top - 0.75f, 0f), new Vector3(w - 0.6f, 0.5f, 1.6f), earthDark);
        }

        // elevator on the far right: links the bottom island and the right ledge
        var elevator = new GameObject("Elevator");
        elevator.transform.SetParent(hazards, false);
        elevator.transform.position = new Vector3(22.5f, -9.15f, 0f);
        elevator.layer = platform;
        var eBox = elevator.AddComponent<BoxCollider>();
        eBox.size = new Vector3(3f, 0.3f, 2f);
        var mover = elevator.AddComponent<MovingPlatform>();
        mover.pointA = Vector3.zero;
        mover.pointB = new Vector3(0f, 8.15f, 0f);
        mover.speed = 2.5f;
        mover.waitTime = 1f;
        for (float x = -1f; x <= 1f; x += 1f)
            for (float z = -0.5f; z <= 0.5f; z += 1f)
                PlaceKenney("block-moving", elevator.transform, elevator.transform.position + new Vector3(x, 0f, z), -9f, Vector3.one, true);

        // spawn points
        var spawnList = new List<Transform>();
        for (int i = 0; i < Spawns.Length; i++)
        {
            var sp = new GameObject("Spawn_P" + (i + 1)).transform;
            sp.SetParent(spawns, false);
            sp.position = new Vector3(Spawns[i].x, Spawns[i].y, 0f);
            spawnList.Add(sp);
        }
        stage.spawnPoints = spawnList.ToArray();
        stage.blastZone = new Rect(-40f, -26f, 86f, 50f);
        stage.cameraBounds = new Rect(-22f, -10f, 46f, 18f);

        Decorate(deco);
        BuildBackground(background);
        return root;
    }

    // grass top made of Kenney blocks, then a jagged dirt cliff underneath
    static void GrassBlock(Transform art, Solid s)
    {
        float x = s.x0;
        while (x < s.x1 - 0.01f)
        {
            if (s.x1 - x >= 2f)
            {
                for (float z = -1f; z <= 1f; z += 2f)
                    PlaceKenney("block-grass-large", art, new Vector3(x + 1f, 0f, z), s.top - 1f, Vector3.one, false);
                x += 2f;
            }
            else
            {
                for (float z = -1.5f; z <= 1.5f; z += 1f)
                    PlaceKenney("block-grass", art, new Vector3(x + 0.5f, 0f, z), s.top - 1f, Vector3.one, false);
                x += 1f;
            }
        }
        Cliff(art, s.x0, s.x1, s.top - 1f, s.bottom, 0f);
    }

    // rows of slightly uneven dirt boxes: reads as a rocky cliff instead of one flat slab
    static void Cliff(Transform art, float x0, float x1, float top, float bottom, float zCenter)
    {
        int row = 0;
        for (float y = top; y > bottom + 0.01f; y -= 1f, row++)
        {
            float h = Mathf.Min(1f, y - bottom);
            Material m = row == 0 ? earth : earthDark;
            for (float x = x0; x < x1 - 0.01f; x += 2f)
            {
                float w = Mathf.Min(2f, x1 - x);
                float inset = (float)rnd.NextDouble() * 0.18f;
                float depth = Depth - 0.15f - (float)rnd.NextDouble() * 0.35f;
                Box(art, "Dirt", new Vector3(x + w * 0.5f, y - h * 0.5f, zCenter - (float)rnd.NextDouble() * 0.1f),
                    new Vector3(w - inset, h, depth), m);
            }
        }
    }

    // ruined temple block: stone walls, corner pillars, a big doorway, bricks and a flag on top
    static void StoneBlock(Transform art, Solid s)
    {
        float w = s.x1 - s.x0, h = s.top - s.bottom, cx = (s.x0 + s.x1) * 0.5f;
        Box(art, "Walls", new Vector3(cx, s.bottom + h * 0.5f, 0.1f), new Vector3(w - 0.4f, h, Depth - 0.3f), stone);
        foreach (float px in new[] { s.x0 + 0.3f, s.x1 - 0.3f })
            foreach (float pz in new[] { -1.75f, 1.75f })
                Box(art, "Pillar", new Vector3(px, s.bottom + h * 0.5f, pz), new Vector3(0.6f, h + 0.1f, 0.6f), stoneDark);
        Box(art, "Cornice", new Vector3(cx, s.top - 0.15f, 0f), new Vector3(w + 0.1f, 0.3f, Depth + 0.1f), stoneDark);
        Box(art, "Base", new Vector3(cx, s.bottom + 0.15f, 0f), new Vector3(w + 0.1f, 0.3f, Depth + 0.1f), stoneDark);
        // doorway on the front face (decoration only; the block is still solid)
        PlaceKenney("door-large-open", art, new Vector3(cx, 0f, -2.05f), s.bottom + 0.3f, new Vector3(2.2f, 2.2f, 1f), false);
        // broken crenellation: skip some bricks
        for (float x = s.x0 + 0.25f; x < s.x1; x += 0.5f)
        {
            if (rnd.NextDouble() < 0.35) continue;
            PlaceKenney("brick", art, new Vector3(x, 0f, 1.75f), s.top, Vector3.one, false);
        }
        PlaceKenney("flag", art, new Vector3(s.x1 - 0.6f, 0f, 1.5f), s.top, Vector3.one * 1.6f, false);
    }

    // stepped rock underneath a floating island, a little uneven
    static void Roots(Transform art, Solid s)
    {
        float w = s.x1 - s.x0;
        float cx = (s.x0 + s.x1) * 0.5f;
        float y = s.bottom;
        float[] widths = { 0.85f, 0.6f, 0.38f, 0.18f };
        float[] heights = { 1.2f, 1.4f, 1.4f, 1.2f };
        for (int i = 0; i < widths.Length; i++)
        {
            float off = ((float)rnd.NextDouble() - 0.5f) * w * 0.12f;
            float d = (Depth - 0.4f) * Mathf.Max(widths[i], 0.35f);
            Box(art, "Rock" + i, new Vector3(cx + off, y - heights[i] * 0.5f, 0.2f), new Vector3(w * widths[i], heights[i], d), i == 0 ? earthDark : rock);
            if (i < 2)   // a second, offset lump makes the silhouette less boxy
                Box(art, "RockLump" + i, new Vector3(cx - off * 2f + w * 0.12f, y - heights[i] * 0.6f, 0.4f),
                    new Vector3(w * widths[i] * 0.6f, heights[i] * 1.2f, d * 0.8f), rock);
            y -= heights[i];
        }
    }

    static void Decorate(Transform deco)
    {
        // behind the fighting line (z 0.8 .. 1.8) so props never cover the fighters
        // main deck
        Prop(deco, "tree", -8.6f, 0f, 1.2f, 1.7f);
        Prop(deco, "tree-pine", -5.2f, 0f, 1.5f, 1.4f);
        Prop(deco, "hedge", -3.2f, 0f, 1.6f, 1.6f);
        Prop(deco, "hedge", -1.6f, 0f, 1.6f, 1.6f);
        Prop(deco, "flowers-tall", 0.3f, 0f, 1.4f, 1.4f);
        Prop(deco, "sign", 2.2f, 0f, 1.2f, 1.5f);
        Prop(deco, "flowers", 3.6f, 0f, 1.5f, 1.3f);
        Prop(deco, "barrel", 5.6f, 0f, 1.2f, 1.3f);
        Prop(deco, "crate", 6.3f, 0f, 1.4f, 1.3f);
        Prop(deco, "crate", 6.3f, 0.65f, 1.4f, 1.0f);
        // small grass tufts at the front edge (low, so they never hide anyone)
        foreach (float x in new[] { -9f, -6.5f, -0.5f, 4.5f })
            Prop(deco, "grass", x, 0f, -1.7f, 1.0f);
        // ruins top
        Prop(deco, "poles", 8.2f, 3f, 1.2f, 1.2f);
        // right ledge
        Prop(deco, "tree-pine", 18.8f, -1f, 1.3f, 1.6f);
        Prop(deco, "tree-pine-small", 16.8f, -1f, 1.5f, 1.3f);
        Prop(deco, "rocks", 14f, -1f, 1.5f, 1.3f);
        Prop(deco, "fence-straight", 20.3f, -1f, 1.7f, 1.2f);
        Prop(deco, "grass", 13f, -1f, -1.7f, 1f);
        // left island
        Prop(deco, "tree", -19.6f, 1f, 1.2f, 1.4f);
        Prop(deco, "fence-broken", -17.2f, 1f, 1.7f, 1.1f);
        Prop(deco, "mushrooms", -16f, 1f, 1.3f, 1.2f);
        Prop(deco, "chest", -18f, 4.5f, 0.5f, 1.2f);   // on the island's upper platform
        // cave floor
        Prop(deco, "tree-pine-small", -12.6f, -7f, 1.2f, 1.4f);
        Prop(deco, "mushrooms", -6f, -7f, 1.4f, 1.3f);
        Prop(deco, "mushrooms", 1.5f, -7f, 1.5f, 1.1f);
        Prop(deco, "stones", -2.5f, -7f, 1.4f, 1.3f);
        Prop(deco, "barrel", 3.6f, -7f, 1.3f, 1.2f);
        // ladder hanging down the back of the main deck into the cave (decoration)
        PlaceKenney("ladder-long", deco, new Vector3(-9.2f, 0f, 1.85f), -7f, new Vector3(1.2f, 1.75f, 1f), false);
        // bottom island
        Prop(deco, "stones", 17f, -9f, 1.4f, 1.2f);
        Prop(deco, "flowers", 18.8f, -9f, 1.3f, 1.2f);
    }

    static void BuildBackground(Transform bg)
    {
        // --- temple ruins behind the main deck (z = 10) ---
        Transform temple = Child(bg, "Temple");
        Box(temple, "Temple_Floor", new Vector3(3f, -0.6f, 14f), new Vector3(20f, 1.2f, 5f), stoneFar);
        Cliff(temple, -6f, 12f, -1.2f, -4.2f, 14f);
        float[] heights = { 6f, 6f, 3.5f, 6f, 2.2f, 6f };   // some columns are broken
        for (int i = 0; i < heights.Length; i++)
        {
            float x = -4.5f + i * 3.2f;
            Box(temple, "Column_Base", new Vector3(x, 0.2f, 14f), new Vector3(1.3f, 0.4f, 1.3f), stoneFar);
            Box(temple, "Column", new Vector3(x, 0.4f + heights[i] * 0.5f, 14f), new Vector3(0.8f, heights[i], 0.8f), stoneFar);
            if (heights[i] >= 6f)
                Box(temple, "Column_Top", new Vector3(x, 6.6f, 14f), new Vector3(1.2f, 0.4f, 1.2f), stoneFar);
        }
        Box(temple, "Lintel_Left", new Vector3(-1.3f, 7.1f, 14f), new Vector3(7.6f, 0.6f, 1.4f), stoneFar);
        Box(temple, "Lintel_Right", new Vector3(11.3f, 7.1f, 14f), new Vector3(1.6f, 0.6f, 1.4f), stoneFar);
        // a fallen column lying on the floor
        var fallen = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        fallen.name = "Fallen_Column";
        Object.DestroyImmediate(fallen.GetComponent<Collider>());
        fallen.transform.SetParent(temple, false);
        fallen.transform.position = new Vector3(6.5f, 0.4f, 15.5f);
        fallen.transform.rotation = Quaternion.Euler(0f, 15f, 90f);
        fallen.transform.localScale = new Vector3(0.8f, 2.2f, 0.8f);
        fallen.GetComponent<Renderer>().sharedMaterial = stoneFar;

        // --- domed tower, further back ---
        Transform tower = Child(bg, "Tower");
        Box(tower, "Tower_Body", new Vector3(-13f, 2.5f, 26f), new Vector3(4.5f, 11f, 4.5f), stoneFar);
        Box(tower, "Tower_Ring", new Vector3(-13f, 8.2f, 26f), new Vector3(5f, 0.5f, 5f), stoneFar);
        var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dome.name = "Tower_Dome";
        Object.DestroyImmediate(dome.GetComponent<Collider>());
        dome.transform.SetParent(tower, false);
        dome.transform.position = new Vector3(-13f, 8.5f, 26f);
        dome.transform.localScale = new Vector3(4.3f, 3.8f, 4.3f);
        dome.GetComponent<Renderer>().sharedMaterial = stoneFar;
        Cliff(tower, -15.5f, -10.5f, -3f, -6f, 26f);

        // --- far city towers on their own islands (fade into the fog) ---
        float[,] far = { { 18f, 45f, 11f }, { 26f, 52f, 15f }, { 34f, 44f, 9f }, { -30f, 55f, 13f } };
        for (int i = 0; i < far.GetLength(0); i++)
        {
            float x = far[i, 0], z = far[i, 1], h = far[i, 2];
            Box(bg, "FarTower", new Vector3(x, h * 0.5f - 2f, z), new Vector3(5f, h, 5f), stoneFar);
            Box(bg, "FarTower_Rock", new Vector3(x, -4f, z), new Vector3(6f, 4f, 6f), rock);
        }

        // --- small floating islands in the distance, built from Kenney blocks ---
        Vector3[] islands = { new Vector3(-30f, 6f, 26f), new Vector3(34f, 3f, 30f), new Vector3(-36f, -6f, 22f), new Vector3(30f, -9f, 18f) };
        foreach (Vector3 p in islands)
        {
            Transform isl = Child(bg, "FarIsland");
            for (int i = -1; i <= 1; i++)
                PlaceKenney("block-grass-large", isl, new Vector3(p.x + i * 2f, 0f, p.z), p.y - 1f, Vector3.one, false);
            Box(isl, "Rock", new Vector3(p.x, p.y - 2f, p.z), new Vector3(4.5f, 2f, 1.6f), rock);
            Box(isl, "Rock", new Vector3(p.x, p.y - 3.5f, p.z), new Vector3(2f, 1.5f, 1.2f), rock);
            PlaceKenney("tree", isl, new Vector3(p.x - 1f, 0f, p.z), p.y, Vector3.one * 1.4f, false);
        }

        // --- sea of clouds below ---
        for (int i = 0; i < 22; i++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            c.name = "Cloud";
            Object.DestroyImmediate(c.GetComponent<Collider>());
            c.transform.SetParent(bg, false);
            float x = -70f + i * 7f + (float)rnd.NextDouble() * 4f;
            float z = 4f + (float)rnd.NextDouble() * 40f;
            c.transform.position = new Vector3(x, -20f + (float)rnd.NextDouble() * 3f, z);
            c.transform.localScale = new Vector3(14f + (float)rnd.NextDouble() * 10f, 3.5f + (float)rnd.NextDouble() * 2f, 9f + (float)rnd.NextDouble() * 6f);
            c.GetComponent<Renderer>().sharedMaterial = cloud;
        }
        // a few high clouds in the sky
        for (int i = 0; i < 6; i++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            c.name = "HighCloud";
            Object.DestroyImmediate(c.GetComponent<Collider>());
            c.transform.SetParent(bg, false);
            c.transform.position = new Vector3(-45f + i * 18f + (float)rnd.NextDouble() * 6f, 14f + (float)rnd.NextDouble() * 6f, 45f + (float)rnd.NextDouble() * 15f);
            c.transform.localScale = new Vector3(16f, 3f, 6f);
            c.GetComponent<Renderer>().sharedMaterial = cloud;
        }
    }

    // ---------------- scene extras ----------------
    static void SetupSceneExtras()
    {
        // sky: procedural skybox + soft blue fog so the background fades into the distance
        string skyPath = MatDir + "/M_SkyboxSkyRuins.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (sky == null && skyShader != null)
        {
            sky = new Material(skyShader);
            AssetDatabase.CreateAsset(sky, skyPath);
        }
        if (sky != null)
        {
            if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(0.45f, 0.62f, 0.95f));
            if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(0.85f, 0.9f, 0.97f));
            if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 0.7f);
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.25f);
            if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.03f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
        }
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.74f, 0.85f, 0.98f);
        RenderSettings.fogStartDistance = 35f;
        RenderSettings.fogEndDistance = 140f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.74f, 0.95f);
        RenderSettings.ambientEquatorColor = new Color(0.68f, 0.70f, 0.72f);
        RenderSettings.ambientGroundColor = new Color(0.42f, 0.36f, 0.32f);

        foreach (var l in Object.FindObjectsByType<Light>())
        {
            if (l.type != LightType.Directional) continue;
            l.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
            l.color = new Color(1f, 0.95f, 0.86f);
            l.intensity = 1.3f;
            l.shadows = LightShadows.Soft;
            RenderSettings.sun = l;
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(-1f, 4f, -24f);
            cam.transform.rotation = Quaternion.Euler(8f, 0f, 0f);   // look slightly down onto the platforms
            cam.fieldOfView = 35f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.Skybox;
            if (cam.GetComponent<FightCamera>() == null) cam.gameObject.AddComponent<FightCamera>();
        }

        // FightBootstrap spawns the two fighters picked in the menu (Croc vs Dino when started directly)
        var boot = new GameObject("FightBootstrap").AddComponent<FightBootstrap>();
        boot.roster = AssetDatabase.LoadAssetAtPath<MemeFighter.MenuRoster>(RosterPath);
        boot.fightCamera = cam != null ? cam.GetComponent<FightCamera>() : null;
        if (boot.roster == null)
            Debug.LogWarning("[SmashFighter] No menu roster yet: run SmashFighter > Build Game (menu + fight) so the stage knows which fighters to spawn.");
    }

    static void MakeStageData(GameObject stagePrefab)
    {
        EnsureFolder(Root + "/Data/Stages");
        var data = AssetDatabase.LoadAssetAtPath<StageData>(DataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<StageData>();
            AssetDatabase.CreateAsset(data, DataPath);
        }
        data.stageName = "Sky Ruins";
        data.description = "A big floating island with ruins on top, a cave underneath and small islands on both sides.";
        data.stagePrefab = stagePrefab;
        EditorUtility.SetDirty(data);

        var stage = stagePrefab.GetComponent<Stage>();
        if (stage != null && stage.data != data)
        {
            stage.data = data;
            PrefabUtility.SavePrefabAsset(stagePrefab);
        }
    }

    // ---------------- helpers ----------------
    static void MakeMaterials()
    {
        EnsureFolder(MatDir);
        // colours picked to match the Kenney dirt and to fade into the sky with distance
        earth = Mat("M_Earth", new Color(0.74f, 0.44f, 0.29f), 0.05f);
        earthDark = Mat("M_EarthDark", new Color(0.55f, 0.33f, 0.23f), 0.05f);
        rock = Mat("M_Rock", new Color(0.44f, 0.38f, 0.36f), 0.1f);
        stone = Mat("M_Stone", new Color(0.90f, 0.86f, 0.78f), 0.15f);
        stoneDark = Mat("M_StoneDark", new Color(0.74f, 0.70f, 0.63f), 0.15f);
        stoneFar = Mat("M_StoneFar", new Color(0.60f, 0.67f, 0.80f), 0.05f);
        cloud = Mat("M_Cloud", new Color(0.98f, 0.99f, 1f), 0f);
    }

    static Material Mat(string name, Color color, float smoothness)
    {
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color); else m.color = color;
            EditorUtility.SetDirty(m);
            return m;
        }
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color); else m.color = color;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // Kenney blocks should be 1 unit tall; correct the scale if the import differs.
    static void MeasureKenney()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + "/block-grass.fbx");
        if (asset == null) throw new System.Exception("Kenney block-grass.fbx not found in " + Kenney);
        var g = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        Bounds b = Bounds(g);
        Object.DestroyImmediate(g);
        kenneyScale = b.size.y > 0.0001f ? 1f / b.size.y : 1f;
        if (Mathf.Abs(kenneyScale - 1f) < 0.02f) kenneyScale = 1f;
    }

    // Place a Kenney model so its footprint is centred on (x, z) and its bottom (or top) is at y.
    static GameObject PlaceKenney(string model, Transform parent, Vector3 xz, float y, Vector3 scale, bool alignTop)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + "/" + model + ".fbx");
        if (asset == null) { Debug.LogWarning("[SmashFighter] Missing Kenney model " + model); return null; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        g.transform.SetParent(parent, true);
        g.transform.localScale = Vector3.Scale(scale, Vector3.one * kenneyScale);
        g.transform.position = Vector3.zero;
        Bounds b = Bounds(g);
        float dy = alignTop ? y - b.max.y : y - b.min.y;
        g.transform.position = new Vector3(xz.x - b.center.x, dy, xz.z - b.center.z);
        foreach (var c in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        return g;
    }

    static void Prop(Transform parent, string model, float x, float groundY, float z, float size)
    {
        PlaceKenney(model, parent, new Vector3(x, 0f, z), groundY, Vector3.one * size, false);
    }

    static Bounds Bounds(GameObject g)
    {
        Renderer[] rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static void ColliderBox(Transform parent, string name, Vector3 center, Vector3 size, int layer)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.position = center;
        g.transform.localScale = size;
        if (layer >= 0) g.layer = layer;
        g.GetComponent<MeshRenderer>().enabled = false;   // invisible: the art shows instead
    }

    static void Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());   // art only
        g.transform.SetParent(parent, false);
        g.transform.position = center;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = mat;
    }

    static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
