using System;
using System.Collections.Generic;

using UnityEngine;

[CreateAssetMenu(fileName = "SkinIndex", menuName = "XORWIRE/SkinIndex")]
public class SkinIndex : ScriptableObject
{
    public List<Skin> skins = new();

    [Serializable]
    public struct Skin
    {
        public string skinReg;
        public Material skinMaterial;
        public bool colorableSkin;

        public readonly bool IsValid => !string.IsNullOrEmpty(skinReg) && skinMaterial != null;

        public Skin(string skinReg, Material skinMaterial, bool colorableSkin)
        {
            if(string.IsNullOrEmpty(skinReg) || skinMaterial == null)
            {
                this.skinReg = null;
                this.skinMaterial = null;
                this.colorableSkin = colorableSkin;
                return;
            }

            this.skinReg = skinReg;
            this.skinMaterial = skinMaterial;
            this.colorableSkin = colorableSkin;
        }
    }

    public Skin Get(string skin)
    {
        if(string.IsNullOrEmpty(skin)) return default; // default skin

        foreach(var s in skins)
        {
            if(skin == s.skinReg)
                return s;
        }

        XWLogger.LogWarning($"Skin definition - {skin} was not found in the SkinIndex! Defaulting to the first entry.");

        return default;
    }
}
