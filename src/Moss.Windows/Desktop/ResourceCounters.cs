using System.Runtime.InteropServices;

namespace Moss.Windows;

internal readonly record struct ProcessorTimes(ulong Idle, ulong Kernel, ulong User)
{
    public double? UsageSince(ProcessorTimes? previous)
    {
        if (previous is not { } last || Idle < last.Idle || Kernel < last.Kernel || User < last.User)
            return null;
        // Kernel time already includes idle time. Subtract before converting
        // to double so even a small delta survives long system uptimes.
        ulong idle = Idle - last.Idle, kernel = Kernel - last.Kernel;
        double elapsed = (double)kernel + (User - last.User);
        return elapsed > 0 && idle <= kernel ? 100 * (1 - idle / elapsed) : null;
    }
}

// Only aggregate counters leave this adapter. A missing reading is unknown,
// never evidence of either a struggling machine or a recovery.
internal readonly record struct ResourceCounters(ProcessorTimes? Processor, uint? Memory)
{
    public static ResourceCounters Read()
    {
        // GetSystemTimes covers just the calling thread's group on larger
        // machines. In that case rely on the system-wide memory reading.
        ProcessorTimes? processor = Native.SingleGroup &&
            Native.GetSystemTimes(out var idle, out var kernel, out var user)
            ? new ProcessorTimes(idle, kernel, user) : null;
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return new(processor, Native.GlobalMemoryStatusEx(ref status) ? status.Load : null);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPage, AvailablePage,
            TotalVirtual, AvailableVirtual, ExtendedVirtual;
    }

    static class Native
    {
        internal static readonly bool SingleGroup = GetActiveProcessorGroupCount() == 1;

        [DllImport("kernel32.dll")]
        static extern ushort GetActiveProcessorGroupCount();

        [DllImport("kernel32.dll")]
        internal static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

        [DllImport("kernel32.dll")]
        internal static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    }
}
