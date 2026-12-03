using UnityEngine;
using System;

namespace Xorwire.Data
{
    using Xorwire.Cosmetics;

    public static class UniversalPlayerData
    {
        private static readonly NetCosmetic[] EmptyCosmetics = Array.Empty<NetCosmetic>();

        public static string Username
        {
            get => PlayerPrefs.GetString("Username", "Test");

            set
            {
                PlayerPrefs.SetString("Username", value);
                OnUsernameUpdated?.Invoke(value);
            }
        }

        public static Color FurColor
        {
            get
            {
                var serializedColor = PlayerPrefs.GetString("FurColor", "9;9;9");
                var splitColors = serializedColor.Split(';');

                return new Color(
                    float.Parse(splitColors[0]) , 
                    float.Parse(splitColors[1]), 
                    float.Parse(splitColors[2])) * 0.1f;
            }

            set
            {
                var currentColor = FurColor;

                value *= 10f;
                var colorString = $"{Mathf.Floor(value.r)};{Mathf.Floor(value.g)};{Mathf.Floor(value.b)}";
                
                PlayerPrefs.SetString("FurColor", colorString);
                
                OnColorUpdated?.Invoke(currentColor);
            }
        }

        public static NetCosmetic[] Cosmetics
        {
            get
            {
                string base64 = PlayerPrefs.GetString("Cosmetics", string.Empty);
                if (string.IsNullOrEmpty(base64))
                    return EmptyCosmetics;

                try
                {
                    byte[] raw = Convert.FromBase64String(base64);
                    int count = raw.Length / 2;
                    if (count == 0)
                        return EmptyCosmetics;

                    var result = new NetCosmetic[count];
                    for (int i = 0; i < count; i++)
                    {
                        result[i] = new NetCosmetic
                        {
                            Slot = raw[i * 2],
                            Id = raw[i * 2 + 1]
                        };
                    }

                    return result;
                }
                catch
                {
                    return EmptyCosmetics;
                }
            }
            set
            {
                NetCosmetic[] oldCosmetics = Cosmetics;

                if (value == null || value.Length == 0)
                {
                    PlayerPrefs.DeleteKey("Cosmetics");
                    OnCosmeticsUpdated?.Invoke(oldCosmetics);
                    return;
                }

                byte[] raw = new byte[value.Length * 2];
                for (int i = 0; i < value.Length; i++)
                {
                    raw[i * 2] = value[i].Slot;
                    raw[i * 2 + 1] = value[i].Id;
                }

                PlayerPrefs.SetString("Cosmetics", Convert.ToBase64String(raw));
                OnCosmeticsUpdated?.Invoke(oldCosmetics);
            }
        }

        public static void SetCosmetic(NetCosmetic cosmetic, bool? equip = null)
        {
            System.Collections.Generic.List<NetCosmetic> current = new(Cosmetics);

            if (equip ?? !current.Contains(cosmetic))
            {
                for (int i = 0; i < current.Count; i++)
                {
                    if (current[i].Slot == cosmetic.Slot)
                    {
                        current[i] = cosmetic;
                        Cosmetics = current.ToArray();
                        return;
                    }
                }
        
                current.Add(cosmetic);
                Cosmetics = current.ToArray();
            }
            else
            {
                current.Remove(cosmetic);
                Cosmetics = current.ToArray();
            }
        }

        public static event UsernameUpdateDelegate OnUsernameUpdated;
        public static event ColorUpdateDelegate OnColorUpdated;
        public static event CosmeticUpdateDelegate OnCosmeticsUpdated;
            

        public delegate void UsernameUpdateDelegate(string oldName);
        public delegate void ColorUpdateDelegate(Color oldColor);
        public delegate void CosmeticUpdateDelegate(NetCosmetic[] oldNetCosmetics);
    }
}