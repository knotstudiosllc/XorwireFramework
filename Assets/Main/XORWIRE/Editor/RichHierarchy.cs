using UnityEngine;
using UnityEditor;
using System.Linq;

[InitializeOnLoad]
public static class RichHierarchy
{
    private static GUIStyle richStyle;

    static RichHierarchy() => EditorApplication.hierarchyWindowItemByEntityIdOnGUI += OnHierarchy;

    private static void OnHierarchy(EntityId id, Rect selection)
    {
        GameObject g = EditorUtility.EntityIdToObject(id) as GameObject;
        if(g == null || !g.name.Contains("<")) return;

        richStyle ??= new GUIStyle(EditorStyles.label) { richText = true };

        bool isSelected = Selection.entityIds.Contains(id);
        Color bgColor = isSelected
            ? (EditorGUIUtility.isProSkin ? new Color(0.17f, 0.36f, 0.53f) : new Color(0.24f, 0.48f, 0.90f))
            : (EditorGUIUtility.isProSkin ? new Color(0.22f, 0.22f, 0.22f) : new Color(0.76f, 0.76f, 0.76f));

        Rect labelRect = new(selection.x + 18, selection.y, selection.width - 18, selection.height);

        EditorGUI.DrawRect(selection, bgColor);

        Texture icon = EditorGUIUtility.ObjectContent(g, typeof(GameObject)).image;
        if (icon != null)
            GUI.DrawTexture(new Rect(selection.x, selection.y, 16, 16), icon, ScaleMode.ScaleToFit);

        EditorGUI.LabelField(labelRect, g.name, richStyle);
    }
}
