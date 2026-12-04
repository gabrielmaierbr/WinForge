using WinForge.Core.UserData;

namespace WinForge.Core.Tests.UserData;

public sealed class PrinterBackupRulesTests
{
    private const string HpInf = @"C:\Windows\System32\DriverStore\FileRepository\hpcu270u.inf_amd64_1\hpcu270u.inf";

    [Fact]
    public void ToSource_IpPrinter_NetworkWithDriverPackage()
    {
        var source = PrinterBackupRules.ToSource(new PrinterFound("HP Escritório", "HP Universal Printing PCL 6", "IP_192.168.0.50", "192.168.0.50", false, true, HpInf));

        Assert.NotNull(source);
        Assert.Equal(UserDataKind.Printer, source.Kind);
        Assert.Equal(@"C:\Windows\System32\DriverStore\FileRepository\hpcu270u.inf_amd64_1", source.SourcePath);
        Assert.Equal(new PrinterBackup("HP Escritório", "HP Universal Printing PCL 6", PrinterLink.Network, "192.168.0.50", true, "hpcu270u.inf"), source.Printer);
        Assert.Equal("Impressora — HP Escritório — rede 192.168.0.50", source.Label);
    }

    [Fact]
    public void ToSource_SharedPrinter_NoDriverCopied()
    {
        var source = PrinterBackupRules.ToSource(new PrinterFound(@"\\SERVIDOR\Financeiro", "Canon Generic", "", null, true, false, HpInf));

        Assert.NotNull(source);
        Assert.Equal(PrinterLink.Shared, source.Printer!.Link);
        Assert.Equal(@"\\SERVIDOR\Financeiro", source.Printer.Address);
        Assert.Null(source.Printer.InfFile);
        Assert.Equal(string.Empty, source.SourcePath);
    }

    [Fact]
    public void ToSource_UsbPrinterWithInboxDriver_LocalWithoutPackage()
    {
        var source = PrinterBackupRules.ToSource(new PrinterFound("Brother", "Brother Laser Type1 Class Driver", "USB001", null, false, false,
            @"C:\Windows\System32\DriverStore\FileRepository\prnbrcl1.inf_amd64_x\ntprint.inf"));

        Assert.NotNull(source);
        Assert.Equal(PrinterLink.Local, source.Printer!.Link);
        Assert.Null(source.Printer.InfFile);
    }

    [Theory]
    [InlineData("Microsoft Print to PDF", "Microsoft Print To PDF", "PORTPROMPT:")]
    [InlineData("OneNote (Desktop)", "Send to Microsoft OneNote 16 Driver", "nul:")]
    [InlineData("Fax", "Microsoft Shared Fax Driver", "SHRFAX:")]
    [InlineData("Microsoft XPS Document Writer", "Microsoft XPS Document Writer v4", "PORTPROMPT:")]
    public void ToSource_VirtualPrinters_Skipped(string name, string driver, string port) =>
        Assert.Null(PrinterBackupRules.ToSource(new PrinterFound(name, driver, port, null, false, false, null)));

    [Theory]
    [InlineData("..\\..\\evil.inf")]
    [InlineData("driver.exe")]
    [InlineData("sub\\a.inf")]
    public void Validate_BadInfFile_Rejected(string inf) =>
        Assert.NotNull(PrinterBackupRules.Validate(new PrinterBackup("HP", "HP Driver", PrinterLink.Network, "192.168.0.50", false, inf)));

    [Fact]
    public void Validate_BadAddressOrShare_Rejected()
    {
        Assert.NotNull(PrinterBackupRules.Validate(new PrinterBackup("HP", "HP Driver", PrinterLink.Network, "192.168.0.50; rm", false, null)));
        Assert.NotNull(PrinterBackupRules.Validate(new PrinterBackup(@"\\S\P", "X", PrinterLink.Shared, "servidor", false, null)));
        Assert.Null(PrinterBackupRules.Validate(new PrinterBackup(@"\\S\P", "X", PrinterLink.Shared, @"\\S\P", false, null)));
    }
}
