using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
public class QuickMaterial
{
    [MenuItem("Assets/Quick Material")]
    public static void MakeQuickMaterial()
    {
        var selected = Selection.GetFiltered(typeof(Texture2D), SelectionMode.Assets).ToList();
        
        var mtl = new Material(Shader.Find("Shader Graphs/Master"));
        
        var clr = selected.Find(x=>x.name.Contains("Color")||x.name.Contains("Diffuse")||x.name.Contains("Base")) as Texture2D;
        if (clr != null) mtl.SetTexture("_BaseMap", clr);
        
        var met = selected.Find(x=>x.name.Contains("Metal")) as Texture2D;
        if (met != null) mtl.SetTexture("_MetallicMap", met);
        
        var rgh = selected.Find(x=>x.name.Contains("Roughness")) as Texture2D;
        if (rgh != null)
        {
            mtl.SetTexture("_RoughnessMap", rgh);
            mtl.SetInt("_UseRoughnessMap", 1);
        }
        
        var nml = selected.Find(x=>x.name.Contains("Normal")||x.name.Contains("Nor")) as Texture2D;
        if (nml != null)
        {
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(nml)) as TextureImporter;
            if (importer != null) { importer.textureType = TextureImporterType.NormalMap; importer.SaveAndReimport(); }

            mtl.SetTexture("_NormalMap", nml);
        }
        
        var ao =  selected.Find(x=>x.name.Contains("AO")||x.name.Contains("Occlusion")) as Texture2D;
        if (ao != null) mtl.SetTexture("_OcclusionMap", ao);

        string folderPath = AssetDatabase.GetAssetPath(selected[0]);
        folderPath = Path.GetDirectoryName(folderPath);
        folderPath += $"/{selected[0].name}.mat";
        
        AssetDatabase.CreateAsset(mtl, folderPath);
    }
    
}
