using UnityEditor;
using UnityEngine;

public static class WeaponSetup
{
    const string DataFolder = "Assets/_Game/Data/Weapons";
    const string PrefabFolder = "Assets/_Game/Prefabs/Weapons";
    const string MatFolder = "Assets/_Game/Art/Materials/Weapons";

    [MenuItem("SmashFighter/Setup Weapons")]
    public static void BuildAll()
    {
        EnsureFolder("Assets/_Game", "Data");
        EnsureFolder("Assets/_Game/Data", "Weapons");
        EnsureFolder("Assets/_Game", "Prefabs");
        EnsureFolder("Assets/_Game/Prefabs", "Weapons");
        EnsureFolder("Assets/_Game", "Art");
        EnsureFolder("Assets/_Game/Art", "Materials");
        EnsureFolder("Assets/_Game/Art/Materials", "Weapons");

        Material woodMat = CreateOrLoadMat("M_BatWood", new Color(0.82f, 0.62f, 0.36f), 0.35f, 0f);
        Material gripMat = CreateOrLoadMat("M_BatGrip", new Color(0.14f, 0.14f, 0.16f), 0.15f, 0f);
        Material panMat = CreateOrLoadMat("M_PanIron", new Color(0.16f, 0.17f, 0.19f), 0.35f, 0.85f);
        Material panInnerMat = CreateOrLoadMat("M_PanInner", new Color(0.08f, 0.08f, 0.10f), 0.25f, 0.75f);

        GameObject batPrefab = BuildBaseballBatPrefab(woodMat, gripMat);
        GameObject panPrefab = BuildPubgPanPrefab(panMat, panInnerMat);

        CreateOrUpdateWeaponData(
            $"{DataFolder}/BaseballBat_Data.asset",
            "Baseball Bat",
            WeaponType.BaseballBat,
            batPrefab,
            hitOffset: new Vector2(1.25f, 0.9f),
            hitRadius: 1.0f,
            stunDuration: 1.8f,
            knockback: new Vector2(13f, 5f)
        );

        CreateOrUpdateWeaponData(
            $"{DataFolder}/PubgPan_Data.asset",
            "PUBG Pan",
            WeaponType.PubgPan,
            panPrefab,
            hitOffset: new Vector2(0.95f, 0.9f),
            hitRadius: 0.85f,
            stunDuration: 2.5f,
            knockback: new Vector2(8.5f, 7f)
        );

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[WeaponSetup] Đã tạo xong Prefab và Data cho Gậy bóng chày & Chảo PUBG!");
    }

    static GameObject BuildBaseballBatPrefab(Material wood, Material grip)
    {
        GameObject root = new GameObject("Weapon_BaseballBat");
        root.AddComponent<WeaponPickup>();

        AddPart(root.transform, PrimitiveType.Sphere, "Knob", new Vector3(0f, -0.05f, 0f), Vector3.zero, new Vector3(0.08f, 0.045f, 0.08f), grip);
        AddPart(root.transform, PrimitiveType.Cylinder, "Grip", new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.055f, 0.18f, 0.055f), grip);
        AddPart(root.transform, PrimitiveType.Cylinder, "Shaft", new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(0.075f, 0.15f, 0.075f), wood);
        AddPart(root.transform, PrimitiveType.Cylinder, "Barrel", new Vector3(0f, 0.78f, 0f), Vector3.zero, new Vector3(0.115f, 0.22f, 0.115f), wood);
        AddPart(root.transform, PrimitiveType.Sphere, "Tip", new Vector3(0f, 1.0f, 0f), Vector3.zero, new Vector3(0.115f, 0.05f, 0.115f), wood);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/Weapon_BaseballBat.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildPubgPanPrefab(Material iron, Material innerIron)
    {
        GameObject root = new GameObject("Weapon_PubgPan");
        root.AddComponent<WeaponPickup>();

        AddPart(root.transform, PrimitiveType.Cube, "Handle", new Vector3(0f, 0.16f, 0f), Vector3.zero, new Vector3(0.045f, 0.38f, 0.065f), iron);
        AddPart(root.transform, PrimitiveType.Cube, "Neck", new Vector3(0f, 0.36f, 0f), Vector3.zero, new Vector3(0.05f, 0.08f, 0.1f), iron);
        // Xoay 90° quanh trục Z để mặt tròn của chảo hướng về camera (plane YZ local của fighter)
        AddPart(root.transform, PrimitiveType.Cylinder, "Rim", new Vector3(0f, 0.62f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.5f, 0.045f, 0.5f), iron);
        AddPart(root.transform, PrimitiveType.Cylinder, "InnerBase", new Vector3(0f, 0.62f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.42f, 0.049f, 0.42f), innerIron);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/Weapon_PubgPan.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    static void AddPart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = pos;
        part.transform.localRotation = Quaternion.Euler(euler);
        part.transform.localScale = scale;

        Collider col = part.GetComponent<Collider>();
        if (col) Object.DestroyImmediate(col);

        MeshRenderer mr = part.GetComponent<MeshRenderer>();
        if (mr && mat) mr.sharedMaterial = mat;
    }

    static Material CreateOrLoadMat(string name, Color color, float smoothness, float metallic)
    {
        string path = $"{MatFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        else mat.color = color;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void CreateOrUpdateWeaponData(string path, string wName, WeaponType type, GameObject prefab, Vector2 hitOffset, float hitRadius, float stunDuration, Vector2 knockback)
    {
        WeaponData asset = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
        if (!asset)
        {
            asset = ScriptableObject.CreateInstance<WeaponData>();
            AssetDatabase.CreateAsset(asset, path);
        }

        asset.weaponName = wName;
        asset.weaponType = type;
        asset.prefab = prefab;
        asset.hitOffset = hitOffset;
        asset.hitRadius = hitRadius;
        asset.stunDuration = stunDuration;
        asset.knockback = knockback;

        EditorUtility.SetDirty(asset);
    }

    static void EnsureFolder(string parent, string child)
    {
        string full = $"{parent}/{child}";
        if (!AssetDatabase.IsValidFolder(full))
            AssetDatabase.CreateFolder(parent, child);
    }
}