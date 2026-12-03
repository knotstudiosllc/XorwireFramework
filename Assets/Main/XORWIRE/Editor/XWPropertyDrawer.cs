using UnityEngine;
using UnityEditor;

namespace Xorwire.Properties
{
    [CustomPropertyDrawer(typeof(TagReference))]
    public class TagReferenceDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            SerializedProperty tagProp = property.FindPropertyRelative("tag");
            if (tagProp == null)
            {
                EditorGUI.PropertyField(position, property, label, true);
                return;
            }
    
            EditorGUI.BeginProperty(position, label, property);
    
            string current = string.IsNullOrEmpty(tagProp.stringValue) ? "Untagged" : tagProp.stringValue;
    
            EditorGUI.BeginChangeCheck();
            string newTag = EditorGUI.TagField(position, label, current);
            if (EditorGUI.EndChangeCheck())
                tagProp.stringValue = newTag;
    
            EditorGUI.EndProperty();
        }
    }

    [CustomPropertyDrawer(typeof(RendererMaterialAttribute))]
public sealed class RendererMaterialDrawer : PropertyDrawer
{
    private RendererMaterialAttribute atr;
    private SerializedProperty rendererProp;
    private Renderer r;
    private Material[] materials;
    private string[] options;
    private int selected;
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        void fallback() => EditorGUI.PropertyField(position, property, label, true);

        if (property.propertyType != SerializedPropertyType.Integer)
        {
            fallback();
            return;
        }

        atr = (RendererMaterialAttribute)attribute;
        if (string.IsNullOrEmpty(atr.sourceRendererProperty))
        {
            fallback();
            return;
        }

        rendererProp = property.serializedObject.FindProperty(property.propertyPath.Replace(property.name, atr.sourceRendererProperty));
        if (rendererProp == null)
        {
            fallback();
            return;
        }

        r = (Renderer)rendererProp.objectReferenceValue;
        if (r == null)
        {
            fallback();
            return;
        }

        materials = r.sharedMaterials;
        options = new string[materials.Length];
        for (int i = 0; i < materials.Length; i++)
            options[i] = materials[i].name;

        selected = EditorGUI.Popup(position, label.text, property.intValue, options);
        if (selected >= 0)
            property.intValue = selected;
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;
}

[CustomPropertyDrawer(typeof(RendererMaterialsAttribute))]
public sealed class RendererMaterialsDrawer : PropertyDrawer
{
    private RendererMaterialsAttribute atr;
    private SerializedProperty rendererProp;
    private Renderer r;
    private Material[] materials;
    private string[] options;

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        void fallback() => EditorGUI.PropertyField(position, property, label, true);

        if (property.propertyType != SerializedPropertyType.Integer)
        {
            fallback();
            return;
        }

        atr = (RendererMaterialsAttribute)attribute;
        if (string.IsNullOrEmpty(atr.sourceRendererProperty))
        {
            fallback();
            return;
        }

        rendererProp = property.serializedObject.FindProperty(property.propertyPath.Replace(property.name, atr.sourceRendererProperty));
        if (rendererProp == null) { fallback(); return; }

        var r = rendererProp.objectReferenceValue as Renderer;
        if (r == null) { fallback(); return; }

        materials = r.sharedMaterials;
        options = new string[materials.Length];
        for (int i = 0; i < materials.Length; i++)
            options[i] = materials[i].name;

        property.intValue = EditorGUI.MaskField(position, label.text, property.intValue, options);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;
}
}