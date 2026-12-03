using System;

namespace WFAS.Runtime
{
    // Presentation only; cancellation checkpoints must run independently.
    // Use nonnegative elapsed milliseconds from a single monotonic stopwatch.
    public sealed class ProgressCadence
    {
        private readonly long intervalMs;
        private long last;
        public ProgressCadence(long intervalMs = 100)
        {
            if (intervalMs <= 0) throw new ArgumentOutOfRangeException(nameof(intervalMs));
            this.intervalMs = intervalMs;
        }
        public void Reset(long now)
        {
            if (now < 0) throw new ArgumentOutOfRangeException(nameof(now));
            last = now;
        }
        public bool ShouldPublish(long now)
        {
            if (now < last) throw new ArgumentOutOfRangeException(nameof(now));
            if (now - last < intervalMs) return false;
            last = now;
            return true;
        }
    }
}
