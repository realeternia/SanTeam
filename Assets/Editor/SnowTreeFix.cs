using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

// 一次性工具：把 ToonTastic 的树修成可用于 Terrain 的树
// - dried 树：生成 Y-up 网格（原模型 Z-up，Terrain 树实例不吃 prefab 根旋转）
// - 其余树：克隆 prefab 并把材质换成 Nature/Tree Soft Occlusion（否则 billboard/光照不生效）
// - 重建 *_fixed.prefab，并把所有 MapT*.asset 中指向原树的树原型换成修复版
public static class SnowTreeFix
{
    const string SrcDir = "Assets/ToonTastic - Vegetation & Plants/Prefabs/Trees/Dried/";
    const string SrcMat = "Assets/ToonTastic - Vegetation & Plants/Materials/Other/General.mat";
    const string OutDir = "Assets/Resources/Maps/Trees/";
    const string MatPath = OutDir + "tree_dried2_softocclusion.mat";
    const string MapT6Path = "Assets/Resources/Maps/MapT6.asset";

    static readonly string[] TreeNames = { "tree_dried1", "tree_dried2" };

    [MenuItem("Tools/雪地地图/修复地形树 (全部)")]
    public static void Run()
    {
        Material srcMat = AssetDatabase.LoadAssetAtPath<Material>(SrcMat);
        Texture tex = srcMat != null ? srcMat.GetTexture("_MainTex") : null;
        Material sharedMat = BuildMaterial(tex);
        if (sharedMat == null) return;

        var prefabMap = new Dictionary<string, string>();
        foreach (string name in TreeNames)
        {
            string srcPrefab = SrcDir + name + ".prefab";
            string fixedPrefab = OutDir + name + "_fixed.prefab";
            string meshPath = OutDir + name + "_mesh.asset";

            // 已修复且资源完整时直接跳过，避免重建网格导致引用短暂丢失
            GameObject fixedAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fixedPrefab);
            Mesh existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (fixedAsset != null && existingMesh != null)
            {
                MeshFilter fixedMf = fixedAsset.GetComponent<MeshFilter>();
                MeshRenderer fixedMr = fixedAsset.GetComponent<MeshRenderer>();
                if (fixedMf != null && fixedMr != null && fixedMf.sharedMesh != null)
                {
                    prefabMap[srcPrefab] = fixedPrefab;
                    continue;
                }
            }

            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(srcPrefab);
            MeshFilter srcMf = src != null ? src.GetComponentInChildren<MeshFilter>(true) : null;
            if (srcMf == null || srcMf.sharedMesh == null)
            {
                Debug.LogError("[SnowTreeFix] 找不到源树模型: " + srcPrefab);
                continue;
            }

            Mesh mesh = BuildYUpMesh(srcMf.sharedMesh, name + "_mesh");
            if (mesh == null) continue;
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            GameObject rebuilt = BuildFixedPrefab(fixedPrefab, mesh, sharedMat);
            if (rebuilt != null) prefabMap[srcPrefab] = fixedPrefab;
        }

        // 处理 Resources/Maps 下所有地形的树原型（MapT1~MapT6）
        // 当前 Console 里的警告来自 MapT1~MapT4 仍在使用未修复的原树
        int totalReplaced = 0;
        string[] terrainGuids = AssetDatabase.FindAssets("t:TerrainData", new[] { "Assets/Resources/Maps" });
        foreach (string guid in terrainGuids)
        {
            string terrainPath = AssetDatabase.GUIDToAssetPath(guid);
            TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(terrainPath);
            if (td == null) continue;
            FixPrototypeSimpleTrees(td, false, prefabMap);
            totalReplaced += RemapPrototypes(td, prefabMap, System.IO.Path.GetFileNameWithoutExtension(terrainPath));
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SnowTreeFix] 完成：已修复全部地图的树原型，共替换 " + totalReplaced + " 个。");
    }

    static int RemapPrototypes(TerrainData td, Dictionary<string, string> prefabMap, string terrainName)
    {
        TreePrototype[] protos = td.treePrototypes;
        if (protos == null || protos.Length == 0) return 0;

        bool changed = false;
        int replaced = 0;
        for (int i = 0; i < protos.Length; i++)
        {
            if (protos[i].prefab == null) continue;
            string path = AssetDatabase.GetAssetPath(protos[i].prefab);
            string pname = protos[i].prefab.name;
            foreach (var kv in prefabMap)
            {
                string srcName = System.IO.Path.GetFileNameWithoutExtension(kv.Key);
                string fixedName = System.IO.Path.GetFileNameWithoutExtension(kv.Value);
                // 路径或名字任一匹配都换成修复版，避免路径大小写/目录差异导致漏换
                if (path == kv.Key || path == kv.Value || pname == srcName || pname == fixedName)
                {
                    GameObject fixedAsset = AssetDatabase.LoadAssetAtPath<GameObject>(kv.Value);
                    if (fixedAsset != null)
                    {
                        protos[i].prefab = fixedAsset;
                        changed = true;
                        replaced++;
                    }
                    break;
                }
            }
        }
        if (changed)
        {
            td.treePrototypes = protos;
            EditorUtility.SetDirty(td);
            Debug.Log("[SnowTreeFix] " + terrainName + " 树原型已指向修复版，替换 " + replaced + " 个。");
        }
        return replaced;
    }

    // 强制重建：删除旧的 fixed prefab / mesh 后重新生成，
    // 用于旧 prefab 的导入缓存异常（预制体看起来完整但 Terrain 仍判定无有效渲染器）。
    [MenuItem("Tools/雪地地图/强制重建地形树 (dried)")]
    public static void ForceRun()
    {
        TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(MapT6Path);
        TreePrototype[] protos = td != null ? td.treePrototypes : null;
        string[] desired = null;
        if (protos != null)
        {
            desired = new string[protos.Length];
            for (int i = 0; i < protos.Length; i++)
            {
                if (protos[i].prefab == null) continue;
                string path = AssetDatabase.GetAssetPath(protos[i].prefab);
                string pname = protos[i].prefab.name;
                foreach (string tree in TreeNames)
                {
                    if (path == SrcDir + tree + ".prefab" || path == OutDir + tree + "_fixed.prefab"
                        || pname == tree || pname == tree + "_fixed")
                    {
                        desired[i] = OutDir + tree + "_fixed.prefab";
                        break;
                    }
                }
                // 其余非 dried 的树统一指向自动生成的 <name>_fixed.prefab
                string srcName = System.IO.Path.GetFileNameWithoutExtension(path);
                if (desired[i] == null && !srcName.EndsWith("_fixed"))
                {
                    desired[i] = OutDir + srcName + "_fixed.prefab";
                }
            }
        }

        Material srcMat = AssetDatabase.LoadAssetAtPath<Material>(SrcMat);
        Texture tex = srcMat != null ? srcMat.GetTexture("_MainTex") : null;
        Material sharedMat = BuildMaterial(tex);
        if (sharedMat == null) return;

        foreach (string name in TreeNames)
        {
            string srcPrefab = SrcDir + name + ".prefab";
            string fixedPrefab = OutDir + name + "_fixed.prefab";
            string meshPath = OutDir + name + "_mesh.asset";

            AssetDatabase.DeleteAsset(fixedPrefab);
            AssetDatabase.DeleteAsset(meshPath);

            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(srcPrefab);
            MeshFilter srcMf = src != null ? src.GetComponentInChildren<MeshFilter>(true) : null;
            if (srcMf == null || srcMf.sharedMesh == null)
            {
                Debug.LogError("[SnowTreeFix] 找不到源树模型: " + srcPrefab);
                continue;
            }

            Mesh mesh = BuildYUpMesh(srcMf.sharedMesh, name + "_mesh");
            AssetDatabase.CreateAsset(mesh, meshPath);
            BuildFixedPrefab(fixedPrefab, mesh, sharedMat);
        }

        FixPrototypeSimpleTrees(td, true, null);

        if (td != null && protos != null && desired != null)
        {
            for (int i = 0; i < protos.Length; i++)
            {
                if (desired[i] == null) continue;
                GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(desired[i]);
                if (p != null) protos[i].prefab = p;
            }
            td.treePrototypes = protos;
            EditorUtility.SetDirty(td);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SnowTreeFix] 强制重建完成，已重新绑定 MapT6 树原型。");
        // 顺带修复其余地图（MapT1~MapT4）的树原型
        Run();
    }

    // 自动处理 MapT6 当前注册的所有“根节点已有 MeshRenderer”的树：
    // 克隆 prefab，并把所有材质换成 Soft Occlusion（保留原贴图）。
    static void FixPrototypeSimpleTrees(TerrainData td, bool force, Dictionary<string, string> map)
    {
        if (td == null) return;
        TreePrototype[] protos = td.treePrototypes;
        if (protos == null || protos.Length == 0) return;

        Shader shader = FindSoftShader();
        if (shader == null)
        {
            Debug.LogError("[SnowTreeFix] 找不到 Nature/Tree Soft Occlusion 着色器");
            return;
        }

        var seen = new HashSet<string>();
        foreach (TreePrototype proto in protos)
        {
            GameObject prefab = proto.prefab;
            if (prefab == null) continue;
            string srcPath = AssetDatabase.GetAssetPath(prefab);
            if (string.IsNullOrEmpty(srcPath)) continue;

            string name = System.IO.Path.GetFileNameWithoutExtension(srcPath);
            if (name.EndsWith("_fixed")) continue;

            bool isDried = false;
            foreach (string tree in TreeNames)
            {
                if (name == tree || srcPath == SrcDir + tree + ".prefab") { isDried = true; break; }
            }
            if (isDried) continue;
            if (!seen.Add(srcPath)) continue;
            // 源 prefab 本身已经是 Soft Occlusion 时无需克隆
            if (IsValidSoftTree(srcPath)) continue;

            string fixedPath = OutDir + name + "_fixed.prefab";
            if (map != null) map[srcPath] = fixedPath;
            if (!force && IsValidSoftTree(fixedPath)) continue;
            BuildSimpleFixed(srcPath, fixedPath, shader);
        }
    }

    static void BuildSimpleFixed(string srcPath, string fixedPath, Shader shader)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(srcPath);
        GameObject root = PrefabUtility.LoadPrefabContents(srcPath);
        root.name = name + "_fixed";

        var matMap = new Dictionary<Material, Material>();
        foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0) continue;
            for (int i = 0; i < mats.Length; i++)
            {
                Material srcMat = mats[i];
                if (srcMat == null) continue;
                Material newMat;
                if (!matMap.TryGetValue(srcMat, out newMat))
                {
                    string matPath = OutDir + name + "_" + Sanitize(srcMat.name) + "_so.mat";
                    newMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (newMat == null)
                    {
                        newMat = new Material(shader);
                        newMat.name = name + "_" + srcMat.name + "_so";
                        AssetDatabase.CreateAsset(newMat, matPath);
                    }
                    else if (newMat.shader != shader)
                    {
                        newMat.shader = shader;
                    }
                    Texture tex = srcMat.GetTexture("_MainTex");
                    if (tex != null) newMat.SetTexture("_MainTex", tex);
                    if (srcMat.HasProperty("_Color")) newMat.SetColor("_Color", srcMat.GetColor("_Color"));
                    newMat.SetFloat("_Cutoff", 0.5f);
                    EditorUtility.SetDirty(newMat);
                    matMap[srcMat] = newMat;
                }
                mats[i] = newMat;
            }
            mr.sharedMaterials = mats;
        }

        PrefabUtility.SaveAsPrefabAsset(root, fixedPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static bool IsValidSoftTree(string path)
    {
        GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (go == null) return false;
        MeshRenderer[] renderers = go.GetComponentsInChildren<MeshRenderer>(true);
        if (renderers.Length == 0) return false;
        foreach (MeshRenderer mr in renderers)
        {
            MeshFilter mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return false;
            Material[] mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0) return false;
            foreach (Material m in mats)
            {
                if (m == null || m.shader == null || !IsSoftOcclusion(m.shader)) return false;
            }
        }
        return true;
    }

    static bool IsSoftOcclusion(Shader shader)
    {
        return shader.name.IndexOf("Soft Occlusion", System.StringComparison.Ordinal) >= 0;
    }

    static Shader FindSoftShader()
    {
        Shader shader = Shader.Find("Nature/Tree Soft Occlusion Leaves");
        if (shader == null) shader = Shader.Find("Nature/Tree Soft Occlusion Bark");
        return shader;
    }

    static string Sanitize(string name)
    {
        foreach (char c in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name;
    }

    static Material BuildMaterial(Texture tex)
    {
        Shader shader = Shader.Find("Nature/Tree Soft Occlusion Leaves");
        if (shader == null) shader = Shader.Find("Nature/Tree Soft Occlusion Bark");
        if (shader == null)
        {
            Debug.LogError("[SnowTreeFix] 找不到 Nature/Tree Soft Occlusion 着色器");
            return null;
        }
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null || mat.shader != shader)
        {
            AssetDatabase.DeleteAsset(MatPath);
            mat = new Material(shader);
            mat.name = "tree_dried_softocclusion";
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        if (tex != null) mat.SetTexture("_MainTex", tex);
        mat.SetColor("_Color", Color.white);
        mat.SetFloat("_Cutoff", 0.5f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Mesh BuildYUpMesh(Mesh src, string name)
    {
        Mesh mesh = Object.Instantiate(src);
        mesh.name = name;
        Quaternion rot = Quaternion.Euler(-90f, 0f, 0f);

        Vector3[] verts = mesh.vertices;
        for (int i = 0; i < verts.Length; i++) verts[i] = rot * verts[i];
        mesh.vertices = verts;

        Vector3[] normals = mesh.normals;
        if (normals != null && normals.Length == verts.Length)
        {
            for (int i = 0; i < normals.Length; i++) normals[i] = rot * normals[i];
            mesh.normals = normals;
        }

        Vector4[] tangents = mesh.tangents;
        if (tangents != null && tangents.Length == verts.Length)
        {
            for (int i = 0; i < tangents.Length; i++)
            {
                Vector3 t = rot * new Vector3(tangents[i].x, tangents[i].y, tangents[i].z);
                tangents[i] = new Vector4(t.x, t.y, t.z, tangents[i].w);
            }
            mesh.tangents = tangents;
        }

        mesh.RecalculateBounds();
        return mesh;
    }

    static GameObject BuildFixedPrefab(string path, Mesh mesh, Material mat)
    {
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
        GameObject root = exists
            ? PrefabUtility.LoadPrefabContents(path)
            : new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));

        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        MeshFilter mf = root.GetComponent<MeshFilter>();
        if (mf == null) mf = root.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;

        MeshRenderer mr = root.GetComponent<MeshRenderer>();
        if (mr == null) mr = root.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        if (exists) PrefabUtility.UnloadPrefabContents(root);
        else Object.DestroyImmediate(root);
        return saved;
    }
}
