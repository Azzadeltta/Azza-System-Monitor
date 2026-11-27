using LibreHardwareMonitor.Hardware;
using System;
using System.Collections.Generic;
using System.Linq;
using SystemBarIndicator.Monitoring;

namespace SystemBarIndicator.Sensors
{
    public class HardwareSensor : IDisposable
    {
        private readonly Computer _computer;

        /// <param name="readGpu">
        /// Whether to read the graphics card (AppSettings.ReadGpuSensors). Off, the library's
        /// GPU support is never opened — no vendor library (ADL, NVAPI) is loaded or polled.
        /// </param>
        public HardwareSensor(bool readGpu = true)
        {
            _computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = readGpu,
                IsMemoryEnabled = false,
                IsMotherboardEnabled = false,
                IsControllerEnabled = false,
                IsNetworkEnabled = false,
                IsStorageEnabled = false
            };
            _computer.Open();
        }

        /// <summary>
        /// Switches the graphics card's sensors on or off at runtime. LibreHardwareMonitor opens
        /// or closes its GPU support (and the vendor library with it) when this changes.
        /// </summary>
        public bool GpuEnabled
        {
            get => _computer.IsGpuEnabled;
            set
            {
                if (_computer.IsGpuEnabled != value)
                    _computer.IsGpuEnabled = value;
            }
        }

        /// <summary>
        /// Refreshes every device's readings once. Must be called once per tick before
        /// reading the getters — LibreHardwareMonitor does not refresh values on its own.
        /// </summary>
        public void Update()
        {
            foreach (var hw in _computer.Hardware)
                hw.Update();
        }

        public float? GetCpuTemperature()
        {
            return GetFirstValue(_computer.Hardware
                .Where(h => h.HardwareType == HardwareType.Cpu)
                .SelectMany(h => h.Sensors)
                .Where(s => s.SensorType == SensorType.Temperature &&
                            (s.Name.Contains("Core") || s.Name.Contains("Package") || s.Name.Contains("CPU"))));
        }

        public float? GetGpuUsage()
        {
            var loads = GpuSensors().Where(s => s.SensorType == SensorType.Load);

            // "GPU Core" is the overall load. The looser fallback stays for cards that name it
            // differently, but it has to skip the memory sensors: "GPU Memory" is how full the
            // VRAM is and "GPU Memory Controller" is bus utilisation — neither is the load of
            // the GPU itself, and nothing guarantees which of them is enumerated first.
            return GetFirstValue(loads.Where(s => s.Name == "GPU Core"))
                ?? GetFirstValue(loads.Where(s => s.Name.Contains("GPU") && !s.Name.Contains("Memory")));
        }

        public float? GetGpuTemperature()
        {
            var temps = GpuSensors().Where(s => s.SensorType == SensorType.Temperature);

            // Prefer the core sensor and never fall back to a memory one — on cards that
            // enumerate the VRAM sensor first this would duplicate GetGpuVramTemperature().
            return GetFirstValue(temps.Where(s => s.Name.Contains("Core")))
                ?? GetFirstValue(temps.Where(s => !s.Name.Contains("Memory")));
        }

        /// <summary>VRAM temperature: "GPU Memory Junction" on NVIDIA, "GPU Memory" on AMD.</summary>
        public float? GetGpuVramTemperature()
        {
            return GetFirstValue(GpuSensors()
                .Where(s => s.SensorType == SensorType.Temperature && s.Name.Contains("Memory")));
        }

        /// <summary>
        /// How full the video memory is, in percent. NVIDIA reports it ready-made as a
        /// "GPU Memory" load sensor; elsewhere it is derived from the used/total pair. The
        /// name is compared exactly on purpose — "GPU Memory Controller" is the utilisation
        /// of the memory bus, a different number that happens to sit under a similar name.
        /// </summary>
        public float? GetGpuVramUsage()
        {
            float? direct = GetFirstValue(GpuSensors()
                .Where(s => s.SensorType == SensorType.Load && s.Name == "GPU Memory"));
            if (direct.HasValue)
                return direct;

            var memory = GetGpuMemory();
            return memory.HasValue ? VramLoad.Percent(memory.Value.used, memory.Value.total) : null;
        }

        /// <summary>
        /// Video memory in megabytes. Names are compared exactly: a Contains("D3D") test also
        /// matches "D3D Shared Memory Used" — system RAM lent to the GPU rather than VRAM —
        /// and since the enumeration order is not guaranteed, the wrong one could win. The
        /// dedicated D3D counter is only a fallback for cards without "GPU Memory Used".
        /// Both halves of the pair come from the same card, the one <see cref="PrimaryGpu"/> picks.
        /// </summary>
        public (float? used, float? total)? GetGpuMemory()
        {
            IHardware? gpu = PrimaryGpu();
            if (gpu == null)
                return null;

            var data = gpu.Sensors.Where(s => s.SensorType == SensorType.SmallData).ToList();

            float? used = GetFirstValue(data.Where(s => s.Name == "GPU Memory Used"))
                       ?? GetFirstValue(data.Where(s => s.Name == "D3D Dedicated Memory Used"));
            float? total = GetFirstValue(data.Where(s => s.Name == "GPU Memory Total"));

            return used.HasValue || total.HasValue ? (used, total) : null;
        }

        /// <summary>
        /// Power drawn by the processor plus every graphics card, in watts — the only parts of
        /// a PC that report it. NOT the whole machine: motherboard, memory, drives, fans and
        /// the power supply's own losses have no sensor. One reading per device
        /// (<see cref="PowerDraw.OfDevice"/>: the package, never a sum of its parts). With the
        /// graphics card's sensors off this is the processor alone; null when nothing reports
        /// power (CPU power needs the PawnIO driver and elevation, like its temperature).
        /// </summary>
        public float? GetPowerWatts()
        {
            var devices = _computer.Hardware
                .Where(h => h.HardwareType == HardwareType.Cpu)
                .Concat(GpuHardware())
                .Select(h => PowerDraw.OfDevice(h.Sensors
                    .Where(s => s.SensorType == SensorType.Power)
                    .Select(s => (s.Name, s.Value))));
            return PowerDraw.Total(devices);
        }

        /// <summary>
        /// The processor's model as the library reports it ("AMD Ryzen 5 7600"), read from the
        /// CPU itself — no driver or elevation needed. Null when there is none to report.
        /// </summary>
        public string? GetCpuName()
        {
            foreach (IHardware hardware in _computer.Hardware)
            {
                if (hardware.HardwareType == HardwareType.Cpu && !string.IsNullOrWhiteSpace(hardware.Name))
                    return hardware.Name;
            }
            return null;
        }

        /// <summary>
        /// The graphics card's model ("AMD Radeon RX 7600"). A PC with a processor that has
        /// graphics built in reports two adapters; the card is the one with more video memory
        /// (the built-in one borrows a little system RAM), so that one is named. Null with the
        /// graphics card's sensors switched off, or when nothing is reported.
        /// </summary>
        public string? GetGpuName()
        {
            string? name = PrimaryGpu()?.Name;
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }

        private IEnumerable<IHardware> GpuHardware() => _computer.Hardware
            .Where(h => h.HardwareType == HardwareType.GpuNvidia ||
                        h.HardwareType == HardwareType.GpuAmd ||
                        h.HardwareType == HardwareType.GpuIntel);

        /// <summary>
        /// The graphics card every GPU reading comes from. A PC whose processor has graphics
        /// built in reports two adapters, and the built-in one can be enumerated FIRST: taking
        /// the first "GPU Core" load then showed its 0 % while a game ran on the card, and its
        /// 512 MB as the video memory. The card is the adapter with the most video memory (the
        /// built-in one only borrows a little system RAM); a tie keeps the first.
        /// </summary>
        private IHardware? PrimaryGpu()
        {
            IHardware? best = null;
            float bestMemory = -1f;
            foreach (IHardware gpu in GpuHardware())
            {
                var data = gpu.Sensors.Where(s => s.SensorType == SensorType.SmallData).ToList();
                float memory = GetFirstValue(data.Where(s => s.Name == "GPU Memory Total"))
                            ?? GetFirstValue(data.Where(s => s.Name == "D3D Dedicated Memory Total"))
                            ?? 0f;
                if (memory > bestMemory)
                {
                    bestMemory = memory;
                    best = gpu;
                }
            }
            return best;
        }

        /// <summary>The sensors of <see cref="PrimaryGpu"/> only - never a mix of two adapters.</summary>
        private IEnumerable<ISensor> GpuSensors() => PrimaryGpu()?.Sensors ?? Enumerable.Empty<ISensor>();

        private static float? GetFirstValue(IEnumerable<ISensor> sensors)
        {
            foreach (var sensor in sensors)
            {
                if (sensor.Value.HasValue)
                    return sensor.Value;
            }
            return null;
        }

        public void Dispose()
        {
            _computer.Close();
        }
    }
}
