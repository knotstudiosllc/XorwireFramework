using System;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using Unity.Profiling;

using Debug = UnityEngine.Debug;

namespace Xorwire.Diagnostics
{
    public sealed class XWDebugWatch
    {
        private static readonly List<XWDebugWatch> s_All = new List<XWDebugWatch>();
        private static readonly Dictionary<string, XWDebugWatch> s_ByName = new Dictionary<string, XWDebugWatch>();
        private static readonly double s_TicksToMs = 1000.0 / Stopwatch.Frequency;

        public readonly string Name;

        private readonly ProfilerMarker _marker;
        int _count;
        long _totalTicks;
        long _maxTicks;
        long _lastTicks;

        private XWDebugWatch(string name)
        {
            Name = name;
            _marker = new ProfilerMarker(name);
        }

        public static XWDebugWatch Get(string name)
        {
            lock (s_All)
            {
                if (!s_ByName.TryGetValue(name, out var watch))
                {
                    watch = new XWDebugWatch(name);
                    s_ByName.Add(name, watch);
                    s_All.Add(watch);
                }
                return watch;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Scope Auto(string name) => Get(name).Auto();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Scope AutoAsync(string name) => Get(name).AutoAsync();

        public int Count => _count;
        public double LastMs => Interlocked.Read(ref _lastTicks) * s_TicksToMs;
        public double MaxMs => Interlocked.Read(ref _maxTicks) * s_TicksToMs;
        public double AverageMs => _count == 0 ? 0 : Interlocked.Read(ref _totalTicks) * s_TicksToMs / _count;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Scope Auto()
        {
            _marker.Begin();
            return new Scope(this, Stopwatch.GetTimestamp(), true);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Scope AutoAsync()
        {
            return new Scope(this, Stopwatch.GetTimestamp(), false);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Stop(long startTimestamp, bool usesMarker)
        {
            long elapsed = Stopwatch.GetTimestamp() - startTimestamp;
            if (usesMarker) _marker.End();
            Interlocked.Increment(ref _count);
            Interlocked.Add(ref _totalTicks, elapsed);
            Interlocked.Exchange(ref _lastTicks, elapsed);
            long current = Interlocked.Read(ref _maxTicks);
            while (elapsed > current)
            {
                long observed = Interlocked.CompareExchange(ref _maxTicks, elapsed, current);
                if (observed == current) break;
                current = observed;
            }
        }

        public void Reset()
        {
            Interlocked.Exchange(ref _count, 0);
            Interlocked.Exchange(ref _totalTicks, 0);
            Interlocked.Exchange(ref _maxTicks, 0);
            Interlocked.Exchange(ref _lastTicks, 0);
        }

        public void Log()
        {
            Debug.Log($"[DebugWatch] {Name} took {LastMs:F3}ms");
        }

        public static void Log(string name) => Get(name).Log();

        public static void LogAll(bool resetAfter = true)
        {
            var sb = new StringBuilder("[DebugWatch]\n");
            lock (s_All)
            {
                foreach (var w in s_All)
                {
                    if (w._count == 0) continue;
                    sb.Append(w.Name)
                      .Append("  n=").Append(w._count)
                      .Append("  avg=").Append(w.AverageMs.ToString("F3"))
                      .Append("ms  max=").Append(w.MaxMs.ToString("F3"))
                      .Append("ms  last=").Append(w.LastMs.ToString("F3"))
                      .Append("ms\n");
                    if (resetAfter) w.Reset();
                }
            }
            Debug.Log(sb.ToString());
        }

        public static void ResetAll()
        {
            lock (s_All)
            {
                foreach (var w in s_All) w.Reset();
            }
        }

        public readonly struct Scope : IDisposable
        {
            readonly XWDebugWatch _owner;
            readonly long _start;
            readonly bool _usesMarker;

            internal Scope(XWDebugWatch owner, long start, bool usesMarker)
            {
                _owner = owner;
                _start = start;
                _usesMarker = usesMarker;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Dispose() => _owner?.Stop(_start, _usesMarker);
        }
    }
}
