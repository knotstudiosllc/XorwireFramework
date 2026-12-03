using System.Collections.Generic;

using TMPro;

using UnityEngine;

using Xorwire.Network;
using Xorwire.Cloud;

public class XWLeaderboardEntry : MonoBehaviour
{
    [SerializeField] private int munkieFaceSpriteIndex = 0;
    [SerializeField] private TMP_Text playerName;

    private string prefix;
    private string currentName;
    private Color currentColor;
    private string currentTags = string.Empty;

    private static readonly List<string> tagBuffer = new();
    private static readonly System.Text.StringBuilder tagBuilder = new();

    public void Init(int index)
    {
        prefix = $"{index}. ";

        float rectHeight = (transform.parent as RectTransform).rect.height;
        float height = 1f / XorwireNetwork.Singleton.NetworkConfig.MaxPlayers * rectHeight;

        RectTransform entry = (RectTransform)transform;
        entry.sizeDelta = new(entry.sizeDelta.x, height);

        RectTransform name = playerName.rectTransform;
        name.sizeDelta = new(1f, height);

        playerName.fontSizeMin *= rectHeight;
        playerName.fontSizeMax *= rectHeight;

        ResetEntry();
    }

    public void UpdateEntry(XorwireNetPlayer netPlayer, XWChangedProperties changedProperties)
    {
        if(changedProperties.IsValid)
        {
            if(changedProperties.Mask.HasFlag(XWChangedMask.Name)) currentName = changedProperties.Name;
            if(changedProperties.Mask.HasFlag(XWChangedMask.Color)) currentColor = changedProperties.Color;
        }
        else
        {
            currentName = netPlayer.PlayerName;
            currentColor = netPlayer.PlayerColor;
        }

        Render();
    }

    public void UpdateTags(ulong mask)
    {
        XWTags.Names(mask, tagBuffer);

        tagBuilder.Clear();
        for (int i = 0; i < tagBuffer.Count; i++)
            tagBuilder.Append("<sprite name=\"").Append(tagBuffer[i]).Append("\">");

        currentTags = tagBuilder.ToString();
        Render();
    }

    private void Render()
    {
        playerName.text = string.Concat(prefix, currentTags, currentName, $" <sprite index={munkieFaceSpriteIndex} color=#", ColorUtility.ToHtmlStringRGB(currentColor), ">");
    }

    public void ResetEntry()
    {
        currentTags = string.Empty;
        playerName.text = prefix;
    }
}
