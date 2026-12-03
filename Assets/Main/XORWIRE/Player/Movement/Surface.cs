using UnityEngine;

namespace Player.Movement
{
    public class Surface : MonoBehaviour
    {
        public float slipPercentage;

        private Material[] materials;
        private int[] submeshEndTriangles;
        private bool initialized;

        private void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            var renderer = GetComponentInParent<Renderer>();
            if (renderer != null)
                materials = renderer.sharedMaterials;

            if (materials == null || materials.Length < 2) return;
            if (!TryGetComponent(out MeshCollider meshCollider) || meshCollider.convex) return;

            var mesh = meshCollider.sharedMesh;
            if (mesh == null) return;

            submeshEndTriangles = new int[mesh.subMeshCount];
            int cursor = 0;
            for (int sub = 0; sub < submeshEndTriangles.Length; sub++)
            {
                cursor += mesh.GetSubMesh(sub).indexCount / 3;
                submeshEndTriangles[sub] = cursor;
            }
        }

        public Material GetMaterial(int triangleIndex)
        {
            EnsureInitialized();
            if (materials == null || materials.Length == 0) return null;

            if (submeshEndTriangles != null && triangleIndex >= 0)
            {
                for (int sub = 0; sub < submeshEndTriangles.Length; sub++)
                {
                    if (triangleIndex < submeshEndTriangles[sub])
                        return materials[Mathf.Min(sub, materials.Length - 1)];
                }
            }

            return materials[0];
        }

        public static Surface GetOrAdd(Collider collider)
        {
            if (collider == null) return null;

            if (!collider.TryGetComponent(out Surface surface))
            {
                surface = collider.gameObject.AddComponent<Surface>();
                surface.hideFlags = HideFlags.HideInInspector;
            }
            
            surface.EnsureInitialized();
            return surface;
        }
    }
}