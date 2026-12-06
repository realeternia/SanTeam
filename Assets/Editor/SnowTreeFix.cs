using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

// 一次性工具：把 ToonTastic 的 dried 树修成可用于 Terrain 的树
// - 生成 Y-up 网格（原模型 Z-up，Terrain 树实例不吃 prefab 根旋转）
// - 生成 Nature/Tree Soft Occlusion 材质（否则无法 billboard/光照）
// - 重建 *_fixed.prefab，并把 MapT6 中指向原树的树原型换成修复版
public static class SnowTreeFix
{
    const string SrcDir = "Assets/ToonTastic - Vegetation & Plants/Prefabs/Trees/Dried/";
    const string SrcMat = "Assets/ToonTastic - Vegetation & Plants/Materials/Other/General.mat";
    const string OutDir = "Assets/Resources/Maps/Trees/";
    const string MatPath = OutDir + "tree_dried2_softocclusion.mat";
    const string MapT6Path = "Assets/Resources/Maps/MapT6.asset";

    static readonly string[] TreeNames = { "tree_dried1", "tree_dried2" };

    [MenuItem("Tools/雪地地图/修复地形树 (dried)")]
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

        // MapT6 里若已注册原树原型，直接换成对应的修复版
        TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(MapT6Path);
        if (td != null)
        {
            TreePrototype[] protos = td.treePrototypes;
            if (protos != null && protos.Length > 0)
            {
                bool changed = false;
                for (int i = 0; i < protos.Length; i++)
                {
                    if (protos[i].prefab == null) continue;
                    string path = AssetDatabase.GetAssetPath(protos[i].prefab);
                    string fixedPath;
                    if (prefabMap.TryGetValue(path, out fixedPath))
                    {
                        protos[i].prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fixedPath);
                        changed = true;
                    }
                }
                if (changed)
                {
                    td.treePrototypes = protos;
                    EditorUtility.SetDirty(td);
                }
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SnowTreeFix] 完成：已修复 " + string.Join(", ", TreeNames)
            + "，生成 Y-up 网格 + Soft Occlusion 材质，并同步 MapT6 树原型。");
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
