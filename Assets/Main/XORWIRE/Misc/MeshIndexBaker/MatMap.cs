using UnityEngine;
using UnityEngine.Serialization;

public class MatMap : ScriptableObject
{
    [System.Serializable]
    public struct Range
    {
        public int startTriangle;
        [FormerlySerializedAs("materialIndex")] public int subMeshIndex;
    }

    public Mesh sourceMesh;
    public Range[] ranges;

    // Maps a triangle index (e.g. RaycastHit.triangleIndex) to its submesh. -1 if nothing was baked.
    public int GetSubMesh(int triangleIndex)
    {
        if (ranges == null || ranges.Length == 0) return -1;
        int lo = 0, hi = ranges.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (ranges[mid].startTriangle <= triangleIndex) lo = mid;
            else hi = mid - 1;
        }
        return ranges[lo].subMeshIndex;
    }
}
