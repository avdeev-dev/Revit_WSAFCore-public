using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace WFAS.Runtime
{
    // Single owner thread, one modal scope. Use immutable keys and scalar snapshots;
    // never transfer cached Revit API objects to workers. Clear when inputs change.
    public sealed class DialogMemo<TKey, TValue> : IDisposable
    {
        private readonly Dictionary<TKey, TValue> entries;
        private bool disposed;
        public long Hits { get; private set; }
        public long Misses { get; private set; }
        public long ElapsedMs { get; private set; }

        public DialogMemo(IEqualityComparer<TKey> comparer = null)
        {
            entries = new Dictionary<TKey, TValue>(comparer);
        }

        public TValue Get(TKey key, Func<TValue> factory)
        {
            EnsureOpen();
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            if (entries.TryGetValue(key, out var value)) { Hits++; return value; }
            Misses++;
            var timer = Stopwatch.StartNew();
            try
            {
                value = factory();
                EnsureOpen();
                entries.Add(key, value);
                return value;
            }
            finally { ElapsedMs += timer.ElapsedMilliseconds; }
        }

        // Counters remain cumulative for diagnostics. Factories must not reenter this cache.
        public void Clear() { EnsureOpen(); entries.Clear(); }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            entries.Clear();
        }
        private void EnsureOpen()
        {
            if (disposed) throw new ObjectDisposedException(nameof(DialogMemo<TKey, TValue>));
        }
    }
}
