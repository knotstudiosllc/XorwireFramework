using UnityEngine;

using Fusion;

using Xorwire.Network;

using System.Collections.Generic;

public class XWLeaderboard : MonoBehaviour, IOnNetEvents
{
    [SerializeField] private XWLeaderboardEntry entryPrefab;
    [SerializeField] private RectTransform entryParent;

    [Space]

    [SerializeField] private bool hideEntriesInHeirarchy = true;

    private readonly Stack<XWLeaderboardEntry> freeEntries = new();
    private readonly Dictionary<XorwireNetPlayer, XWLeaderboardEntry> leaderboard = new();
    private readonly List<XorwireNetPlayer> players = new();
    private readonly List<XWLeaderboardEntry> entries = new();

    private void Start()
    {
        XorwireNetwork.AddCallbacks(this);
        LobbyTags.OnTagsChanged += TagsChanged;
        Initialize();
    }

    private void OnDisable()
    {
        XorwireNetwork.RemoveCallbacks(this);
        LobbyTags.OnTagsChanged -= TagsChanged;
        Shutdown();
    }

    public void OnPlayerJoined(NetworkRunner localRunner, PlayerRef player, XorwireNetPlayer netPlayer)
    {
        if (players.Contains(netPlayer)) return;
        if (players.Count >= entries.Count) return;

        entries[players.Count].UpdateEntry(netPlayer, XWChangedProperties.None);
        entries[players.Count].UpdateTags(LobbyTags.GetMask(netPlayer));
        players.Add(netPlayer);
    }

    public void OnPlayerLeft(NetworkRunner localRunner, PlayerRef player, XorwireNetPlayer netPlayer)
    {
        int index = players.IndexOf(netPlayer);
        if (index < 0) return;

        players.RemoveAt(index);

        for (int i = index; i < players.Count; i++)
        {
            entries[i].UpdateEntry(players[i], XWChangedProperties.None);
            entries[i].UpdateTags(LobbyTags.GetMask(players[i]));
        }

        entries[players.Count].ResetEntry();
    }

    public void OnPlayerPropertyChanged(NetworkRunner localRunner, PlayerRef player, XorwireNetPlayer netPlayer, XWChangedProperties changedProperties)
    {
        int index = players.IndexOf(netPlayer);
        if (index < 0) return;

        entries[index].UpdateEntry(netPlayer, changedProperties);
    }

    private void TagsChanged(XorwireNetPlayer netPlayer, ulong mask)
    {
        int index = players.IndexOf(netPlayer);
        if (index >= 0) entries[index].UpdateTags(mask);
    }

    private void Initialize()
    {
        int maxPlayers = XorwireNetwork.Singleton.NetworkConfig.MaxPlayers;
        entries.Capacity = maxPlayers;
        players.Capacity = maxPlayers;

        for(int i = 0; i < maxPlayers; i++)
        {
            XWLeaderboardEntry entry = Instantiate(entryPrefab, entryParent);
            entry.transform.SetSiblingIndex(i);
            entry.Init(i + 1);

            if(hideEntriesInHeirarchy) entry.gameObject.hideFlags |= HideFlags.HideInHierarchy;

            entries.Add(entry);
        }
    }

    private void Shutdown()
    {
        foreach(var entry in entries)
            Destroy(entry.gameObject);

        entries.Clear();
        freeEntries.Clear();
        leaderboard.Clear();
    }
}