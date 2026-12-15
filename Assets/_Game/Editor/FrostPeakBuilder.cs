using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Menu: SmashFighter > Build Stage: Frost Peak
// Map băng giá đối kháng bất đối xứng: hẻm núi băng đôi, cầu băng trôi ở giữa,
// bệ nhún băng bên trái, thành băng cao bên phải và toàn bộ bề mặt trơn trượt.
public static class FrostPeakBuilder
{
    const string Root = "Assets/_Game";
    const string Kenney = "Assets/ThirdParty/Kenney_PlatformerKit";
    const string MatDir = Root + "/Art/Materials";
    const string StagePrefabPath = Root + "/Prefabs/Stages/Stage_FrostPeak.prefab";
    const string DataPath = Root + "/Data/Stages/FrostPeak_Data.asset";
    const string ScenePath = Root + "/Scenes/FrostPeak.unity";
    const string RosterPath = Root + "/Menu/Data/MenuRoster.asset";

    // Hệ số trượt băng áp dụng cho toàn bộ mặt sàn & bục
    const float IceAccelMultiplier = 0.22f;
    const float IceFrictionMultiplier = 0.10f;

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

    // Bố cục hẻm núi đôi bất đối xứng (khoảng trống x: -6.5 .. 6.5 ở giữa dành cho cầu băng trôi)
    static readonly Solid[] Solids =
    {
        new Solid("LeftGlacier",      -20.5f, -6.5f, -4.0f, -0.5f, "snow", true),  // bờ băng trái (thấp, rộng, có bệ nhún)
        new Solid("RightGlacier",       6.5f, 20.5f, -3.5f,  1.0f, "snow", true),  // bờ băng phải (cao hơn bờ trái)
        new Solid("FrostCitadelStep",  14.5f, 19.5f,  1.0f,  3.8f, "ice",  false), // bậc thành băng cao ở rìa phải
    };

    // Các bục băng nhảy xuyên một chiều ở tầng cao và đáy hẻm vực
    static readonly Plat[] Plats =
    {
        new Plat("Platform_SkyCenter",   -3.5f,   3.5f,  5.6f), // bục băng cao trên đỉnh hẻm vực
        new Plat("Platform_LeftShelf",  -18.0f, -13.0f,  3.2f), // bục phụ phía trên bờ trái
        new Plat("Platform_RightStep",    7.5f,  12.5f,  4.4f), // bục trung chuyển lên thành băng phải
        new Plat("Platform_AbyssShard",  -2.5f,   2.5f, -4.8f), // mảnh băng cứu nguy dưới đáy vực giữa
    };

    static readonly Vector2[] Spawns =
    {
        new Vector2(-13.0f, 0.0f), // P1: bờ băng trái
        new Vector2( 10.5f, 1.5f), // P2: bờ băng phải
        new Vector2(-17.0f, 0.0f), // P3: rìa ngoài bờ trái
        new Vector2( 17.0f, 4.3f), // P4: trên đỉnh thành băng phải
    };

    const float Depth = 4f;
    static float kenneyScale = 1f;

    static Material permafrost, permafrostDark, glacierRock, iceBlock, iceDark, mountainFar, auroraGreen, auroraCyan, mistCloud;
    static System.Random rnd;

    [MenuItem("SmashFighter/Build Stage: Frost Peak")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(Kenney))
        {
            EditorUtility.DisplayDialog("Frost Peak", "Can't find the Kenney pack at " + Kenney, "OK");
            return;
        }
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Frost Peak", "Stop Play mode first, then run this again.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        try
        {
            EditorUtility.DisplayProgressBar("Frost Peak", "Materials", 0.05f);
            MakeMaterials();
            MeasureKenney();
            rnd = new System.Random(20269);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorUtility.DisplayProgressBar("Frost Peak", "Stage", 0.2f);
            GameObject stageGo = BuildStage();

            EditorUtility.DisplayProgressBar("Frost Peak", "Prefab and data", 0.8f);
            EnsureFolder(Root + "/Prefabs/Stages");
            GameObject stagePrefab = PrefabUtility.SaveAsPrefabAssetAndConnect(stageGo, StagePrefabPath, InteractionMode.AutomatedAction);
            MakeStageData(stagePrefab);

            EditorUtility.DisplayProgressBar("Frost Peak", "Camera, light, fighter", 0.9f);
            SetupSceneExtras();

            EnsureFolder(Root + "/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[SmashFighter] Frost Peak built: " + ScenePath + ". Press Play to test.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[SmashFighter] Build Frost Peak stopped: " + e.Message + "\n" + e.StackTrace);
            EditorUtility.DisplayDialog("Frost Peak", "Stopped: " + e.Message, "OK");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // ---------------- stage ----------------
    static GameObject BuildStage()
    {
        var root = new GameObject("Stage_FrostPeak");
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

        // 1. Sàn đặc hai bên hẻm vực và bậc thành băng
        foreach (Solid s in Solids)
        {
            float w = s.x1 - s.x0, h = s.top - s.bottom;
            Vector3 center = new Vector3((s.x0 + s.x1) * 0.5f, (s.top + s.bottom) * 0.5f, 0f);
            ColliderBox(collision, s.name, center, new Vector3(w, h, Depth), ground);

            Transform art = Child(islands, "Art_" + s.name);
            if (s.look == "ice") IceFortressArt(art, s); else SnowCliffArt(art, s);
            if (s.roots) IceRoots(art, s);
        }

        // 2. Các bục băng nhảy xuyên một chiều
        foreach (Plat p in Plats)
        {
            float w = p.x1 - p.x0;
            Vector3 center = new Vector3((p.x0 + p.x1) * 0.5f, p.top - 0.15f, 0f);
            ColliderBox(collision, p.name, center, new Vector3(w, 0.3f, 2f), platform);

            Transform art = Child(islands, "Art_" + p.name);
            for (float x = p.x0 + 0.5f; x < p.x1; x += 1f)
                for (float z = -0.5f; z <= 0.5f; z += 1f)
                    PlaceKenney("block-snow-low", art, new Vector3(x, 0f, z), p.top - 0.5f, Vector3.one, false);
            Box(art, "IceShardBottom", new Vector3((p.x0 + p.x1) * 0.5f, p.top - 0.68f, 0f), new Vector3(w - 0.5f, 0.4f, 1.5f), iceDark);
        }

        // 3. Cầu băng trôi ngang ở hẻm vực trung tâm (nối bờ trái x=-6.5 và bờ phải x=6.5)
        CreateCenterIceBridge(hazards, platform);

        // 4. Bệ nhún băng (Ice Geyser) ở mép bờ trái để hất tung nhân vật lên tầng trên
        CreateIceGeyser(hazards, new Vector3(-8.5f, -0.5f, 0f));

        // 5. Điểm xuất hiện
        var spawnList = new List<Transform>();
        for (int i = 0; i < Spawns.Length; i++)
        {
            var sp = new GameObject("Spawn_P" + (i + 1)).transform;
            sp.SetParent(spawns, false);
            sp.position = new Vector3(Spawns[i].x, Spawns[i].y, 0f);
            spawnList.Add(sp);
        }
        stage.spawnPoints = spawnList.ToArray();
        stage.blastZone = new Rect(-38f, -22f, 76f, 46f);
        stage.cameraBounds = new Rect(-21f, -8f, 42f, 18f);

        // Bật vật lý băng trơn trượt cho toàn bộ map
        stage.groundAccelMultiplier = IceAccelMultiplier;
        stage.groundFrictionMultiplier = IceFrictionMultiplier;

        Decorate(deco);
        BuildBackground(background);
        return root;
    }

    static void CreateCenterIceBridge(Transform parent, int platformLayer)
    {
        var bridge = new GameObject("CenterIceBridge");
        bridge.transform.SetParent(parent, false);
        Vector3 startPos = new Vector3(-4.2f, -0.35f, 0f);
        bridge.transform.position = startPos;
        bridge.layer = platformLayer;

        var box = bridge.AddComponent<BoxCollider>();
        box.size = new Vector3(4f, 0.3f, 2f);

        var mover = bridge.AddComponent<MovingPlatform>();
        mover.pointA = Vector3.zero;
        mover.pointB = new Vector3(8.4f, 0.7f, 0f); // trượt ngang qua hẻm vực và hơi dốc nhẹ về phía bờ phải
        mover.speed = 3.2f;
        mover.waitTime = 0.6f;

        for (float x = -1.5f; x <= 1.5f; x += 1f)
            for (float z = -0.5f; z <= 0.5f; z += 1f)
                PlaceKenney("block-moving-blue", bridge.transform, startPos + new Vector3(x, 0f, z), startPos.y + 0.15f, Vector3.one, true);
    }

    static void CreateIceGeyser(Transform parent, Vector3 groundPos)
    {
        var geyser = new GameObject("IceGeyser_Left");
        geyser.transform.SetParent(parent, false);
        geyser.transform.position = groundPos;

        var pad = geyser.AddComponent<BouncePad>();
        pad.launchSpeed = 24f;
        pad.size = new Vector3(1.8f, 0.5f, 2.0f);
        int fighterLayer = LayerMask.NameToLayer("Fighter");
        pad.fighterMask = fighterLayer >= 0 ? (1 << fighterLayer) : ~0;

        PlaceKenney("spring", geyser.transform, new Vector3(groundPos.x, 0f, 0f), groundPos.y, new Vector3(1.4f, 1.2f, 1.4f), false);
    }

    static void SnowCliffArt(Transform art, Solid s)
    {
        float x = s.x0;
        while (x < s.x1 - 0.01f)
        {
            if (s.x1 - x >= 2f)
            {
                for (float z = -1f; z <= 1f; z += 2f)
                    PlaceKenney("block-snow-large", art, new Vector3(x + 1f, 0f, z), s.top - 1f, Vector3.one, false);
                x += 2f;
            }
            else
            {
                for (float z = -1.5f; z <= 1.5f; z += 1f)
                    PlaceKenney("block-snow", art, new Vector3(x + 0.5f, 0f, z), s.top - 1f, Vector3.one, false);
                x += 1f;
            }
        }
        // Lớp mặt băng xanh bóng phủ toàn bộ mặt trên
        float w = s.x1 - s.x0;
        float cx = (s.x0 + s.x1) * 0.5f;
        Box(art, "IceSurface", new Vector3(cx, s.top - 0.03f, 0f), new Vector3(w - 0.06f, 0.08f, Depth - 0.06f), iceBlock);

        IceCliff(art, s.x0, s.x1, s.top - 1f, s.bottom, 0f);
    }

    static void IceCliff(Transform art, float x0, float x1, float top, float bottom, float zCenter)
    {
        int row = 0;
        for (float y = top; y > bottom + 0.01f; y -= 1f, row++)
        {
            float h = Mathf.Min(1f, y - bottom);
            Material m = row == 0 ? permafrost : permafrostDark;
            for (float x = x0; x < x1 - 0.01f; x += 2f)
            {
                float w = Mathf.Min(2f, x1 - x);
                float inset = (float)rnd.NextDouble() * 0.18f;
                float depth = Depth - 0.15f - (float)rnd.NextDouble() * 0.35f;
                Box(art, "GlacierWall", new Vector3(x + w * 0.5f, y - h * 0.5f, zCenter - (float)rnd.NextDouble() * 0.1f),
                    new Vector3(w - inset, h, depth), m);
            }
        }
    }

    // Thành băng cao bên phải: khối băng lớn + trụ góc + tinh thể băng trên đỉnh
    static void IceFortressArt(Transform art, Solid s)
    {
        float w = s.x1 - s.x0, h = s.top - s.bottom, cx = (s.x0 + s.x1) * 0.5f;
        Box(art, "IceWall", new Vector3(cx, s.bottom + h * 0.5f, 0f), new Vector3(w - 0.25f, h, Depth - 0.25f), iceBlock);
        foreach (float px in new[] { s.x0 + 0.25f, s.x1 - 0.25f })
            foreach (float pz in new[] { -1.75f, 1.75f })
                Box(art, "IcePillar", new Vector3(px, s.bottom + h * 0.5f, pz), new Vector3(0.55f, h + 0.15f, 0.55f), iceDark);
        Box(art, "IceCornice", new Vector3(cx, s.top - 0.12f, 0f), new Vector3(w + 0.1f, 0.25f, Depth + 0.1f), iceDark);
        PlaceKenney("jewel", art, new Vector3(cx, 0f, 1.45f), s.top, Vector3.one * 1.6f, false);
        PlaceKenney("flag", art, new Vector3(s.x1 - 0.7f, 0f, 1.45f), s.top, Vector3.one * 1.5f, false);
    }

    // Nhũ băng nhọn bên dưới vách núi
    static void IceRoots(Transform art, Solid s)
    {
        float w = s.x1 - s.x0;
        float cx = (s.x0 + s.x1) * 0.5f;
        float y = s.bottom;
        float[] widths = { 0.85f, 0.60f, 0.36f, 0.16f };
        float[] heights = { 1.3f, 1.6f, 1.6f, 1.4f };
        for (int i = 0; i < widths.Length; i++)
        {
            float off = ((float)rnd.NextDouble() - 0.5f) * w * 0.12f;
            float d = (Depth - 0.4f) * Mathf.Max(widths[i], 0.32f);
            Box(art, "Icicle" + i, new Vector3(cx + off, y - heights[i] * 0.5f, 0.2f),
                new Vector3(w * widths[i], heights[i], d), i == 0 ? permafrostDark : glacierRock);
            if (i < 2)
                Box(art, "IcicleSpur" + i, new Vector3(cx - off * 2f + w * 0.15f, y - heights[i] * 0.6f, 0.4f),
                    new Vector3(w * widths[i] * 0.55f, heights[i] * 1.25f, d * 0.8f), iceDark);
            y -= heights[i];
        }
    }

    static void Decorate(Transform deco)
    {
        // Bờ băng trái
        Prop(deco, "tree-pine-snow", -19.2f, -0.5f, 1.3f, 1.7f);
        Prop(deco, "tree-pine-snow-small", -17.3f, -0.5f, 1.5f, 1.3f);
        Prop(deco, "fence-broken", -15.5f, -0.5f, 1.7f, 1.1f);
        Prop(deco, "sign", -10.8f, -0.5f, 1.4f, 1.4f);
        Prop(deco, "jewel", -7.2f, -0.5f, 1.5f, 1.2f);
        Prop(deco, "chest", -15.5f, 3.2f, 0.4f, 1.2f); // trên bục cao bên trái

        // Bờ băng phải
        Prop(deco, "jewel", 7.3f, 1.0f, 1.5f, 1.2f);
        Prop(deco, "stones", 9.0f, 1.0f, 1.5f, 1.3f);
        Prop(deco, "crate", 12.6f, 1.0f, 1.4f, 1.2f);
        Prop(deco, "barrel", 13.4f, 1.0f, 1.2f, 1.2f);
        Prop(deco, "tree-snow", 19.8f, 1.0f, 1.3f, 1.5f);
        Prop(deco, "tree-pine-snow-small", 15.6f, 3.8f, 1.4f, 1.2f); // trên đỉnh thành băng
    }

    static void BuildBackground(Transform bg)
    {
        // --- Cổng vòm băng khổng lồ bắc ngang hẻm vực ở hậu cảnh (z = 16) ---
        Transform arch = Child(bg, "GiantIceArch");
        Box(arch, "ArchPillar_L", new Vector3(-9.5f, 2f, 16f), new Vector3(3.2f, 15f, 3.2f), mountainFar);
        Box(arch, "ArchPillar_R", new Vector3(9.5f, 2f, 16f), new Vector3(3.2f, 15f, 3.2f), mountainFar);
        var beamL = GameObject.CreatePrimitive(PrimitiveType.Cube);
        beamL.name = "ArchSpan_L";
        Object.DestroyImmediate(beamL.GetComponent<Collider>());
        beamL.transform.SetParent(arch, false);
        beamL.transform.position = new Vector3(-4.8f, 9.2f, 16f);
        beamL.transform.rotation = Quaternion.Euler(0f, 0f, 16f);
        beamL.transform.localScale = new Vector3(11f, 2.4f, 3.0f);
        beamL.GetComponent<Renderer>().sharedMaterial = mountainFar;

        var beamR = GameObject.CreatePrimitive(PrimitiveType.Cube);
        beamR.name = "ArchSpan_R";
        Object.DestroyImmediate(beamR.GetComponent<Collider>());
        beamR.transform.SetParent(arch, false);
        beamR.transform.position = new Vector3(4.8f, 9.2f, 16f);
        beamR.transform.rotation = Quaternion.Euler(0f, 0f, -16f);
        beamR.transform.localScale = new Vector3(11f, 2.4f, 3.0f);
        beamR.GetComponent<Renderer>().sharedMaterial = mountainFar;

        // --- Các khối tinh thể băng khổng lồ nghiêng ở hai bên hẻm vực ---
        float[,] crystals =
        {
            { -24f, 26f, 18f, 4.5f,  14f },
            { -18f, 32f, 22f, 5.5f,  -8f },
            {  18f, 30f, 21f, 5.2f,  10f },
            {  25f, 25f, 17f, 4.2f, -15f },
            {   0f, 44f, 26f, 7.0f,   4f },
        };
        for (int i = 0; i < crystals.GetLength(0); i++)
        {
            var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shard.name = "GiantCrystal_" + i;
            Object.DestroyImmediate(shard.GetComponent<Collider>());
            shard.transform.SetParent(bg, false);
            shard.transform.position = new Vector3(crystals[i, 0], 1f, crystals[i, 1]);
            shard.transform.rotation = Quaternion.Euler(0f, 25f, crystals[i, 4]);
            shard.transform.localScale = new Vector3(crystals[i, 3], crystals[i, 2], crystals[i, 3]);
            shard.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? mountainFar : iceDark;
        }

        // --- Dải Cực Quang (Aurora Borealis) phát sáng trên bầu trời đêm ---
        for (int i = 0; i < 7; i++)
        {
            var ribbon = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ribbon.name = "AuroraRibbon_" + i;
            Object.DestroyImmediate(ribbon.GetComponent<Collider>());
            ribbon.transform.SetParent(bg, false);
            float x = -36f + i * 12f;
            float y = 16f + Mathf.Sin(i * 0.9f) * 2.5f;
            ribbon.transform.position = new Vector3(x, y, 55f + (i % 2) * 8f);
            ribbon.transform.rotation = Quaternion.Euler(12f, 0f, Mathf.Cos(i * 0.8f) * 14f);
            ribbon.transform.localScale = new Vector3(16f, 4.5f, 0.4f);
            ribbon.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? auroraGreen : auroraCyan;
        }

        // --- Các vì sao pha lê lấp lánh trên cao ---
        for (int i = 0; i < 8; i++)
        {
            float sx = -32f + i * 9.5f;
            float sy = 12f + (i % 3) * 3.5f;
            PlaceKenney("star", bg, new Vector3(sx, 0f, 48f), sy, Vector3.one * 2.2f, false);
        }

        // --- Biển sương lạnh dưới đáy hẻm vực ---
        for (int i = 0; i < 22; i++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            c.name = "AbyssMist";
            Object.DestroyImmediate(c.GetComponent<Collider>());
            c.transform.SetParent(bg, false);
            float x = -70f + i * 7f + (float)rnd.NextDouble() * 4f;
            float z = 4f + (float)rnd.NextDouble() * 40f;
            c.transform.position = new Vector3(x, -17.5f + (float)rnd.NextDouble() * 3f, z);
            c.transform.localScale = new Vector3(15f + (float)rnd.NextDouble() * 10f, 3.5f + (float)rnd.NextDouble() * 2f, 9f + (float)rnd.NextDouble() * 6f);
            c.GetComponent<Renderer>().sharedMaterial = mistCloud;
        }
    }

    // ---------------- scene extras ----------------
    static void SetupSceneExtras()
    {
        // Bầu trời hoàng hôn vùng cực (Arctic Twilight) khác biệt hẳn nền trời sáng của Sky Ruins
        string skyPath = MatDir + "/M_SkyboxFrostPeak.mat";
        var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (sky == null && skyShader != null)
        {
            sky = new Material(skyShader);
            AssetDatabase.CreateAsset(sky, skyPath);
        }
        if (sky != null)
        {
            if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(0.14f, 0.24f, 0.48f));
            if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(0.45f, 0.72f, 0.88f));
            if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 0.45f);
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.15f);
            if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.02f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.28f, 0.48f, 0.72f);
        RenderSettings.fogStartDistance = 28f;
        RenderSettings.fogEndDistance = 125f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.45f, 0.68f, 0.95f);
        RenderSettings.ambientEquatorColor = new Color(0.55f, 0.72f, 0.88f);
        RenderSettings.ambientGroundColor = new Color(0.25f, 0.36f, 0.52f);

        foreach (var l in Object.FindObjectsByType<Light>())
        {
            if (l.type != LightType.Directional) continue;
            l.transform.rotation = Quaternion.Euler(38f, -25f, 0f);
            l.color = new Color(0.80f, 0.93f, 1.0f);
            l.intensity = 1.4f;
            l.shadows = LightShadows.Soft;
            RenderSettings.sun = l;
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 3.8f, -24f);
            cam.transform.rotation = Quaternion.Euler(7f, 0f, 0f);
            cam.fieldOfView = 35f;
            cam.farClipPlane = 300f;
            cam.clearFlags = CameraClearFlags.Skybox;
            if (cam.GetComponent<FightCamera>() == null) cam.gameObject.AddComponent<FightCamera>();
        }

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
        data.stageName = "Frost Peak";
        data.description = "Twin glacial cliffs split by a chasm, a sliding center ice bridge, and an ice geyser on the left.";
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
        permafrost = Mat("M_Permafrost", new Color(0.46f, 0.65f, 0.82f), 0.30f);
        permafrostDark = Mat("M_PermafrostDark", new Color(0.28f, 0.45f, 0.64f), 0.30f);
        glacierRock = Mat("M_GlacierRock", new Color(0.20f, 0.34f, 0.52f), 0.35f);
        iceBlock = Mat("M_IceBlock", new Color(0.62f, 0.90f, 1.00f), 0.90f);
        iceDark = Mat("M_IceDark", new Color(0.36f, 0.72f, 0.94f), 0.80f);
        mountainFar = Mat("M_MountainFar", new Color(0.42f, 0.62f, 0.84f), 0.20f);
        mistCloud = Mat("M_SnowCloud", new Color(0.75f, 0.88f, 0.98f), 0.00f);
        auroraGreen = EmissiveMat("M_AuroraGreen", new Color(0.25f, 0.95f, 0.68f), 1.4f);
        auroraCyan = EmissiveMat("M_AuroraCyan", new Color(0.30f, 0.78f, 1.00f), 1.4f);
    }

    static Material Mat(string name, Color color, float smoothness)
    {
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color); else m.color = color;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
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

    static Material EmissiveMat(string name, Color color, float emissionIntensity)
    {
        var m = Mat(name, color, 0.1f);
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * emissionIntensity);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void MeasureKenney()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + "/block-snow.fbx");
        if (asset == null) throw new System.Exception("Kenney block-snow.fbx not found in " + Kenney);
        var g = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        Bounds b = Bounds(g);
        Object.DestroyImmediate(g);
        kenneyScale = b.size.y > 0.0001f ? 1f / b.size.y : 1f;
        if (Mathf.Abs(kenneyScale - 1f) < 0.02f) kenneyScale = 1f;
    }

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
        g.GetComponent<MeshRenderer>().enabled = false;
    }

    static void Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        Object.DestroyImmediate(g.GetComponent<Collider>());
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