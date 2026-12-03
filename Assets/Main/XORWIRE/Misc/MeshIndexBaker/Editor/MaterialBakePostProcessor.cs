using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class MaterialBakePostProcessor : AssetPostprocessor
{
    private const string RegistryPath = "Assets/Main/Resources/MeshMatMaps/MatMapRegistry.asset";
    private const string ResourcesLookupPath = "MeshMatMaps/MatMapRegistry";

    private static readonly List<PendingBake> _pending = new();
    private static bool _flushQueued;

    private struct PendingBake
    {
        public string hierarchyPath;
        public string assetPath;
    }

    void OnPostprocessModel(GameObject root)
    {
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;

            _pending.Add(new PendingBake
            {
                hierarchyPath = GetHierarchyPath(mf.transform, root.transform),
                assetPath = assetPath
            });
        }

        if (!_flushQueued)
        {
            _flushQueued = true;
            EditorApplication.delayCall += FlushPending;
        }
    }

    private static string GetHierarchyPath(Transform t, Transform root)
    {
        if (t == root) return t.name;
        return GetHierarchyPath(t.parent, root) + "/" + t.name;
    }

    private static Transform FindByHierarchyPath(Transform root, string path)
    {
        var parts = path.Split('/');
        Transform current = root;
        for (int i = 1; i < parts.Length; i++)
        {
            current = current.Find(parts[i]);
            if (current == null) return null;
        }
        return current;
    }

    private static void FlushPending()
    {
        _flushQueued = false;

        var toBake = new List<PendingBake>(_pending);
        _pending.Clear();

        var registry = LoadOrCreateRegistry();
        bool dirty = false;

        var byModel = new Dictionary<string, List<string>>();
        foreach (var item in toBake)
        {
            if (!byModel.TryGetValue(item.assetPath, out var list))
                byModel[item.assetPath] = list = new List<string>();
            if (!list.Contains(item.hierarchyPath))
                list.Add(item.hierarchyPath);
        }

        foreach (var kvp in byModel)
        {
            string modelPath = kvp.Key;
            var rootPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (rootPrefab == null) continue;

            string dir = Path.GetDirectoryName(RegistryPath);
            string mapAssetPath = Path.Combine(dir, $"{Path.GetFileNameWithoutExtension(modelPath)}_MatMap.asset").Replace('\\', '/');

            foreach (var hierarchyPath in kvp.Value)
            {
                var targetTransform = FindByHierarchyPath(rootPrefab.transform, hierarchyPath);
                if (targetTransform == null) continue;

                var mf2 = targetTransform.GetComponent<MeshFilter>();
                if (mf2 == null || mf2.sharedMesh == null) continue;

                if (BakeOne(mf2.sharedMesh, mapAssetPath, registry))
                    dirty = true;
            }
        }

        if (dirty)
        {
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();
        }
    }

    private static bool BakeOne(Mesh mesh, string mapAssetPath, MatMapRegistry registry)
    {
        foreach (var existing in registry.maps)
        {
            if (existing == null) continue;
            string existingAssetPath = AssetDatabase.GetAssetPath(existing);
            if (existingAssetPath == mapAssetPath && existing.sourceMesh != null && existing.sourceMesh.name == mesh.name)
                return false;
        }

        var ranges = new List<MatMap.Range>();
        int cursor = 0;
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            int triCount = (int)mesh.GetIndexCount(sub) / 3;
            if (triCount == 0) continue;
            ranges.Add(new MatMap.Range
            {
                startTriangle = cursor,
                subMeshIndex = sub
            });
            cursor += triCount;
        }

        var map = ScriptableObject.CreateInstance<MatMap>();
        map.name = mesh.name;
        map.sourceMesh = mesh;
        map.ranges = ranges.ToArray();

        bool fileExists = AssetDatabase.LoadAssetAtPath<MatMap>(mapAssetPath) != null
                        || File.Exists(mapAssetPath);

        if (!fileExists)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(mapAssetPath));
            AssetDatabase.CreateAsset(map, mapAssetPath);
        }
        else
        {
            AssetDatabase.AddObjectToAsset(map, mapAssetPath);
            AssetDatabase.ImportAsset(mapAssetPath);
        }

        registry.maps.Add(map);
        return true;
    }

    private static MatMapRegistry LoadOrCreateRegistry()
    {
        var registry = AssetDatabase.LoadAssetAtPath<MatMapRegistry>(RegistryPath);
        if (registry == null)
        {
            registry = ScriptableObject.CreateInstance<MatMapRegistry>();
            Directory.CreateDirectory(Path.GetDirectoryName(RegistryPath));
            AssetDatabase.CreateAsset(registry, RegistryPath);
        }
        return registry;
    }
}