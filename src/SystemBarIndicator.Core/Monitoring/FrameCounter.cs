using System;
using System.Threading;

namespace SystemBarIndicator.Monitoring
{
    /// <summary>
    /// Frame rate from a stream of frame timestamps, one per presented frame — the app feeds it
    /// the present events Windows reports through ETW, PresentMon-style. Any monotonic clock
    /// works, as long as <c>now</c> and the recorded timestamps come from the same one.
    ///
    /// The newest timestamps live in a fixed ring, so nothing is allocated after construction.
    /// Every member is thread-safe: frames are recorded on the ETW thread while the bar reads the
    /// rate once per tick. With one writer and one reader a plain lock is uncontended.
    /// </summary>
    public sealed class FrameCounter
    {
        private readonly Lock _lock = new();
        private readonly long _ticksPerSecond;

        // Timestamps in ascending order: the oldest at _start, wrapping around the array's end.
        private readonly long[] _frames;
        private int _start;
        private int _count;

        /// <param name="ticksPerSecond">Frequency of the timestamps' clock (for QPC: Stopwatch.Frequency).</param>
        /// <param name="capacity">
        /// How many of the newest frames are kept. It has to cover the window at the highest frame
        /// rate worth measuring: 4096 is a one-second window up to 4096 fps.
        /// </param>
        public FrameCounter(long ticksPerSecond, int capacity = 4096)
        {
            if (ticksPerSecond <= 0)
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond), ticksPerSecond, "The tick frequency must be positive.");
            if (capacity < 2)
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "At least two frames are needed to measure a rate.");

            _ticksPerSecond = ticksPerSecond;
            _frames = new long[capacity];
        }

        /// <summary>
        /// Records one presented frame. A frame that arrives after newer ones is slotted into its
        /// place instead of being dropped: ETW buffers events per processor, so when the game's
        /// render thread hops between processors, one buffer can be handed over before another
        /// that holds older frames — dropping those would undercount. Only a frame older than
        /// everything a full ring holds is dropped, as it would be the next to go anyway.
        /// </summary>
        public void Record(long timestamp)
        {
            lock (_lock)
            {
                if (_count == _frames.Length)
                {
                    if (timestamp < _frames[_start])
                        return;

                    // The oldest frame makes room.
                    _start = _start + 1 == _frames.Length ? 0 : _start + 1;
                    _count--;
                }

                // Append, then move back past any newer frames (one insertion-sort step). Frames
                // that arrive in order — the normal case — do not move at all.
                int i = _count;
                while (i > 0)
                {
                    long previous = _frames[Slot(i - 1)];
                    if (previous <= timestamp)
                        break;
                    _frames[Slot(i)] = previous;
                    i--;
                }
                _frames[Slot(i)] = timestamp;
                _count++;
            }
        }

        /// <summary>Forgets every frame, e.g. when a different application starts presenting.</summary>
        public void Reset()
        {
            lock (_lock)
            {
                _start = 0;
                _count = 0;
            }
        }

        /// <summary>
        /// Frames per second over the frames within <paramref name="windowSeconds"/> of the NEWEST
        /// frame: (frames - 1) / (newest - oldest). The window hangs off the newest frame, not off
        /// <paramref name="now"/>, because ETW hands events over in batches, a flush interval late:
        /// a window ending at now would catch only part of them.
        /// 0 when there is nothing to measure: no frame newer than <paramref name="staleSeconds"/>
        /// before now (nothing presents any more), or fewer than two frames in the window.
        /// </summary>
        /// <param name="now">The current time, on the clock of the recorded timestamps.</param>
        /// <param name="windowSeconds">How far back from the newest frame to count. Positive.</param>
        /// <param name="staleSeconds">How old the newest frame may be before the rate reads 0. Not negative.</param>
        public float Fps(long now, double windowSeconds = 1.0, double staleSeconds = 2.0)
        {
            // Negated comparisons, so that NaN is rejected as well.
            if (!(windowSeconds > 0.0))
                throw new ArgumentOutOfRangeException(nameof(windowSeconds), windowSeconds, "The window must be positive.");
            if (!(staleSeconds >= 0.0))
                throw new ArgumentOutOfRangeException(nameof(staleSeconds), staleSeconds, "The stale limit must not be negative.");

            lock (_lock)
            {
                if (_count == 0)
                    return 0f;

                long newest = _frames[Slot(_count - 1)];
                if (now - newest > staleSeconds * _ticksPerSecond)
                    return 0f;

                double window = windowSeconds * _ticksPerSecond;
                long oldest = newest;
                int inWindow = 1;
                for (int i = _count - 2; i >= 0; i--)
                {
                    long timestamp = _frames[Slot(i)];
                    if (newest - timestamp > window)
                        break;
                    oldest = timestamp;
                    inWindow++;
                }

                // A single frame, or frames sharing one timestamp, span no time to divide by.
                long span = newest - oldest;
                if (inWindow < 2 || span <= 0)
                    return 0f;

                return (float)((inWindow - 1) * (double)_ticksPerSecond / span);
            }
        }

        /// <summary>Array index of the <paramref name="logical"/>-th oldest frame (0 = the oldest).</summary>
        private int Slot(int logical)
        {
            // _start + logical, wrapped around — in a form that cannot overflow for any ring size.
            int untilEnd = _frames.Length - _start;
            return logical < untilEnd ? _start + logical : logical - untilEnd;
        }
    }
}
