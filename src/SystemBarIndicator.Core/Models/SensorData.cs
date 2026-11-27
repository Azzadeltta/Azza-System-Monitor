namespace SystemBarIndicator.Models
{
    public class SensorData
    {
        public float CpuUsage { get; set; }
        public float CpuTemperature { get; set; }
        public float GpuUsage { get; set; }
        public float GpuTemperature { get; set; }
        public float GpuVramTemperature { get; set; }
        public float GpuVramUsage { get; set; }
        public float GpuMemoryUsed { get; set; }
        public float GpuMemoryTotal { get; set; }
        public float RamUsage { get; set; }
        public long RamUsed { get; set; }
        public long RamTotal { get; set; }
        public float DiskRead { get; set; }
        public float DiskWrite { get; set; }
        public float DiskUsagePercent { get; set; }
        public float NetDown { get; set; }
        public float NetUp { get; set; }

        /// <summary>Frames per second (see <see cref="Monitoring.FrameCounter"/>); 0 while nothing presents frames.</summary>
        public float Fps { get; set; }

        /// <summary>Processor + graphics card power draw in watts (see <see cref="Monitoring.PowerDraw"/>); 0 while unknown.</summary>
        public float PowerWatts { get; set; }
    }
}
