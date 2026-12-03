using System.Collections.Generic;
using UnityEngine;

public class MatMapRegistry : ScriptableObject
{
    public List<MatMap> maps = new();

    private static Dictionary<Mesh, MatMap> _lookup;

    public static MatMap Lookup(Mesh mesh)
    {
        if (mesh == null) return null;
        if (_lookup == null) BuildLookup();
        _lookup.TryGetValue(mesh, out var map);
        return map;
    }

    private static void BuildLookup()
    {
        _lookup = new Dictionary<Mesh, MatMap>();
        var registry = Resources.Load<MatMapRegistry>("MeshMatMaps/MatMapRegistry");
        if (registry == null) return;

        foreach (var map in registry.maps)
            if (map != null && map.sourceMesh != null)
                _lookup[map.sourceMesh] = map;
    }
}