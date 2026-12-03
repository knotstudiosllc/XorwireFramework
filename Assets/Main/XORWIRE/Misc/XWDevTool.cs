using UnityEngine;

using KnotStudios.XR;

using Fusion;
using Xorwire.Network;

using TMPro;
using System.Text;

using LogType = UnityEngine.LogType;
using KnotStudios.Util;

public class XWDevTool : MonoBehaviour, IOnNetEvents
{
    [Header("Buffer")]
    [SerializeField] private int capacity = 512;
    [SerializeField] private int visibleLines = 24;

    [Header("Display")]
    [SerializeField] private float updateInterval = .25f;

    [SerializeField] private TextMeshProUGUI logDisplay;
    [SerializeField] private TextMeshProUGUI statDisplay;

    [Header("Input")]
    [SerializeField] private bool leftHand;
    [SerializeField] private float moveInterval = 0.18f;
    [SerializeField] private float deadzone = 0.5f;

    private MunkieLog[] _buffer;
    private int _writeIndex;
    private int _count;

    private int _selected;
    private int _windowTop;
    private float _moveTimer;
    private bool _dirty = true;

    private bool thumbstickDown = false;

    private readonly StringBuilder _logsb = new(2048);
    private readonly StringBuilder _statsb = new(128);

    private string currentRoomCode;
    private string currentRegion;
    private string currentCluster;
    private string currentServerAddress;

    private const string DotGood = "<color=#4CD964>\u25CF</color>";
    private const string DotBad  = "<color=#FF5555>\u25CF</color>";
    private const string DimOpen  = "<color=#888888>";
    private const string WarnOpen = "<color=#FFD866>";
    private const string ColorClose = "</color>";

    private void Awake()
    {
        _buffer = new MunkieLog[capacity];
        Application.logMessageReceived += OnLogMessageReceived;
        XorwireNetwork.AddCallbacks(this);
    }

    private void OnDestroy()
    {
        Application.logMessageReceived -= OnLogMessageReceived;
        XorwireNetwork.RemoveCallbacks(this);
    }

    public void OnJoinedLobby(NetworkRunner runner, XorwireNetPlayer munkiePlayer)
    {
        SessionInfo session = XorwireNetwork.GetSessionInfo();
        currentRoomCode = session.Name;
        currentRegion = session.Region;

        currentCluster = XorwireNetwork.Client?.CurrentCluster;
        currentServerAddress = XorwireNetwork.Client.CurrentServerAddress;
    }

    public void OnLeftLobby()
    {
        currentRoomCode = "";
        currentRegion = "";
        currentCluster = "";
        currentServerAddress = "";
    }

    private void OnLogMessageReceived(string condition, string stackTrace, LogType type)
    {
        _buffer[_writeIndex] = new MunkieLog(condition, stackTrace, type);
        _writeIndex = (_writeIndex + 1) % capacity;

        bool wasAtNewest = _count == 0 || _selected == _count - 1;
        if (_count < capacity) _count++;

        if (wasAtNewest) _selected = _count - 1;

        _dirty = true;
    }

    private void Update()
    {
        HandleSelectInput();
        HandleExpandInput();
        if (_dirty) Rebuild();

        if(Time.timeSinceLevelLoadAsDouble % updateInterval <= 0.01)
            UpdateDisplay();
    }

    private void UpdateDisplay()
    {
        if(statDisplay == null) return;

        BuildStats();
        statDisplay.SetText(_statsb);
    }

    private void BuildStats()
    {
        _statsb.Clear();

        bool connected = XorwireNetwork.IsConnected;
        bool inRoom = XorwireNetwork.IsInRoom;

        _statsb.Append("Connected ").Append(Dot(connected)).Append("\nIn Room ").Append(Dot(inRoom)).Append("\n\n");

        _statsb.Append("Room: ").Append(string.IsNullOrEmpty(currentRoomCode) ? "-" : currentRoomCode).Append('\n');
        _statsb.Append("Players: ").Append(connected ? XorwireNetwork.PlayerCount.ToString() : "-").Append("\n\n");

        _statsb.Append("Cluster: ").Append(string.IsNullOrEmpty(currentCluster) ? "-" : currentCluster).Append("\nServer Address: ").Append(string.IsNullOrEmpty(currentServerAddress) ? "-" : currentServerAddress).Append("\nRegion: ").Append(string.IsNullOrEmpty(currentRegion) ? "-" : currentRegion).Append('\n');

        if (!connected)
        {
            _statsb.Append('\n').Append(DimOpen).Append("Not connected").Append(ColorClose);
            return;
        }

        NetworkStats stats = XorwireNetwork.GetStats();

        _statsb.Append('\n');
        _statsb.Append("RTT: ").Append(stats.RoundTripTime).Append(" ms (\u00B1").Append(stats.RoundTripTimeJitter).Append(" ms)\n");
        _statsb.Append("In: ").Append(FormatBytes(stats.BytesIn)).Append("  (").Append(FormatBytes(stats.BytesInPerSec)).Append("/s, ").Append(stats.PackagesIn).Append(" pkt)\n");
        _statsb.Append("Out: ").Append(FormatBytes(stats.BytesOut)).Append("  (").Append(FormatBytes(stats.BytesOutPerSec)).Append("/s, ").Append(stats.PackagesOut).Append(" pkt)\n");
        _statsb.Append("Queued: ").Append(stats.QueuedIncomingCommands).Append(" in / ").Append(stats.QueuedOutgoingCommands).Append(" out\n");

        if (stats.ReliableCommandsResent > 0)
            _statsb.Append(WarnOpen).Append("Resent:  ").Append(stats.ReliableCommandsResent).Append(ColorClose).Append('\n');
    }

    private static string Dot(bool val) => val ? DotGood : DotBad;

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024f:0.0} KB";
        return $"{bytes / (1024f * 1024f):0.0} MB";
    }

    private void HandleSelectInput()
    {
        if (_count == 0) return;

        Vector2 stick = XRInputs.ThumbstickValue(leftHand);
        _moveTimer -= Time.deltaTime;

        if (Mathf.Abs(stick.y) < deadzone)
        {
            _moveTimer = 0f;
            return;
        }

        if (_moveTimer > 0f) return;

        int dir = stick.y > 0f ? -1 : 1;
        int newSelected = Mathf.Clamp(_selected + dir, 0, _count - 1);

        if (newSelected != _selected)
        {
            _selected = newSelected;
            EnsureSelectionVisible();
            _dirty = true;
        }

        _moveTimer = moveInterval;
    }

    private void HandleExpandInput()
    {
        if (_count == 0) return;

        bool down = XRInputs.ThumbstickDown(leftHand);

        if (down && !thumbstickDown)
        {
            thumbstickDown = true;

            int physicalIndex = LogicalToPhysical(_selected);
            _buffer[physicalIndex].isExpanded = !_buffer[physicalIndex].isExpanded;
            _dirty = true;
        }
        else if(!down && thumbstickDown)
        {
            thumbstickDown = false;
        }
    }

    private void EnsureSelectionVisible()
    {
        if (_selected < _windowTop) _windowTop = _selected;
    }

    private void Rebuild()
    {
        _logsb.Clear();

        int linesUsed = 0;
        int logical = _windowTop;
        int lastLogicalShown = _windowTop;

        for (; logical < _count; logical++)
        {
            int lineCost = 1;
            int physicalIndex = LogicalToPhysical(logical);
            ref MunkieLog log = ref _buffer[physicalIndex];
            if (log.isExpanded && !string.IsNullOrEmpty(log.stackTrace))
                lineCost += CountLines(log.stackTrace);

            if (linesUsed + lineCost > visibleLines && logical != _windowTop)
                break;

            linesUsed += lineCost;
            lastLogicalShown = logical;

            if (logical == _selected)
                AppendSelected(ref log);
            else
                AppendNormal(ref log);
        }

        if (_selected > lastLogicalShown)
        {
            _windowTop = Mathf.Min(_windowTop + 1, _selected);
            logDisplay.SetText(_logsb);
            _dirty = true;
            return;
        }

        logDisplay.SetText(_logsb);
        _dirty = false;
    }

    private void AppendNormal(ref MunkieLog log)
    {
        _logsb.Append(ColorFor(log.type)).Append(log.message).Append("</color>\n");
    }

    private void AppendSelected(ref MunkieLog log)
    {
        _logsb.Append("<mark=#3355AA55> ").Append(ColorFor(log.type))
           .Append(log.message).Append("</color> </mark>\n");

        if (log.isExpanded && !string.IsNullOrEmpty(log.stackTrace))
        {
            _logsb.Append("<color=#999999>").Append(log.stackTrace).Append("</color>\n");
        }
    }

    private static string ColorFor(LogType type) => type switch
    {
        LogType.Error or LogType.Exception => "<color=#FF5555>",
        LogType.Warning => "<color=#FFD866>",
        _ => "<color=#DDDDDD>",
    };

    private static int CountLines(string s)
    {
        int lines = 1;
        for (int i = 0; i < s.Length; i++)
            if (s[i] == '\n') lines++;
        return lines;
    }

    private int LogicalToPhysical(int logical) => (_writeIndex - _count + logical + capacity) % capacity;

    public struct MunkieLog
    {
        public string message;
        public string stackTrace;
        public LogType type;
        public bool isExpanded;

        public MunkieLog(string message, string stackTrace, LogType type)
        {
            this.message = message;
            this.stackTrace = stackTrace;
            this.type = type;
            this.isExpanded = false;
        }
    }
}
