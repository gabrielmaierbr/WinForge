using WinForge.Windows.Diagnostics;
using WinForge.Windows.Network;

namespace WinForge.Deployment.Tests.Windows;

public class MaintenanceParseTests
{
    [Fact]
    public void ParseInstall_TitlesAndReboot()
    {
        var r = WindowsUpdateService.ParseInstall("""{"found":3,"installed":["KB1","KB2"],"failed":["KB3 (não baixou)"],"reboot":true}""");

        Assert.Equal(3, r.Found);
        Assert.Equal(["KB1", "KB2"], r.Installed);
        Assert.Single(r.Failed);
        Assert.True(r.RebootRequired);
    }

    [Fact]
    public void ParseInstall_EmptyLists_Zero()
    {
        var r = WindowsUpdateService.ParseInstall("""{"found":0,"installed":[],"failed":[],"reboot":false}""");

        Assert.Equal((0, 0, 0, false), (r.Found, r.Installed.Count, r.Failed.Count, r.RebootRequired));
    }

    [Fact]
    public void ParseHealth_DisksBatteryMemory()
    {
        var s = HardwareHealthReader.Parse("""
            {"disks":[{"name":"SSD","media":"SSD","bus":"NVMe","size":500,"health":"Healthy","wear":3,"temp":40,"readErrors":0,"hours":100},
                      {"name":"HD","media":"HDD","bus":"SATA","size":1000,"health":"Healthy","wear":null,"temp":null,"readErrors":null,"hours":null}],
             "batteries":{"name":"Bat","design":50000,"full":40000,"cycles":null},
             "memory":[{"slot":"DIMM A","capacity":8589934592,"speed":3200,"maker":"Kingston","part":"X"}],"slots":2}
            """);

        Assert.Equal(2, s.Disks.Count);
        Assert.Null(s.Disks[1].WearPercent);
        Assert.Equal(40_000, Assert.Single(s.Batteries).FullChargeCapacity);
        Assert.Equal(3200, Assert.Single(s.Memory).SpeedMhz);
        Assert.Equal(2, s.MemorySlots);
    }
}
