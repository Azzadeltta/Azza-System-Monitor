using System;
using System.Threading;
using System.Threading.Tasks;
using SystemBarIndicator.Monitoring;
using Xunit;

namespace SystemBarIndicator.Tests
{
    public class FrameCounterTests
    {
        // The QPC frequency of current Windows versions; any positive tick rate works the same.
        private const long Qpc = 10_000_000;

        // Millisecond ticks keep the hand-written timestamps readable.
        private const long Ms = 1_000;

        /// <summary>Timestamp of frame <paramref name="frame"/> of a steady stream starting at 0.</summary>
        private static long At(int frame, double fps, long ticksPerSecond = Qpc) =>
            (long)Math.Round(frame * (double)ticksPerSecond / fps);

        /// <summary>Records <paramref name="count"/> frames at a steady rate; returns the newest timestamp.</summary>
        private static long RecordSteady(FrameCounter counter, double fps, int count, long start = 0)
        {
            long newest = start;
            for (int i = 0; i < count; i++)
            {
                newest = start + At(i, fps);
                counter.Record(newest);
            }
            return newest;
        }

        private static void AssertFps(double expected, float actual) =>
            Assert.InRange(actual, (float)(expected - 0.01), (float)(expected + 0.01));

        [Theory]
        [InlineData(60)]
        [InlineData(144)]
        [InlineData(240)]
        public void Fps_SteadyRate_IsMeasured(int rate)
        {
            var counter = new FrameCounter(Qpc);
            long newest = RecordSteady(counter, rate, count: 3 * rate);

            AssertFps(rate, counter.Fps(now: newest));
        }

        [Fact]
        public void Fps_WindowEndsAtTheNewestFrame_NotAtNow()
        {
            // ETW hands events over in batches, a flush interval late: when the bar asks, the
            // newest frame can be well over a second old. A window ending at "now" would hold
            // no frames at all here.
            var counter = new FrameCounter(Qpc);
            long newest = RecordSteady(counter, 60, count: 121);

            AssertFps(60, counter.Fps(now: newest + Qpc * 3 / 2));
        }

        [Fact]
        public void Fps_FrameExactlyOneWindowBeforeTheNewest_IsCounted()
        {
            var counter = new FrameCounter(Ms);
            counter.Record(1000);
            counter.Record(2000);

            Assert.Equal(1f, counter.Fps(now: 2000));
        }

        [Fact]
        public void Fps_FrameJustOutsideTheWindow_IsNot()
        {
            var counter = new FrameCounter(Ms);
            counter.Record(999);
            counter.Record(2000);

            Assert.Equal(0f, counter.Fps(now: 2000)); // one frame left in the window: no rate
        }

        [Theory]
        [InlineData(1.0, 15.0)]   // 5 frames at 10 fps, then 11 at 20 fps: 15 intervals in 1 s
        [InlineData(0.5, 20.0)]   // only the 20 fps half
        public void Fps_CountsOnlyFramesInsideTheWindow(double windowSeconds, double expected)
        {
            var counter = new FrameCounter(Ms);
            for (long t = 0; t < 5; t++)
                counter.Record(t);                 // an old burst, outside either window
            for (long t = 2000; t < 2500; t += 100)
                counter.Record(t);                 // 10 fps
            for (long t = 2500; t <= 3000; t += 50)
                counter.Record(t);                 // then 20 fps

            AssertFps(expected, counter.Fps(now: 3000, windowSeconds: windowSeconds));
        }

        [Fact]
        public void Fps_NewestFrameOlderThanTheStaleLimit_ReadsZero()
        {
            var counter = new FrameCounter(Ms);
            for (long t = 0; t <= 1000; t += 100)
                counter.Record(t);                 // 10 fps, the newest at 1000

            AssertFps(10, counter.Fps(now: 3000));                          // exactly 2 s: not older yet
            Assert.Equal(0f, counter.Fps(now: 3001));                       // nothing presents any more
            Assert.Equal(0f, counter.Fps(now: 1400, staleSeconds: 0.25));
            AssertFps(10, counter.Fps(now: 1200, staleSeconds: 0.25));
        }

        [Fact]
        public void Fps_WithoutTwoFrames_ReadsZero()
        {
            var counter = new FrameCounter(Qpc);
            Assert.Equal(0f, counter.Fps(now: 0));

            counter.Record(5 * Qpc);
            Assert.Equal(0f, counter.Fps(now: 5 * Qpc));
        }

        [Fact]
        public void Fps_FramesSharingOneTimestamp_ReadZero()
        {
            // No time between them: no rate, and no division by zero either.
            var counter = new FrameCounter(Ms);
            for (int i = 0; i < 3; i++)
                counter.Record(1000);

            Assert.Equal(0f, counter.Fps(now: 1000));
        }

        [Fact]
        public void Reset_ForgetsEveryFrame()
        {
            var counter = new FrameCounter(Qpc);
            long newest = RecordSteady(counter, 144, count: 300, start: 100 * Qpc);

            counter.Reset();
            Assert.Equal(0f, counter.Fps(now: newest));

            // A new stream is measured on its own — even one whose timestamps lie before the old
            // frames, which would otherwise still count as the newest.
            newest = RecordSteady(counter, 60, count: 121);
            AssertFps(60, counter.Fps(now: newest));
        }

        [Fact]
        public void Fps_MoreFramesThanCapacity_KeepsTheRate()
        {
            // Sixteen frames cover far less than the one-second window; the rate still comes out right.
            var counter = new FrameCounter(Qpc, capacity: 16);
            long newest = RecordSteady(counter, 144, count: 1_000);

            AssertFps(144, counter.Fps(now: newest));
        }

        [Fact]
        public void Fps_RingOverflow_EvictsTheOldestFrames()
        {
            var counter = new FrameCounter(Ms, capacity: 8);
            for (long t = 0; t < 5000; t += 100)
                counter.Record(t);                 // 50 frames at 10 fps
            for (long t = 5000; t < 5080; t += 10)
                counter.Record(t);                 // then 8 frames at 100 fps fill the ring

            // Had the 10 fps frames within the window stayed, the rate would read 16.5.
            AssertFps(100, counter.Fps(now: 5070));
        }

        [Fact]
        public void Record_FramesDeliveredOutOfOrder_AreSlottedIntoPlace()
        {
            // ETW buffers events per processor: when the render thread hops between processors,
            // one buffer can be handed over before another that holds older frames. Two seconds
            // at 60 fps, delivered as all the even frames and then all the odd ones.
            var counter = new FrameCounter(Qpc);
            const int frames = 121;
            for (int i = 0; i < frames; i += 2)
                counter.Record(At(i, 60));
            for (int i = 1; i < frames; i += 2)
                counter.Record(At(i, 60));

            // Dropping the late half would read 30.
            AssertFps(60, counter.Fps(now: At(frames - 1, 60)));
        }

        [Fact]
        public void Record_LateFrame_IsCountedButDoesNotBecomeTheNewest()
        {
            var counter = new FrameCounter(Ms);
            for (long t = 0; t <= 1000; t += 100)
                counter.Record(t);                 // 10 fps, the newest at 1000
            counter.Record(50);                    // arrives last, belongs between 0 and 100

            // Counted: 12 frames over the same second.
            AssertFps(11, counter.Fps(now: 1000));
            // The stale limit still runs from the frame at 1000 — taking the last arrival for
            // the newest frame would read 0 here already.
            AssertFps(11, counter.Fps(now: 2900));
            Assert.Equal(0f, counter.Fps(now: 3001));
        }

        [Fact]
        public void Record_FrameOlderThanAFullRing_IsDropped()
        {
            var counter = new FrameCounter(Ms, capacity: 4);
            foreach (long t in new long[] { 1000, 1100, 1200, 1300 })
                counter.Record(t);

            counter.Record(500);                   // older than everything kept: next to go anyway

            // Had it pushed out the frame at 1000: 3 intervals over 800 ms, 3.75 fps.
            AssertFps(10, counter.Fps(now: 1300));
        }

        [Fact]
        public void Constructor_AcceptsTheMinimumCapacity()
        {
            var counter = new FrameCounter(Ms, capacity: 2);
            counter.Record(0);
            counter.Record(100);
            counter.Record(200);

            AssertFps(10, counter.Fps(now: 200));
        }

        [Theory]
        [InlineData(0L, 4096)]
        [InlineData(-1L, 4096)]
        [InlineData(1000L, 1)]
        [InlineData(1000L, 0)]
        [InlineData(1000L, -1)]
        public void Constructor_RejectsInvalidArgs(long ticksPerSecond, int capacity)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FrameCounter(ticksPerSecond, capacity));
        }

        [Theory]
        [InlineData(0.0, 2.0)]
        [InlineData(-1.0, 2.0)]
        [InlineData(double.NaN, 2.0)]
        [InlineData(1.0, -1.0)]
        [InlineData(1.0, double.NaN)]
        public void Fps_RejectsInvalidWindowOrStaleLimit(double windowSeconds, double staleSeconds)
        {
            var counter = new FrameCounter(Ms);
            Assert.Throws<ArgumentOutOfRangeException>(() => counter.Fps(0, windowSeconds, staleSeconds));
        }

        [Fact]
        public async Task ConcurrentRecordFpsAndReset_KeepTheStateConsistent()
        {
            // The ETW thread records while the UI thread reads and, now and then, resets. The
            // stream is a steady 100 fps in order, so every consistent snapshot reads either 0
            // (fewer than two frames since a reset) or exactly 100: anything else would be a
            // torn read of the ring.
            const long interval = Qpc / 100;
            const int frames = 200_000;
            var counter = new FrameCounter(Qpc, capacity: 256);
            int writerDone = 0;

            Task writer = Task.Run(() =>
            {
                for (int i = 0; i < frames; i++)
                    counter.Record(i * interval);
                Volatile.Write(ref writerDone, 1);
            });

            Task reader = Task.Run(() =>
            {
                for (int reads = 1; Volatile.Read(ref writerDone) == 0 || reads <= 1_000; reads++)
                {
                    float fps = counter.Fps(now: 0, staleSeconds: double.PositiveInfinity);
                    if (fps != 0f)
                        AssertFps(100, fps);
                    if (reads % 101 == 0)
                        counter.Reset();
                }
            });

            await Task.WhenAll(writer, reader);

            // Still sound afterwards.
            counter.Reset();
            long newest = RecordSteady(counter, 100, count: 101, start: frames * interval);
            AssertFps(100, counter.Fps(now: newest));
        }
    }
}
