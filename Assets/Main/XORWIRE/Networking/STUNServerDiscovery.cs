using System;
using System.Buffers.Binary;

using System.Net;
using System.Net.Sockets;

using System.Security.Cryptography;

using System.Threading;

using Cysharp.Threading.Tasks;

using UnityEngine;

namespace Xorwire.Network
{
    public class STUNServerDiscovery : MonoBehaviour
    {
        public static STUNServerDiscovery Singleton { get; private set; }

        private const int TimeoutMs = 1000;
        private const uint MagicCookie = 0x2112A442;
        private const long AcceptableRttMs = 150;
        private const double CacheLifetimeSeconds = 60;

        private readonly SemaphoreSlim gate = new(1, 1);
        private readonly CancellationTokenSource lifetimeCts = new();

        private (string addr, long rtt) cachedBest;
        private double cacheTimestamp = double.NegativeInfinity;

        private void Awake()
        {
            if (Singleton != null && Singleton != this)
            {
                Destroy(gameObject);
                return;
            }

            Singleton = this;
        }

        private void OnDestroy()
        {
            lifetimeCts.Cancel();
            lifetimeCts.Dispose();

            if (Singleton == this)
                Singleton = null;
        }

        public async UniTask<(string addr, long rtt)> GetBestServer(CancellationToken ct = default)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return (PriorityServers[0].Address, -1);
#else
            if (cachedBest.addr != null && Time.unscaledTimeAsDouble - cacheTimestamp < CacheLifetimeSeconds)
                return cachedBest;

            await gate.WaitAsync(ct);
            try
            {
                if (cachedBest.addr != null && Time.unscaledTimeAsDouble - cacheTimestamp < CacheLifetimeSeconds)
                    return cachedBest;

                using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, lifetimeCts.Token);

                (string addr, long rtt) best = await ProbeBatch(PriorityServers, linked.Token);

                if (best.rtt < 0 || best.rtt > AcceptableRttMs)
                {
                    (string addr, long rtt) fallback = await ProbeBatch(FallbackServers, linked.Token);
                    if (fallback.rtt >= 0 && (best.rtt < 0 || fallback.rtt < best.rtt))
                        best = fallback;
                }

                if (best.rtt < 0)
                {
                    Debug.LogWarning("STUN discovery found no reachable server. Falling back to Google STUN.");
                    best = (PriorityServers[0].Address, -1);
                }

                cachedBest = best;
                cacheTimestamp = Time.unscaledTimeAsDouble;
                return best;
            }
            finally
            {
                gate.Release();
            }
#endif
        }

        private static async UniTask<(string addr, long rtt)> ProbeBatch(ServerEntry[] servers, CancellationToken ct)
        {
            var tasks = new UniTask<(string addr, long rtt)>[servers.Length];
            for (int i = 0; i < servers.Length; i++)
                tasks[i] = Ping(servers[i], ct);

            (string addr, long rtt)[] results = await UniTask.WhenAll(tasks);

            (string addr, long rtt) best = (null, -1);
            for (int i = 0; i < results.Length; i++)
            {
                if (results[i].rtt >= 0 && (best.rtt < 0 || results[i].rtt < best.rtt))
                    best = results[i];
            }
            return best;
        }

        private static async UniTask<(string addr, long rtt)> Ping(ServerEntry server, CancellationToken ct)
        {
            IPAddress ip = null;
            try
            {
                IPAddress[] addresses = await Dns.GetHostAddressesAsync(server.Host);
                for (int i = 0; i < addresses.Length; i++)
                {
                    if (addresses[i].AddressFamily == AddressFamily.InterNetwork)
                    {
                        ip = addresses[i];
                        break;
                    }
                }
                if (ip == null) return (server.Address, -1);
            }
            catch
            {
                return (server.Address, -1);
            }

            byte[] request = new byte[20];
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(0, 2), 0x0001);
            BinaryPrimitives.WriteUInt32BigEndian(request.AsSpan(4, 4), MagicCookie);
            RandomNumberGenerator.Fill(request.AsSpan(8, 12));

            using var udp = new UdpClient(AddressFamily.InterNetwork);

            try
            {
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                await udp.SendAsync(request, request.Length, new IPEndPoint(ip, server.Port));

                var (received, result) = await UniTask.WhenAny(
                    udp.ReceiveAsync().AsUniTask(),
                    UniTask.Delay(TimeoutMs, DelayType.Realtime, cancellationToken: ct));

                stopwatch.Stop();

                if (!received || !IsBindingSuccessResponse(result.Buffer, request))
                    return (server.Address, -1);

                return (server.Address, stopwatch.ElapsedMilliseconds);
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException or OperationCanceledException)
            {
                return (server.Address, -1);
            }
        }

        private static bool IsBindingSuccessResponse(byte[] response, byte[] request)
        {
            if (response.Length < 20) return false;
            if (BinaryPrimitives.ReadUInt16BigEndian(response.AsSpan(0, 2)) != 0x0101) return false;
            if (BinaryPrimitives.ReadUInt32BigEndian(response.AsSpan(4, 4)) != MagicCookie) return false;
            return response.AsSpan(8, 12).SequenceEqual(request.AsSpan(8, 12));
        }

        private readonly struct ServerEntry
        {
            public readonly string Address;
            public readonly string Host;
            public readonly ushort Port;

            public ServerEntry(string address)
            {
                Address = address;
                int separator = address.LastIndexOf(':');
                Host = address.Substring(0, separator);
                Port = ushort.Parse(address.Substring(separator + 1));
            }
        }

        private static ServerEntry[] Parse(params string[] addresses)
        {
            var entries = new ServerEntry[addresses.Length];
            for (int i = 0; i < addresses.Length; i++)
                entries[i] = new ServerEntry(addresses[i]);
            return entries;
        }

        private static readonly ServerEntry[] PriorityServers = Parse(
            "stun.l.google.com:19302",
            "stun1.l.google.com:19302",
            "stun2.l.google.com:19302",
            "stun3.l.google.com:19302",
            "stun4.l.google.com:19302",
            "stun.ekiga.net:3478",
            "stun.linphone.org:3478");

        private static readonly ServerEntry[] FallbackServers = Parse(
            "stun.12voip.com:3478",
            "stun.1und1.de:3478",
            "stun.3cx.com:3478",
            "stun.aa.net.uk:3478",
            "stun.acrobits.cz:3478",
            "stun.actionvoip.com:3478",
            "stun.annatel.net:3478",
            "stun.antisip.com:3478",
            "stun.avigora.fr:3478",
            "stun.cablenet-as.net:3478",
            "stun.callromania.ro:3478",
            "stun.commpeak.com:3478",
            "stun.cope.es:3478",
            "stun.counterpath.com:3478",
            "stun.counterpath.net:3478",
            "stun.dcalling.de:3478",
            "stun.dus.net:3478",
            "stun.easyvoip.com:3478",
            "stun.epygi.com:3478",
            "stun.faktortel.com.au:3478",
            "stun.freeswitch.org:3478",
            "stun.gmx.de:3478",
            "stun.gmx.net:3478",
            "stun.halonet.pl:3478",
            "stun.internetcalls.com:3478",
            "stun.intervoip.com:3478",
            "stun.ipshka.com:3478",
            "stun.it1.hr:3478",
            "stun.liveo.fr:3478",
            "stun.myvoiptraffic.com:3478",
            "stun.netgsm.com.tr:3478",
            "stun.nfon.net:3478",
            "stun.ooma.com:3478",
            "stun.pjsip.org:3478",
            "stun.schlund.de:3478",
            "stun.sigmavoip.com:3478",
            "stun.sip.us:3478",
            "stun.sipgate.net:10000",
            "stun.sipgate.net:3478",
            "stun.siplogin.de:3478",
            "stun.siptraffic.com:3478",
            "stun.sma.de:3478",
            "stun.solcon.nl:3478",
            "stun.solnet.ch:3478",
            "stun.sonetel.com:3478",
            "stun.sonetel.net:3478",
            "stun.srce.hr:3478",
            "stun.t-online.de:3478",
            "stun.tel.lu:3478",
            "stun.telbo.com:3478",
            "stun.tng.de:3478",
            "stun.twt.it:3478",
            "stun.uls.co.za:3478",
            "stun.usfamily.net:3478",
            "stun.vivox.com:3478",
            "stun.vo.lu:3478",
            "stun.voip.aebc.com:3478",
            "stun.voip.blackberry.com:3478",
            "stun.voip.eutelia.it:3478",
            "stun.voipbuster.com:3478",
            "stun.voipcheap.com:3478",
            "stun.voipgate.com:3478",
            "stun.voipinfocenter.com:3478",
            "stun.voipplanet.nl:3478",
            "stun.voippro.com:3478",
            "stun.voipstunt.com:3478",
            "stun.voipwise.com:3478",
            "stun.voipzoom.com:3478",
            "stun.voys.nl:3478",
            "stun.voztele.com:3478",
            "stun.zadarma.com:3478",
            "stun1.faktortel.com.au:3478");
    }
}