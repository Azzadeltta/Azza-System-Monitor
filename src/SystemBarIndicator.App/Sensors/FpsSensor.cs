using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using SystemBarIndicator.Monitoring;

namespace SystemBarIndicator.Sensors
{
    /// <summary>
    /// Frames per second of one process (the foreground app), measured the way Intel PresentMon
    /// measures it: from the present events Windows itself writes to ETW, read by a real-time
    /// session from outside the game. Nothing is injected or hooked, and no handle is opened to the
    /// game or to any other process. The only per-process value used is EVENT_HEADER.ProcessId, so
    /// an anti-cheat has nothing to object to. An ETW session needs administrator rights (or
    /// Performance Log Users). Without them <see cref="Available"/> is false as soon as the
    /// constructor returns, one line is logged, and that is all.
    ///
    /// <para><b>Events.</b> Ids, keywords and payloads follow PresentMon's PresentData sources
    /// (ETW/Microsoft_Windows_*.h, EnableProvidersListing in PresentMonTraceSession.cpp, the
    /// handlers in PresentMonTraceConsumer.cpp) and were checked against the manifests installed on
    /// Windows 11 with TdhGetManifestEventInformation:</para>
    /// <list type="bullet">
    /// <item>Microsoft-Windows-DXGI: Present::Start/Stop (42/43) and PresentMultiplaneOverlay::
    /// Start/Stop (55/56). These are every IDXGISwapChain present: Direct3D 10, 11 and 12, plus
    /// Vulkan/OpenGL drivers that present through a DXGI swap chain (NVIDIA's "layered on DXGI"
    /// mode).</item>
    /// <item>Microsoft-Windows-D3D9: Present::Start/Stop (1/2), for Direct3D 9 and 9Ex (WPF
    /// included).</item>
    /// <item>Microsoft-Windows-DxgKrnl: PresentHistory::Start (171) and PresentHistoryDetailed::Start
    /// (215). These are the kernel side of every windowed, borderless or independent-flip present,
    /// whatever the API, and the only present events that Vulkan, OpenGL, DXVK and DirectDraw
    /// produce. Model D3DKMT_PM_REDIRECTED_GDI (1) and D3DKMT_PM_REDIRECTED_COMPOSITION (7) are
    /// skipped as non-frames, as in PresentMon's HandleDXGKEvent and HandleDxgkPresentHistory. The
    /// process is the header's ProcessId, also as in PresentMon (FindOrCreatePresent), i.e. the
    /// presenting thread's process. The payload carries no process id.</item>
    /// </list>
    /// <para>A runtime present is counted the way PresentMon's RuntimePresentStart and
    /// RuntimePresentStop count it. Start and Stop are paired by thread (a Present call begins and
    /// ends on one thread). A present that carries DXGI_PRESENT_TEST is skipped, because it presents
    /// nothing. Its Flags field follows a pointer whose size is the game's bitness, so the offset is
    /// 8 or 4 per the header's 64-/32-bit flag; when neither flag is set the present is counted
    /// rather than risk dropping real frames. A present whose Stop reports a failed HRESULT is also
    /// dropped (e.g. a DO_NOT_WAIT present that returned WAS_STILL_DRAWING). The frame time is the
    /// Start time. Occluded presents return success codes and still count, like PresentMon's
    /// discarded presents.</para>
    ///
    /// <para><b>No double counting.</b> A Direct3D present is seen twice: once from the runtime and
    /// once from DxgKrnl. PresentMon merges the two per present by thread (FindOrCreatePresent: the
    /// kernel event joins the in-flight runtime present and makes a new "Runtime: Other" present only
    /// when there is none). Here the two sources go to separate counters that are never added. The
    /// runtime rate is used whenever the target completed a DXGI or D3D9 present within the stale
    /// span, and the DxgKrnl rate only when it did not. The two DxgKrnl ids are also counted apart
    /// and the larger rate wins. PresentMon feeds both through one handler, which only works if each
    /// present writes one of them, and max() stays exact even if a present ever wrote both.</para>
    ///
    /// <para><b>Event volume.</b> Every provider is enabled with an event-id filter
    /// (EVENT_FILTER_TYPE_EVENT_ID), so only the events above reach the session. Keywords are
    /// PresentMon's: DXGI and D3D9 use 0x8000000000000002 (Events plus the Analytic channel bit).
    /// DxgKrnl uses Base|Present (0x8000001) on Windows 11 and Base (0x1) before it, where these
    /// events lack the Present keyword (PresentMon's PatchPreWin11Keyword). On Windows 10 the kernel
    /// therefore writes its other Base events as well, and the id filter discards them, as it does
    /// for PresentMon. The level is 1: every event used is LogAlways (level 0), so they all pass, and
    /// DxgKrnl's level-4 Blit events under the same keywords are not written at all. Per frame, a
    /// Direct3D game produces two runtime events (Start, Stop) plus one DxgKrnl event (none in
    /// exclusive fullscreen), and a Vulkan or OpenGL game one DxgKrnl event. Every other presenting
    /// process on the machine (browser, video, a GDI repaint) adds the same. The callback drops those
    /// after reading one header field.</para>
    ///
    /// <para><b>Not covered.</b> Exclusive-fullscreen (legacy flip) Vulkan or OpenGL writes no
    /// PresentHistory event. PresentMon sees it only through its display tracking (Flip events, which
    /// DWM also fires on every composed frame), so such a game shows no FPS rather than a wrong one. A
    /// process presenting to several swap chains gets their sum.</para>
    ///
    /// <para><b>Session.</b> A real-time session named <see cref="SessionNamePrefix"/> plus the
    /// Windows logon-session id, so two users on one PC do not stop each other's. Sessions outlive a
    /// killed process and the system allows only a few dozen, so a leftover with our name is stopped
    /// before starting (and once more if StartTrace still reports ERROR_ALREADY_EXISTS). Dispose,
    /// also hooked to ProcessExit, stops ours. The clock is QPC (Wnode.ClientContext = 1), read raw
    /// with PROCESS_TRACE_MODE_RAW_TIMESTAMP, the same clock as Stopwatch; without that flag
    /// ProcessTrace would convert TimeStamp to FILETIME. There are 4 to 16 buffers of 16 KB in one
    /// shared chain (NO_PER_PROCESSOR_BUFFERING): the event rate is low, memory does not grow with the
    /// core count, and a thread's events arrive in order, which the Start/Stop pairing relies on.
    /// INDEPENDENT_SESSION_MODE keeps a full buffer here from failing the providers' writes to other
    /// sessions. Real-time buffers are delivered when full or flushed, and the flush timer cannot go
    /// below one second, so the session is flushed explicitly every 100 ms (EVENT_TRACE_CONTROL_FLUSH,
    /// documented for low-rate real-time sessions) to keep the count fresh.</para>
    /// </summary>
    internal sealed class FpsSensor : IDisposable
    {
        /// <summary>
        /// Every session this class starts is named this plus " &lt;logon-session id&gt;". Uninstall
        /// scripts can stop leftovers by this prefix (logman query -ets, then logman stop -ets).
        /// </summary>
        public const string SessionNamePrefix = SystemBarIndicator.Configuration.AppIdentity.Id + " FPS";

        private static readonly string SessionName = BuildSessionName();

        private const int FlushIntervalMs = 100;
        private const int StopWaitMs = 1000;
        private const int PendingSlots = 4;

        // ---- Providers, events and payload values (PresentMon PresentData/ETW/*.h) ----

        private static readonly Guid DxgiProvider = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
        private static readonly Guid D3D9Provider = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
        private static readonly Guid DxgKrnlProvider = new("802EC45A-1E99-4B83-9920-87C98277BA9D");

        // EVENT_HEADER.ProviderId is compared as two 64-bit halves, so no Guid is built per event.
        private static readonly long DxgiLow = GuidHalf(DxgiProvider, 0);
        private static readonly long DxgiHigh = GuidHalf(DxgiProvider, 8);
        private static readonly long D3D9Low = GuidHalf(D3D9Provider, 0);
        private static readonly long D3D9High = GuidHalf(D3D9Provider, 8);
        private static readonly long DxgKrnlLow = GuidHalf(DxgKrnlProvider, 0);
        private static readonly long DxgKrnlHigh = GuidHalf(DxgKrnlProvider, 8);

        private const ulong RuntimeKeyword = 0x8000000000000002;   // Events | Analytic channel
        private const ulong DxgKrnlKeywordBase = 0x1;
        private const ulong DxgKrnlKeywordPresent = 0x8000000;     // carried by these events on Windows 11+

        private const ushort DxgiPresentStart = 42;
        private const ushort DxgiPresentStop = 43;
        private const ushort DxgiPresentMultiplaneOverlayStart = 55;
        private const ushort DxgiPresentMultiplaneOverlayStop = 56;
        private const ushort D3D9PresentStart = 1;
        private const ushort D3D9PresentStop = 2;
        private const ushort DxgKrnlPresentHistoryStart = 171;
        private const ushort DxgKrnlPresentHistoryDetailedStart = 215;

        private const int DXGI_PRESENT_TEST = 0x1;
        private const int D3DKMT_PM_REDIRECTED_GDI = 1;
        private const int D3DKMT_PM_REDIRECTED_COMPOSITION = 7;

        // ---- Win32 / ETW constants (evntrace.h, evntcons.h, evntprov.h, wmistr.h) ----

        private const int ERROR_SUCCESS = 0;
        private const int ERROR_ACCESS_DENIED = 5;
        private const int ERROR_ALREADY_EXISTS = 183;
        private const int ERROR_WMI_INSTANCE_NOT_FOUND = 4201;

        private const int WNODE_FLAG_TRACED_GUID = 0x00020000;
        private const int EVENT_TRACE_CLOCK_QPC = 1;
        private const int EVENT_TRACE_REAL_TIME_MODE = 0x00000100;
        private const int EVENT_TRACE_INDEPENDENT_SESSION_MODE = 0x08000000;
        private const int EVENT_TRACE_NO_PER_PROCESSOR_BUFFERING = 0x10000000;
        private const int EVENT_TRACE_CONTROL_STOP = 1;
        private const int EVENT_TRACE_CONTROL_FLUSH = 3;

        private const int PROCESS_TRACE_MODE_REAL_TIME = 0x00000100;
        private const int PROCESS_TRACE_MODE_RAW_TIMESTAMP = 0x00001000;
        private const int PROCESS_TRACE_MODE_EVENT_RECORD = 0x10000000;
        private const long INVALID_PROCESSTRACE_HANDLE = -1;
        private const long INVALID_PROCESSTRACE_HANDLE_WOW64 = 0x00000000FFFFFFFF;

        private const int EVENT_CONTROL_CODE_ENABLE_PROVIDER = 1;
        private const byte TRACE_LEVEL_CRITICAL = 1;
        private const int ENABLE_TRACE_PARAMETERS_VERSION_2 = 2;
        private const int EVENT_ENABLE_PROPERTY_IGNORE_KEYWORD_0 = 0x00000010;
        private const uint EVENT_FILTER_TYPE_EVENT_ID = 0x80000200;
        private const int EVENT_HEADER_FLAG_32_BIT_HEADER = 0x0020;
        private const int EVENT_HEADER_FLAG_64_BIT_HEADER = 0x0040;

        // ---- 64-bit layouts, read and written by offset (the project has no unsafe code) ----

        // EVENT_TRACE_PROPERTIES: WNODE_HEADER (48 bytes) and the session fields, 120 bytes, followed
        // in the same buffer by room for the session name (and, on output, a log file name).
        private const int PropertiesStructSize = 120;
        private const int PropertiesBufferSize = PropertiesStructSize + 2 * 1024 * sizeof(char);
        private const int PropWnodeBufferSize = 0;
        private const int PropWnodeGuid = 24;
        private const int PropWnodeClientContext = 40;      // clock type
        private const int PropWnodeFlags = 44;
        private const int PropBufferSizeKb = 48;
        private const int PropMinimumBuffers = 52;
        private const int PropMaximumBuffers = 56;
        private const int PropLogFileMode = 64;
        private const int PropFlushTimer = 68;
        private const int PropLoggerNameOffset = 116;

        // EVENT_TRACE_LOGFILEW: EVENT_TRACE CurrentEvent (88 bytes) at 32, TRACE_LOGFILE_HEADER
        // (280 bytes) at 120, the callbacks after it; 448 bytes in all.
        private const int LogfileSize = 448;
        private const int LogfileLoggerName = 8;
        private const int LogfileProcessTraceMode = 28;
        private const int LogfileClockType = 120 + 272;      // LogfileHeader.ReservedFlags
        private const int LogfileEventRecordCallback = 424;

        // ENABLE_TRACE_PARAMETERS (48 bytes), then EVENT_FILTER_DESCRIPTOR (16 bytes), then
        // EVENT_FILTER_EVENT_ID { BOOLEAN FilterIn; UCHAR Reserved; USHORT Count; USHORT Events[]; }.
        private const int EnableParametersSize = 48;
        private const int FilterDescriptorSize = 16;

        // EVENT_RECORD: EVENT_HEADER (80 bytes), BufferContext, ExtendedDataCount, UserDataLength,
        // ExtendedData, UserData, UserContext.
        private const int RecordFlags = 4;
        private const int RecordThreadId = 8;
        private const int RecordProcessId = 12;
        private const int RecordTimeStamp = 16;
        private const int RecordProviderId = 24;
        private const int RecordEventId = 40;
        private const int RecordUserDataLength = 86;
        private const int RecordUserData = 96;

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate void EventRecordCallback(IntPtr eventRecord);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int StartTraceW(out long sessionHandle, string sessionName, IntPtr properties);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int ControlTraceW(long sessionHandle, string? sessionName, IntPtr properties, int controlCode);

        [DllImport("advapi32.dll", ExactSpelling = true)]
        private static extern int EnableTraceEx2(long sessionHandle, in Guid providerId, int controlCode, byte level,
            ulong matchAnyKeyword, ulong matchAllKeyword, int timeoutMs, IntPtr enableParameters);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern long OpenTraceW(IntPtr logfile);

        [DllImport("advapi32.dll", ExactSpelling = true)]
        private static extern int ProcessTrace(ref long traceHandle, int handleCount, IntPtr startTime, IntPtr endTime);

        [DllImport("advapi32.dll", ExactSpelling = true)]
        private static extern int CloseTrace(long traceHandle);

        // Runtime presents (DXGI, D3D9) and the two kernel present events, each counted on its own.
        private readonly FrameCounter _runtimeFrames = new(Stopwatch.Frequency);
        private readonly FrameCounter _historyFrames = new(Stopwatch.Frequency);
        private readonly FrameCounter _detailedFrames = new(Stopwatch.Frequency);

        // Runtime Present::Start of the target still waiting for its Stop, by presenting thread
        // (thread 0 = free slot). Guarded by _frameLock, like the switch of target, so a frame of the
        // previous target cannot land in the counters just after they were reset.
        private readonly int[] _pendingThreads = new int[PendingSlots];
        private readonly long[] _pendingStarts = new long[PendingSlots];
        private int _pendingNext;
        private readonly object _frameLock = new();

        // Guards the session and trace handles, the flush timer, the trace memory and _disposed.
        private readonly object _sessionLock = new();

        // ProcessTrace calls this through a native thunk; the field keeps the delegate alive.
        private readonly EventRecordCallback _callback;
        private readonly Thread? _worker;

        private volatile int _targetProcessId;
        private volatile bool _available = true;
        private bool _disposed;
        private bool _workerOwnsTraceMemory;
        private long _sessionHandle;
        private long _traceHandle = INVALID_PROCESSTRACE_HANDLE;
        private IntPtr _logfile;
        private IntPtr _loggerName;
        private IntPtr _flushProperties;
        private Timer? _flushTimer;
        private bool _callbackFailed;   // ETW thread only
        private bool _readFailed;       // caller's thread only

        /// <summary>
        /// Starts the session (a few milliseconds) so <see cref="Available"/> is final when this
        /// returns; only ProcessTrace runs on the background thread. Never throws.
        /// </summary>
        public FpsSensor()
        {
            _callback = OnEventRecord;
            lock (_sessionLock)
            {
                try
                {
                    if (IntPtr.Size != 8)
                    {
                        FailLocked("its ETW structures are laid out for a 64-bit process");
                        return;
                    }
                    if (!StartSessionLocked() || !OpenTraceLocked())
                        return;

                    var worker = new Thread(Run) { IsBackground = true, Name = "FPS counter (ETW)" };
                    worker.Start();
                    _worker = worker;
                    _workerOwnsTraceMemory = true;

                    _flushProperties = NewProperties();
                    _flushTimer = new Timer(_ => FlushSession(), null, FlushIntervalMs, FlushIntervalMs);
                    AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
                }
                catch (Exception ex)
                {
                    Logger.Error("FpsSensor", ex);
                    _available = false;
                    TryStopSessionLocked();
                }
                finally
                {
                    if (!_workerOwnsTraceMemory)
                        FreeTraceMemoryLocked();
                }
            }
        }

        /// <summary>
        /// False when the session could not be started (known when the constructor returns), when
        /// it died later, and after Dispose. One-way.
        /// </summary>
        public bool Available => _available;

        /// <summary>
        /// The process whose frames are counted (the foreground app); 0 counts nothing. Changing it
        /// resets the count.
        /// </summary>
        public int TargetProcessId
        {
            get => _targetProcessId;
            set
            {
                int pid = value > 0 ? value : 0;
                lock (_frameLock)
                {
                    if (pid == _targetProcessId)
                        return;

                    _targetProcessId = pid;
                    Array.Clear(_pendingThreads);
                    Array.Clear(_pendingStarts);
                    _runtimeFrames.Reset();
                    _historyFrames.Reset();
                    _detailedFrames.Reset();
                }
            }
        }

        /// <summary>
        /// Frames per second of the target averaged over <paramref name="windowSeconds"/> (the
        /// poll interval); 0 if it presented nothing recently or the sensor is unavailable.
        /// </summary>
        public float GetFps(double windowSeconds = 1.0)
        {
            if (!_available)
                return 0f;

            if (double.IsNaN(windowSeconds) || double.IsInfinity(windowSeconds) || windowSeconds <= 0)
                windowSeconds = 1.0;
            double staleSeconds = Math.Max(2.0, windowSeconds * 2);

            try
            {
                long now = Stopwatch.GetTimestamp();

                // DXGI/D3D9 presents also show up in DxgKrnl; the kernel count is only for
                // processes that did not present through a runtime (Vulkan, OpenGL, ...).
                float runtime = _runtimeFrames.Fps(now, windowSeconds, staleSeconds);
                if (runtime > 0f)
                    return runtime;

                return Math.Max(_historyFrames.Fps(now, windowSeconds, staleSeconds),
                                _detailedFrames.Fps(now, windowSeconds, staleSeconds));
            }
            catch (Exception ex)
            {
                if (!_readFailed)
                {
                    _readFailed = true;
                    Logger.Error("FpsSensor.GetFps", ex);
                }
                return 0f;
            }
        }

        /// <summary>
        /// Stops the session, closes the trace and waits for the ETW thread to leave ProcessTrace.
        /// Idempotent; never throws.
        /// </summary>
        public void Dispose()
        {
            Thread? worker;
            lock (_sessionLock)
            {
                if (_disposed)
                    return;

                _disposed = true;
                _available = false;
                TryStopSessionLocked();
                worker = _worker;
            }

            AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;

            // Stopping the session and closing the trace makes ProcessTrace return; wait for it so
            // the callback is no longer running when the caller moves on.
            if (worker != null && worker != Thread.CurrentThread)
            {
                try
                {
                    worker.Join(StopWaitMs);
                }
                catch (Exception ex)
                {
                    Logger.Error("FpsSensor.Dispose", ex);
                }
            }
        }

        private void OnProcessExit(object? sender, EventArgs e) => Dispose();

        // ---- Session setup (constructor, under _sessionLock) ----

        /// <summary>Starts the session and enables the providers. False (logged) on failure.</summary>
        private bool StartSessionLocked()
        {
            // A session left behind by a killed run would make StartTrace fail, and it keeps
            // counting against the system-wide session limit.
            StopSessionByName();

            int status = StartTrace(out long session, out Guid sessionGuid);
            if (status == ERROR_ALREADY_EXISTS)
            {
                StopSessionByName();
                status = StartTrace(out session, out sessionGuid);
            }
            if (status != ERROR_SUCCESS)
            {
                FailLocked(status == ERROR_ACCESS_DENIED
                    ? "starting an ETW session needs administrator rights"
                    : $"StartTrace failed ({Describe(status)})");
                return false;
            }
            _sessionHandle = session;

            status = EnableProvider(session, sessionGuid, DxgiProvider, RuntimeKeyword,
                DxgiPresentStart, DxgiPresentStop, DxgiPresentMultiplaneOverlayStart, DxgiPresentMultiplaneOverlayStop);
            if (status != ERROR_SUCCESS)
            {
                FailLocked($"enabling Microsoft-Windows-DXGI failed ({Describe(status)})");
                return false;
            }

            status = EnableProvider(session, sessionGuid, D3D9Provider, RuntimeKeyword,
                D3D9PresentStart, D3D9PresentStop);
            if (status != ERROR_SUCCESS)
                Logger.Warn($"FPS counter: Direct3D 9 present events unavailable ({Describe(status)}); DX9 games will show no FPS");

            // Before Windows 11 these events carry no Present keyword (PresentMon's
            // PatchPreWin11Keyword); asking for it there would filter them out.
            ulong kernelKeyword = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)
                ? DxgKrnlKeywordBase | DxgKrnlKeywordPresent
                : DxgKrnlKeywordBase;
            status = EnableProvider(session, sessionGuid, DxgKrnlProvider, kernelKeyword,
                DxgKrnlPresentHistoryStart, DxgKrnlPresentHistoryDetailedStart);
            if (status != ERROR_SUCCESS)
                Logger.Warn($"FPS counter: kernel present events unavailable ({Describe(status)}); Vulkan/OpenGL games will show no FPS");

            return true;
        }

        private static int StartTrace(out long session, out Guid sessionGuid)
        {
            IntPtr props = NewProperties();
            try
            {
                Marshal.WriteInt32(props, PropWnodeClientContext, EVENT_TRACE_CLOCK_QPC);
                Marshal.WriteInt32(props, PropBufferSizeKb, 16);
                Marshal.WriteInt32(props, PropMinimumBuffers, 4);
                Marshal.WriteInt32(props, PropMaximumBuffers, 16);
                Marshal.WriteInt32(props, PropLogFileMode,
                    EVENT_TRACE_REAL_TIME_MODE | EVENT_TRACE_NO_PER_PROCESSOR_BUFFERING | EVENT_TRACE_INDEPENDENT_SESSION_MODE);
                Marshal.WriteInt32(props, PropFlushTimer, 1);   // seconds, the floor; FlushSession does better

                int status = StartTraceW(out session, SessionName, props);

                byte[] guid = new byte[16];
                Marshal.Copy(props + PropWnodeGuid, guid, 0, guid.Length);
                sessionGuid = new Guid(guid);
                return status;
            }
            finally
            {
                Marshal.FreeHGlobal(props);
            }
        }

        /// <summary>
        /// Enables one provider for the given event ids only (EVENT_FILTER_TYPE_EVENT_ID), with the
        /// keyword as both MatchAny and MatchAll, as PresentMon does.
        /// </summary>
        private static int EnableProvider(long session, Guid sessionGuid, Guid provider, ulong keyword,
            params ushort[] eventIds)
        {
            int filterSize = 4 + 2 * eventIds.Length;
            IntPtr parameters = AllocZeroed(EnableParametersSize + FilterDescriptorSize + filterSize);
            try
            {
                IntPtr descriptor = parameters + EnableParametersSize;
                IntPtr filter = descriptor + FilterDescriptorSize;

                Marshal.WriteByte(filter, 0, 1);                                 // FilterIn: only these
                Marshal.WriteInt16(filter, 2, (short)eventIds.Length);           // Count
                for (int i = 0; i < eventIds.Length; i++)
                    Marshal.WriteInt16(filter, 4 + 2 * i, unchecked((short)eventIds[i]));

                Marshal.WriteInt64(descriptor, 0, filter.ToInt64());              // Ptr
                Marshal.WriteInt32(descriptor, 8, filterSize);                    // Size
                Marshal.WriteInt32(descriptor, 12, unchecked((int)EVENT_FILTER_TYPE_EVENT_ID));

                Marshal.WriteInt32(parameters, 0, ENABLE_TRACE_PARAMETERS_VERSION_2);
                Marshal.WriteInt32(parameters, 4, EVENT_ENABLE_PROPERTY_IGNORE_KEYWORD_0);
                Marshal.Copy(sessionGuid.ToByteArray(), 0, parameters + 12, 16); // SourceId
                Marshal.WriteIntPtr(parameters, 32, descriptor);                 // EnableFilterDesc
                Marshal.WriteInt32(parameters, 40, 1);                           // FilterDescCount

                // Timeout 0: enable asynchronously; the filter is copied before the call returns.
                return EnableTraceEx2(session, provider, EVENT_CONTROL_CODE_ENABLE_PROVIDER, TRACE_LEVEL_CRITICAL,
                    keyword, keyword, 0, parameters);
            }
            finally
            {
                Marshal.FreeHGlobal(parameters);
            }
        }

        /// <summary>Opens the real-time consumer. False (logged) on failure.</summary>
        private bool OpenTraceLocked()
        {
            _loggerName = Marshal.StringToHGlobalUni(SessionName);
            _logfile = AllocZeroed(LogfileSize);
            Marshal.WriteIntPtr(_logfile, LogfileLoggerName, _loggerName);
            Marshal.WriteInt32(_logfile, LogfileProcessTraceMode,
                PROCESS_TRACE_MODE_REAL_TIME | PROCESS_TRACE_MODE_EVENT_RECORD | PROCESS_TRACE_MODE_RAW_TIMESTAMP);
            Marshal.WriteIntPtr(_logfile, LogfileEventRecordCallback, Marshal.GetFunctionPointerForDelegate(_callback));

            long trace = OpenTraceW(_logfile);
            if (trace == INVALID_PROCESSTRACE_HANDLE || trace == INVALID_PROCESSTRACE_HANDLE_WOW64)
            {
                FailLocked($"OpenTrace failed ({Describe(Marshal.GetLastWin32Error())})");
                return false;
            }
            _traceHandle = trace;

            // Frame times are compared with Stopwatch; any clock but QPC would make them meaningless.
            int clock = Marshal.ReadInt32(_logfile, LogfileClockType);
            if (clock != 0 && clock != EVENT_TRACE_CLOCK_QPC)
            {
                FailLocked($"the session clock is type {clock}, not QPC");
                return false;
            }
            return true;
        }

        // ---- ETW thread ----

        private void Run()
        {
            try
            {
                long trace;
                lock (_sessionLock)
                    trace = _traceHandle;
                if (trace == INVALID_PROCESSTRACE_HANDLE)
                    return;   // disposed before this thread got going

                int status = ProcessTrace(ref trace, 1, IntPtr.Zero, IntPtr.Zero);

                lock (_sessionLock)
                {
                    if (!_disposed)
                        FailLocked($"the ETW session ended unexpectedly (ProcessTrace returned {Describe(status)})");
                }
            }
            catch (Exception ex)
            {
                Logger.Error("FpsSensor", ex);
                lock (_sessionLock)
                {
                    _available = false;
                    TryStopSessionLocked();
                }
            }
            finally
            {
                lock (_sessionLock)
                    FreeTraceMemoryLocked();
            }
        }

        /// <summary>
        /// Real-time buffers reach the consumer only when full or flushed, and the flush timer's
        /// floor is a second. Flushing every 100 ms keeps the count fresh.
        /// </summary>
        private void FlushSession()
        {
            try
            {
                lock (_sessionLock)
                {
                    if (_disposed || _sessionHandle == 0 || _flushProperties == IntPtr.Zero)
                        return;

                    // ControlTrace writes the session's properties back; reset the input fields.
                    Marshal.WriteInt32(_flushProperties, PropWnodeBufferSize, PropertiesBufferSize);
                    Marshal.WriteInt32(_flushProperties, PropWnodeFlags, WNODE_FLAG_TRACED_GUID);
                    Marshal.WriteInt32(_flushProperties, PropLoggerNameOffset, PropertiesStructSize);
                    _ = ControlTraceW(_sessionHandle, null, _flushProperties, EVENT_TRACE_CONTROL_FLUSH);
                }
            }
            catch
            {
                // a missed flush only delays the count; a timer callback must never throw
            }
        }

        // ---- Teardown (under _sessionLock) ----

        /// <summary>Logs once, latches Available = false and tears the session down.</summary>
        private void FailLocked(string reason)
        {
            Logger.Warn($"FPS counter unavailable: {reason}");
            _available = false;
            StopSessionLocked();
        }

        /// <summary>
        /// Stops our session, then closes the trace, which ends ProcessTrace (CloseTrace reporting
        /// ERROR_CTX_CLOSE_PENDING means exactly that). The trace memory stays until ProcessTrace
        /// has returned.
        /// </summary>
        private void StopSessionLocked()
        {
            _flushTimer?.Dispose();
            _flushTimer = null;

            if (_sessionHandle != 0)
            {
                int status = ControlTrace(_sessionHandle, null, EVENT_TRACE_CONTROL_STOP);
                _sessionHandle = 0;   // invalid after a stop, whatever the outcome
                if (status != ERROR_SUCCESS && status != ERROR_WMI_INSTANCE_NOT_FOUND)
                    StopSessionByName();
            }

            if (_traceHandle != INVALID_PROCESSTRACE_HANDLE)
            {
                _ = CloseTrace(_traceHandle);
                _traceHandle = INVALID_PROCESSTRACE_HANDLE;
            }

            if (_flushProperties != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_flushProperties);
                _flushProperties = IntPtr.Zero;
            }
        }

        /// <summary>StopSessionLocked for the paths that must not throw (constructor, Dispose, the ETW thread).</summary>
        private void TryStopSessionLocked()
        {
            try
            {
                StopSessionLocked();
            }
            catch (Exception ex)
            {
                Logger.Error("FpsSensor.StopSession", ex);
            }
        }

        private void FreeTraceMemoryLocked()
        {
            if (_logfile != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_logfile);
                _logfile = IntPtr.Zero;
            }
            if (_loggerName != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_loggerName);
                _loggerName = IntPtr.Zero;
            }
        }

        private static void StopSessionByName()
        {
            if (ControlTrace(0, SessionName, EVENT_TRACE_CONTROL_STOP) == ERROR_SUCCESS)
                Logger.Warn("FPS counter: stopped an ETW session left behind by an earlier run");
        }

        private static int ControlTrace(long session, string? name, int controlCode)
        {
            IntPtr props = NewProperties();
            try
            {
                return ControlTraceW(session, name, props, controlCode);
            }
            finally
            {
                Marshal.FreeHGlobal(props);
            }
        }

        // ---- Event callback (ETW thread): no allocation, never throws ----

        private void OnEventRecord(IntPtr record)
        {
            try
            {
                int target = _targetProcessId;
                if (target == 0 || Marshal.ReadInt32(record, RecordProcessId) != target)
                    return;

                long low = Marshal.ReadInt64(record, RecordProviderId);
                long high = Marshal.ReadInt64(record, RecordProviderId + 8);
                int eventId = (ushort)Marshal.ReadInt16(record, RecordEventId);

                if (low == DxgiLow && high == DxgiHigh)
                    OnDxgiEvent(record, eventId, target);
                else if (low == D3D9Low && high == D3D9High)
                    OnD3D9Event(record, eventId, target);
                else if (low == DxgKrnlLow && high == DxgKrnlHigh)
                    OnDxgKrnlEvent(record, eventId, target);
            }
            catch (Exception ex)
            {
                if (!_callbackFailed)
                {
                    _callbackFailed = true;
                    Logger.Error("FpsSensor.OnEventRecord", ex);
                }
            }
        }

        private void OnDxgiEvent(IntPtr record, int eventId, int target)
        {
            switch (eventId)
            {
                case DxgiPresentStart:
                case DxgiPresentMultiplaneOverlayStart:
                    RuntimePresentStart(record, target, IsTestPresent(record));
                    break;
                case DxgiPresentStop:
                case DxgiPresentMultiplaneOverlayStop:
                    RuntimePresentStop(record, target);
                    break;
            }
        }

        private void OnD3D9Event(IntPtr record, int eventId, int target)
        {
            if (eventId == D3D9PresentStart)
                RuntimePresentStart(record, target, isTest: false);
            else if (eventId == D3D9PresentStop)
                RuntimePresentStop(record, target);
        }

        private void OnDxgKrnlEvent(IntPtr record, int eventId, int target)
        {
            FrameCounter frames;
            if (eventId == DxgKrnlPresentHistoryStart)
                frames = _historyFrames;
            else if (eventId == DxgKrnlPresentHistoryDetailedStart)
                frames = _detailedFrames;
            else
                return;

            // Payload: hAdapter, Token (pointers), Model (UInt32), ... The kernel is 64-bit.
            int pointerSize = PayloadPointerSize(record);
            int modelOffset = 2 * (pointerSize != 0 ? pointerSize : 8);
            if ((ushort)Marshal.ReadInt16(record, RecordUserDataLength) < modelOffset + 4)
                return;

            int model = Marshal.ReadInt32(Marshal.ReadIntPtr(record, RecordUserData), modelOffset);
            if (model == D3DKMT_PM_REDIRECTED_GDI || model == D3DKMT_PM_REDIRECTED_COMPOSITION)
                return;   // GDI repaints and DirectComposition updates are not frames

            long timestamp = Marshal.ReadInt64(record, RecordTimeStamp);
            lock (_frameLock)
            {
                if (_targetProcessId == target)
                    frames.Record(timestamp);
            }
        }

        /// <summary>Present::Start of the target: remembered per thread until its Stop.</summary>
        private void RuntimePresentStart(IntPtr record, int target, bool isTest)
        {
            int thread = Marshal.ReadInt32(record, RecordThreadId);
            long timestamp = Marshal.ReadInt64(record, RecordTimeStamp);
            lock (_frameLock)
            {
                if (_targetProcessId != target)
                    return;

                int slot = FindPendingLocked(thread);
                if (slot < 0)
                {
                    slot = _pendingNext;
                    _pendingNext = (_pendingNext + 1) % PendingSlots;
                    _pendingThreads[slot] = thread;
                }
                _pendingStarts[slot] = isTest ? 0 : timestamp;   // 0: a TEST present, not a frame
            }
        }

        /// <summary>Present::Stop of the target: a frame at its Start time, unless the call failed.</summary>
        private void RuntimePresentStop(IntPtr record, int target)
        {
            int thread = Marshal.ReadInt32(record, RecordThreadId);
            bool succeeded = PresentSucceeded(record);
            lock (_frameLock)
            {
                if (_targetProcessId != target)
                    return;

                int slot = FindPendingLocked(thread);
                if (slot < 0)
                    return;   // its Start came before the target switch; PresentMon ignores such a Stop too

                long start = _pendingStarts[slot];
                _pendingThreads[slot] = 0;
                _pendingStarts[slot] = 0;
                if (start != 0 && succeeded)
                    _runtimeFrames.Record(start);
            }
        }

        private int FindPendingLocked(int thread)
        {
            for (int i = 0; i < PendingSlots; i++)
            {
                if (_pendingThreads[i] == thread)
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// DXGI Present::Start payload: pIDXGISwapChain (a pointer of the game's bitness), Flags
        /// (UInt32), ... When the bitness is unknown the present counts: skipping a TEST present
        /// matters less than dropping real frames.
        /// </summary>
        private static bool IsTestPresent(IntPtr record)
        {
            int flagsOffset = PayloadPointerSize(record);
            if (flagsOffset == 0 || (ushort)Marshal.ReadInt16(record, RecordUserDataLength) < flagsOffset + 4)
                return false;
            int flags = Marshal.ReadInt32(Marshal.ReadIntPtr(record, RecordUserData), flagsOffset);
            return (flags & DXGI_PRESENT_TEST) != 0;
        }

        /// <summary>Present::Stop payload: the HRESULT the call returned.</summary>
        private static bool PresentSucceeded(IntPtr record)
        {
            if ((ushort)Marshal.ReadInt16(record, RecordUserDataLength) < 4)
                return true;
            return Marshal.ReadInt32(Marshal.ReadIntPtr(record, RecordUserData)) >= 0;
        }

        /// <summary>Size of pointers in the payload: 8 or 4 per the header's bitness flag, 0 if neither is set.</summary>
        private static int PayloadPointerSize(IntPtr record)
        {
            int flags = Marshal.ReadInt16(record, RecordFlags);
            if ((flags & EVENT_HEADER_FLAG_64_BIT_HEADER) != 0)
                return 8;
            if ((flags & EVENT_HEADER_FLAG_32_BIT_HEADER) != 0)
                return 4;
            return 0;
        }

        // ---- helpers ----

        private static string BuildSessionName()
        {
            try
            {
                // Our own process only; this opens nothing else.
                using var self = Process.GetCurrentProcess();
                return $"{SessionNamePrefix} {self.SessionId}";
            }
            catch
            {
                return SessionNamePrefix;
            }
        }

        private static IntPtr NewProperties()
        {
            IntPtr props = AllocZeroed(PropertiesBufferSize);
            Marshal.WriteInt32(props, PropWnodeBufferSize, PropertiesBufferSize);
            Marshal.WriteInt32(props, PropWnodeFlags, WNODE_FLAG_TRACED_GUID);
            Marshal.WriteInt32(props, PropLoggerNameOffset, PropertiesStructSize);
            return props;
        }

        private static IntPtr AllocZeroed(int size)
        {
            IntPtr memory = Marshal.AllocHGlobal(size);
            Marshal.Copy(new byte[size], 0, memory, size);
            return memory;
        }

        private static long GuidHalf(Guid guid, int offset) => BitConverter.ToInt64(guid.ToByteArray(), offset);

        private static string Describe(int error) => $"error {error}: {new Win32Exception(error).Message}";
    }
}
