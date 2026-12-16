using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds a compact volcanic arena with basalt ledges, a moving lift, a bounce pad and a lava pit.
public static class VolcanoBuilder
{
    const string Root = "Assets/_Game";
    const string Kenney = "Assets/ThirdParty/Kenney_PlatformerKit";
    const string ScenePath = Root + "/Scenes/Volcano.unity";
    const string PrefabPath = Root + "/Prefabs/Stages/Stage_Volcano.prefab";
    const string DataPath = Root + "/Data/Stages/Volcano_Data.asset";
    const string MaterialDir = Root + "/Art/Materials";
    const string GeneratedDir = Root + "/Art/Generated";
    const string LavaTexturePath = GeneratedDir + "/T_Volcano_LavaFlow.png";
    const string RosterPath = Root + "/Menu/Data/MenuRoster.asset";
    static float kenneyScale = 1f;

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
            MeasureKenney();
            Texture2D lavaTexture = BuildLavaTexture();
            Material basalt = MakeMaterial("M_VolcanoBasalt", new Color(0.12f, 0.10f, 0.14f), Color.black);
            Material hotRock = MakeMaterial("M_VolcanoHotRock", new Color(0.25f, 0.12f, 0.12f), new Color(0.32f, 0.035f, 0.008f));
            Material ash = MakeMaterial("M_VolcanoAsh", new Color(0.22f, 0.19f, 0.20f), Color.black);
            Material lava = MakeMaterial("M_VolcanoLava", Color.white, new Color(1.4f, 0.48f, 0.09f));
            ConfigureLavaMaterial(lava, lavaTexture);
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

            // Reuse the project's Kenney models as dark basalt caps and volcanic debris.
            for (float x = -10f; x < 10f; x += 2f)
                for (float z = -1f; z <= 1f; z += 2f)
                    PlaceModel("block-grass-large", arena, x + 1f, -1f, z, 1f, 0f, basalt);
            for (float x = -22f; x < -13f; x += 2f)
                PlaceModel("block-grass-large", arena, x + 1f, 0f, 1f, 1f, 0f, hotRock);
            for (float x = 13f; x < 22f; x += 2f)
                PlaceModel("block-grass-large", arena, x + 1f, -0.5f, 1f, 1f, 0f, hotRock);
            DecorateWithKenney(arena, basalt, hotRock, ember);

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

            // Build a true volcanic cone, layered crater, flowing lava channels and a lava basin.
            CreateVolcanoBackdrop(stageRoot.transform, basalt, hotRock, ash, lava);
            CreateLavaSurface(arena, "Lava_Basin", new Vector3(0f, -9.8f, 1.3f), 48f, 6f, lava, new Vector2(0.05f, 0f));
            CreatePointLight(stageRoot.transform, "Crater_Glow_Light", new Vector3(0f, 8.2f, 12f), new Color(1f, 0.20f, 0.035f), 5.5f, 30f);
            CreatePointLight(arena, "Lava_Basin_Light", new Vector3(0f, -8.6f, -0.3f), new Color(1f, 0.12f, 0.015f), 3.2f, 24f);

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
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.30f, 0.18f, 0.18f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.12f, 0.09f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.055f, 0.06f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.13f, 0.035f, 0.035f);
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 115f;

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
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        if (material.HasProperty("_EmissionColor"))
        {
            material.SetColor("_EmissionColor", emission);
            if (emission.maxColorComponent > 0f) material.EnableKeyword("_EMISSION");
        }
        EditorUtility.SetDirty(material);
        return material;
    }

    static Texture2D BuildLavaTexture()
    {
        EnsureFolder(GeneratedDir);
        const int resolution = 512;
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, false);
        texture.name = "T_Volcano_LavaFlow";
        var pixels = new Color32[resolution * resolution];
        Color crust = new Color(0.055f, 0.012f, 0.012f);
        Color red = new Color(0.55f, 0.035f, 0.008f);
        Color orange = new Color(1f, 0.19f, 0.012f);
        Color yellow = new Color(1f, 0.58f, 0.07f);

        for (int y = 0; y < resolution; y++)
        {
            float v = y / (float)resolution;
            float angle = v * Mathf.PI * 2f;
            float center = 0.5f + 0.16f * Mathf.Sin(angle) + 0.055f * Mathf.Sin(angle * 3f + 0.8f);
            float branch = 0.22f + 0.045f * Mathf.Sin(angle * 2f + 1.1f);
            for (int x = 0; x < resolution; x++)
            {
                float u = x / (float)resolution;
                float dx = Mathf.Abs(u - center);
                dx = Mathf.Min(dx, 1f - dx);
                float branchDx = Mathf.Abs(u - branch);
                branchDx = Mathf.Min(branchDx, 1f - branchDx);
                float loopX = u * Mathf.PI * 2f;
                float loopY = v * Mathf.PI * 2f;
                float noise = 0.5f * Mathf.PerlinNoise(5f + Mathf.Cos(loopX) * 2.8f, 9f + Mathf.Cos(loopY) * 2.8f)
                            + 0.5f * Mathf.PerlinNoise(3f + Mathf.Sin(loopX) * 3.6f, 13f + Mathf.Sin(loopY) * 3.6f);
                float width = 0.022f + noise * 0.012f;
                float vein = 1f - SmoothRange(width * 0.48f, width * 1.5f, dx);
                float branchVein = 0.78f * (1f - SmoothRange(0.012f, 0.035f, branchDx)) * SmoothRange(-0.6f, 0.45f, Mathf.Sin(angle * 1.5f + 0.4f));
                float flow = Mathf.Max(vein, branchVein);
                float crustNoise = Mathf.Clamp01(noise);
                Color c = Color.Lerp(crust * (0.55f + crustNoise * 0.7f), red, flow * 0.82f);
                c = Color.Lerp(c, orange, SmoothRange(0.55f, 0.92f, flow) * (0.72f + 0.28f * noise));
                c = Color.Lerp(c, yellow, SmoothRange(0.90f, 1f, flow) * 0.58f);
                pixels[y * resolution + x] = c;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        File.WriteAllBytes(LavaTexturePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(LavaTexturePath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(LavaTexturePath) as TextureImporter;
        if (importer)
        {
            importer.textureType = TextureImporterType.Default;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = resolution;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(LavaTexturePath);
    }

    static void ConfigureLavaMaterial(Material material, Texture2D texture)
    {
        if (!material || !texture) return;
        if (material.HasProperty("_BaseMap"))
        {
            material.SetTexture("_BaseMap", texture);
            material.SetTextureScale("_BaseMap", Vector2.one);
        }
        if (material.HasProperty("_EmissionMap"))
        {
            material.SetTexture("_EmissionMap", texture);
            material.SetTextureScale("_EmissionMap", Vector2.one);
            material.EnableKeyword("_EMISSION");
        }
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(material);
    }

    static float SmoothRange(float min, float max, float value)
    {
        float t = Mathf.Clamp01((value - min) / Mathf.Max(max - min, 0.0001f));
        return t * t * (3f - 2f * t);
    }

    static void CreateVolcanoBackdrop(Transform parent, Material basalt, Material hotRock, Material ash, Material lava)
    {
        Mesh mesh = SaveGeneratedMesh("SM_Volcano_CraterCone.asset", BuildVolcanoMesh());
        var mountain = new GameObject("Volcano_Crater_Mountain");
        mountain.transform.SetParent(parent, false);
        mountain.transform.localPosition = new Vector3(0f, 0f, 22f);
        mountain.AddComponent<MeshFilter>().sharedMesh = mesh;
        mountain.AddComponent<MeshRenderer>().sharedMaterials = new[] { basalt, hotRock, ash };

        // The crater floor and three branching rivers sit just in front of the cone surface.
        CreateLavaSurface(parent, "Crater_Lava", new Vector3(0f, 7.42f, 20.65f), 4.6f, 2.2f, lava, new Vector2(0.025f, -0.08f));
        CreateLavaRibbon(parent, "Lava_Flow_Left", new[]
        {
            new Vector2(-1.7f, 8.1f), new Vector2(-4.2f, 6.8f), new Vector2(-5.5f, 4.3f),
            new Vector2(-5.2f, 1.5f), new Vector2(-8.4f, -1.8f), new Vector2(-11.4f, -5.5f), new Vector2(-15f, -11.2f)
        }, 1.65f, lava, new Vector2(0f, -0.12f));
        CreateLavaRibbon(parent, "Lava_Flow_Center", new[]
        {
            new Vector2(-0.4f, 8.0f), new Vector2(0.9f, 6f), new Vector2(1.5f, 3.5f),
            new Vector2(-0.2f, 0.2f), new Vector2(2.2f, -3.4f), new Vector2(1.1f, -7.2f), new Vector2(0.4f, -11.2f)
        }, 1.35f, lava, new Vector2(0f, -0.15f));
        CreateLavaRibbon(parent, "Lava_Flow_Right", new[]
        {
            new Vector2(1.7f, 8.1f), new Vector2(4.5f, 6.5f), new Vector2(5.1f, 4.1f),
            new Vector2(7.8f, 1.5f), new Vector2(7.2f, -1.8f), new Vector2(11.7f, -5.5f), new Vector2(16.5f, -11.2f)
        }, 1.8f, lava, new Vector2(0f, -0.11f));
        CreateLavaSurface(parent, "Lava_Basin", new Vector3(0f, -9.8f, 1.3f), 48f, 6f, lava, new Vector2(0.05f, 0f));

        // Jagged rim rocks silhouette the open crater.
        PlaceModel("rocks", parent, -7.8f, 8.8f, 18.3f, 2.6f, -18f, hotRock);
        PlaceModel("rocks", parent, 7.5f, 8.7f, 18.4f, 2.8f, 16f, basalt);
    }

    static Mesh BuildVolcanoMesh()
    {
        const int segments = 32;
        float[] heights = { -11.5f, -6f, -0.5f, 5.4f, 10f, 9.7f, 7.1f };
        float[] radii = { 29f, 24f, 18.5f, 13.5f, 9f, 5.2f, 2.5f };
        int[] bandMaterial = { 0, 0, 1, 1, 2, 0 };
        var vertices = new Vector3[heights.Length * segments];
        for (int ring = 0; ring < heights.Length; ring++)
        {
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                float rough = 1f + 0.085f * Mathf.Sin(angle * 3f + ring * 0.7f) + 0.04f * Mathf.Sin(angle * 7f - ring * 1.3f);
                float radius = radii[ring] * rough;
                float y = heights[ring] + 0.34f * Mathf.Sin(angle * 5f + ring * 1.7f);
                vertices[ring * segments + i] = new Vector3(Mathf.Cos(angle) * radius, y,
                    Mathf.Sin(angle) * radius * 0.48f);
            }
        }

        var triangles = new[] { new List<int>(), new List<int>(), new List<int>() };
        for (int ring = 0; ring < heights.Length - 1; ring++)
        {
            List<int> band = triangles[bandMaterial[ring]];
            bool craterInterior = radii[ring + 1] < radii[ring];
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int lower = ring * segments + i;
                int lowerNext = ring * segments + next;
                int upper = (ring + 1) * segments + i;
                int upperNext = (ring + 1) * segments + next;
                if (!craterInterior)
                {
                    band.Add(lower); band.Add(upper); band.Add(lowerNext);
                    band.Add(lowerNext); band.Add(upper); band.Add(upperNext);
                }
                else
                {
                    band.Add(lower); band.Add(lowerNext); band.Add(upper);
                    band.Add(lowerNext); band.Add(upperNext); band.Add(upper);
                }
            }
        }

        var mesh = new Mesh { name = "SM_Volcano_CraterCone" };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = vertices;
        mesh.subMeshCount = triangles.Length;
        for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i, false);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static void CreateLavaSurface(Transform parent, string name, Vector3 center, float width, float depth, Material material, Vector2 speed)
    {
        var vertices = new[]
        {
            new Vector3(-width * 0.5f, 0f, -depth * 0.5f), new Vector3(-width * 0.5f, 0f, depth * 0.5f),
            new Vector3(width * 0.5f, 0f, -depth * 0.5f), new Vector3(width * 0.5f, 0f, depth * 0.5f)
        };
        var mesh = new Mesh { name = name + "_Mesh" };
        mesh.vertices = vertices;
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, depth / 2f), new Vector2(width / 6f, 0f), new Vector2(width / 6f, depth / 2f) };
        mesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
        mesh.RecalculateNormals();
        mesh = SaveGeneratedMesh(name + "_Mesh.asset", mesh);
        var surface = new GameObject(name);
        surface.transform.SetParent(parent, false);
        surface.transform.localPosition = center;
        surface.AddComponent<MeshFilter>().sharedMesh = mesh;
        surface.AddComponent<MeshRenderer>().sharedMaterial = material;
        surface.AddComponent<LavaFlow>().scrollSpeed = speed;
    }

    static void CreateLavaRibbon(Transform parent, string name, Vector2[] path, float width, Material material, Vector2 speed)
    {
        int count = path.Length;
        var vertices = new Vector3[count * 2];
        var uv = new Vector2[count * 2];
        float distance = 0f;
        for (int i = 0; i < count; i++)
        {
            Vector2 tangent = i == 0 ? (path[1] - path[0]).normalized
                : i == count - 1 ? (path[i] - path[i - 1]).normalized
                : (path[i + 1] - path[i - 1]).normalized;
            Vector2 normal = new Vector2(-tangent.y, tangent.x);
            float taper = i == 0 || i == count - 1 ? 0.72f : 1f;
            float halfWidth = width * taper * 0.5f;
            float z = VolcanoFrontZ(path[i].y) - 0.18f;
            vertices[i * 2] = new Vector3(path[i].x - normal.x * halfWidth, path[i].y - normal.y * halfWidth, z);
            vertices[i * 2 + 1] = new Vector3(path[i].x + normal.x * halfWidth, path[i].y + normal.y * halfWidth, z);
            if (i > 0) distance += Vector2.Distance(path[i - 1], path[i]);
            uv[i * 2] = new Vector2(0f, distance / 4f);
            uv[i * 2 + 1] = new Vector2(1f, distance / 4f);
        }
        var indices = new int[(count - 1) * 6];
        for (int i = 0; i < count - 1; i++)
        {
            int k = i * 6, a = i * 2;
            indices[k] = a; indices[k + 1] = a + 1; indices[k + 2] = a + 2;
            indices[k + 3] = a + 1; indices[k + 4] = a + 3; indices[k + 5] = a + 2;
        }
        var mesh = new Mesh { name = name + "_Mesh" };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = indices;
        mesh.normals = Enumerable.Repeat(Vector3.back, vertices.Length).ToArray();
        mesh.RecalculateBounds();
        mesh = SaveGeneratedMesh(name + "_Mesh.asset", mesh);
        var flow = new GameObject(name);
        flow.transform.SetParent(parent, false);
        flow.AddComponent<MeshFilter>().sharedMesh = mesh;
        flow.AddComponent<MeshRenderer>().sharedMaterial = material;
        flow.AddComponent<LavaFlow>().scrollSpeed = speed;
    }

    static float VolcanoFrontZ(float y)
    {
        const float centerZ = 22f;
        if (y >= 7.1f)
        {
            float craterRadius = Mathf.Lerp(2.5f, 5.2f, Mathf.InverseLerp(7.1f, 9.7f, y));
            return centerZ - craterRadius * 0.48f - 0.25f;
        }
        float[] heights = { -11.5f, -6f, -0.5f, 5.4f, 10f };
        float[] radii = { 29f, 24f, 18.5f, 13.5f, 9f };
        for (int i = 0; i < heights.Length - 1; i++)
        {
            if (y > heights[i + 1]) continue;
            float t = Mathf.InverseLerp(heights[i], heights[i + 1], y);
            float radius = Mathf.Lerp(radii[i], radii[i + 1], t);
            return centerZ - radius * 0.48f - 0.25f;
        }
        return centerZ - 4f;
    }

    static Mesh SaveGeneratedMesh(string fileName, Mesh mesh)
    {
        EnsureFolder(GeneratedDir);
        string path = GeneratedDir + "/" + fileName;
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing)
        {
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static void CreatePointLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
    }

    static void MeasureKenney()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + "/block-grass.fbx");
        if (!asset) throw new System.Exception("Kenney block-grass.fbx not found at " + Kenney);
        var instance = PrefabUtility.InstantiatePrefab(asset) as GameObject;
        Bounds bounds = ModelBounds(instance);
        Object.DestroyImmediate(instance);
        kenneyScale = bounds.size.y > 0.0001f ? 1f / bounds.size.y : 1f;
        if (Mathf.Abs(kenneyScale - 1f) < 0.02f) kenneyScale = 1f;
    }

    static void DecorateWithKenney(Transform parent, Material basalt, Material hotRock, Material ember)
    {
        // Jagged rock clusters stay behind the fighters and frame the lava basin.
        PlaceModel("rocks", parent, -18f, -2f, 2.4f, 2.8f, -12f, hotRock);
        PlaceModel("rocks", parent, -9f, -1.2f, 2.1f, 1.7f, 16f, basalt);
        PlaceModel("rocks", parent, 9f, -1.4f, 2.1f, 1.8f, -18f, hotRock);
        PlaceModel("rocks", parent, 18f, -2.5f, 2.4f, 2.8f, 14f, basalt);
        PlaceModel("rocks", parent, -21f, -1.9f, -1.8f, 1.5f, 25f, hotRock);
        PlaceModel("rocks", parent, 21f, -2.1f, -1.8f, 1.7f, -22f, basalt);
        PlaceModel("rocks", parent, -4.5f, -6.85f, 1.7f, 0.85f, 8f, hotRock);
        PlaceModel("rocks", parent, 4.1f, -6.85f, 1.6f, 0.95f, -12f, basalt);
        PlaceModel("stones", parent, -1.5f, -6.85f, 1.4f, 1.4f, 0f, hotRock);
        PlaceModel("stones", parent, 2f, -6.85f, 1.4f, 1.2f, 25f, basalt);

        // Pebble piles along the safe edges add scale and break up the flat block silhouettes.
        float[] pebbleX = { -9.2f, -7.4f, -5.8f, -3.2f, 3.1f, 5.6f, 7.5f, 9.1f,
                            -21f, -18.8f, -15.7f, 15.6f, 18.3f, 21f };
        for (int i = 0; i < pebbleX.Length; i++)
        {
            bool side = Mathf.Abs(pebbleX[i]) > 12f;
            float groundY = pebbleX[i] < -12f ? 1f : pebbleX[i] > 12f ? 0.5f : 0f;
            PlaceModel("stones", parent, pebbleX[i], groundY, i % 2 == 0 ? -1.8f : 1.8f,
                0.34f + (i % 3) * 0.08f, (i * 37) % 360, side ? hotRock : basalt);
        }

        // Scorched pine silhouettes and ember-colored spike props make the stage read as volcanic.
        PlaceModel("tree-pine", parent, -20.5f, 1f, 3f, 1.9f, -8f, basalt);
        PlaceModel("tree-pine-small", parent, -14f, 1f, 2.6f, 1.5f, 12f, hotRock);
        PlaceModel("tree-pine", parent, 20.5f, 0.5f, 3f, 2f, 9f, hotRock);
        PlaceModel("tree-pine-small", parent, 14f, 0.5f, 2.6f, 1.4f, -15f, basalt);
        PlaceModel("spike-block", parent, -6.7f, 0f, -1.45f, 0.75f, 0f, ember);
        PlaceModel("spike-block", parent, 7.4f, 0f, -1.45f, 0.65f, 0f, ember);
    }

    static GameObject PlaceModel(string model, Transform parent, float x, float bottomY, float z, float size, float yaw, Material overrideMaterial)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Kenney + "/" + model + ".fbx");
        if (!asset)
        {
            Debug.LogWarning("[SmashFighter] Missing Kenney model " + model + ".fbx");
            return null;
        }
        var go = PrefabUtility.InstantiatePrefab(asset) as GameObject;
        go.transform.SetParent(parent, true);
        go.transform.localScale = Vector3.one * (size * kenneyScale);
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.position = Vector3.zero;
        Bounds bounds = ModelBounds(go);
        go.transform.position = new Vector3(x - bounds.center.x, bottomY - bounds.min.y, z - bounds.center.z);
        foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = overrideMaterial;
            renderer.sharedMaterials = materials;
        }
        foreach (var collider in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
        return go;
    }

    static Bounds ModelBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return bounds;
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
