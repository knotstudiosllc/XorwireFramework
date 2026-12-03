using System;

using UnityEngine;
using UnityEngine.AddressableAssets;

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using Xorwire.Data;
#endif

using Fusion;


namespace Xorwire.Cosmetics
{
    using Xorwire.Player;

    [Serializable]
    public class Cosmetic
    {
        public string Name;
        public AssetReferenceGameObject AddressableAsset;
        public CosmeticSlot Slot;

        public Vector3 PositionOffset = Vector3.zero;
        public Vector3 RotationOffset = Vector3.zero;
        public Vector3 ScaleOffset = Vector3.one;

    }

    [Serializable]
    public class CosmeticSlot
    {
        public string SlotName;
        public GameObject SlotObject;
    }

    [Serializable]
    public struct NetCosmetic : INetworkStruct, IEquatable<NetCosmetic>
    {
        public byte Slot;
        public byte Id;

        public readonly bool Equals(NetCosmetic other) => Slot == other.Slot && Id == other.Id;
        public override readonly bool Equals(object obj) => obj is NetCosmetic other && Equals(other);
        public override readonly int GetHashCode() => HashCode.Combine(Slot, Id);
        public static bool operator ==(NetCosmetic left, NetCosmetic right) => left.Equals(right);
        public static bool operator !=(NetCosmetic left, NetCosmetic right) => !left.Equals(right);

#if UNITY_EDITOR
        [CustomPropertyDrawer(typeof(NetCosmetic))]
        public class NetCosmeticDrawer : PropertyDrawer
        {
            public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
            {
                SerializedProperty slotProp = property.FindPropertyRelative("Slot");
                SerializedProperty idProp = property.FindPropertyRelative("Id");

                if (slotProp == null || idProp == null)
                {
                    EditorGUI.PropertyField(position, property, label, true);
                    return;
                }

                PlayerAvatar avatar = GlobalData.PlayerAvatar;
                if (avatar == null)
                {
                    EditorGUI.LabelField(position, label.text, "No player avatar set in GlobalData");
                    return;
                }

                avatar.BuildCatalog(out string[] slotNames, out List<(string name, byte id)>[] catalog);

                if (slotNames.Length == 0)
                {
                    EditorGUI.LabelField(position, label.text, "No cosmetic slots defined on the player avatar");
                    return;
                }

                EditorGUI.BeginProperty(position, label, property);

                EditorGUI.LabelField(new Rect(position.x, position.y, EditorGUIUtility.labelWidth, position.height), label);

                float half = (position.width - EditorGUIUtility.labelWidth) / 2f - 2f;
                Rect slotRect = new(position.x + EditorGUIUtility.labelWidth, position.y, half, position.height);
                Rect cosmeticRect = new(slotRect.xMax + 4f, position.y, half, position.height);

                int slotIndex = Mathf.Clamp(slotProp.intValue, 0, slotNames.Length - 1);
                int newSlotIndex = EditorGUI.Popup(slotRect, slotIndex, slotNames);

                List<(string name, byte id)> itemsInSlot = catalog[newSlotIndex];

                if (itemsInSlot.Count == 0)
                {
                    EditorGUI.LabelField(cosmeticRect, "(empty slot)");

                    if (newSlotIndex != slotIndex)
                        idProp.intValue = 0;
                }
                else
                {
                    string[] itemNames = new string[itemsInSlot.Count];
                    int currentItemIndex = 0;

                    for (int i = 0; i < itemsInSlot.Count; i++)
                    {
                        itemNames[i] = itemsInSlot[i].name;

                        if (newSlotIndex == slotIndex && itemsInSlot[i].id == idProp.intValue)
                            currentItemIndex = i;
                    }

                    int newItemIndex = EditorGUI.Popup(cosmeticRect, currentItemIndex, itemNames);
                    idProp.intValue = itemsInSlot[newItemIndex].id;
                }

                slotProp.intValue = newSlotIndex;

                EditorGUI.EndProperty();
            }
        }
#endif

    }
}