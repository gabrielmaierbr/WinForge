using System.Xml.Linq;
using WinForge.Core.Project;
using WinForge.Unattend.Features;
using WinForge.Unattend.Features.Handlers;
using WinForge.Unattend.Security;
using WinForge.Unattend.Xml;

namespace WinForge.Unattend.Tests.Features;

public class WifiTests
{
    private static readonly FeatureCompiler Compiler = FeatureCompiler.CreateDefault();
    private static readonly XNamespace Wlan = "http://www.microsoft.com/networking/WLAN/profile/v1";

    private static WinForgeProject With(WifiSettings wifi) => new() { Wifi = wifi };

    [Fact]
    public void Compile_Padrao_NaoAlteraNada()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), With(WifiSettings.Default));

        Assert.True(result.Succeeded);
        Assert.DoesNotContain("HideWirelessSetupInOOBE", result.Document!.Xml.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(result.Assets, static a => a.RelativePath == WifiFeatureHandler.ProfileFile);
    }

    [Fact]
    public void Compile_Pular_EscondeTelaDeWifi()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), With(new WifiSettings(WifiMode.Skip)));

        Assert.True(result.Succeeded);
        Assert.Contains("<HideWirelessSetupInOOBE>true</HideWirelessSetupInOOBE>", result.Document!.Xml.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Compile_Configurar_GeraPerfilEScriptNoSpecialize()
    {
        var wifi = new WifiSettings(WifiMode.Configure, "Casa O'Brien", WifiAuthentication.Wpa2Personal);

        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), With(wifi), new UnattendSecrets(wifiPassword: "segredo123"));

        Assert.True(result.Succeeded);
        var xml = result.Document!.Xml.ToString();
        Assert.Contains(WifiFeatureHandler.CommandDescription, xml, StringComparison.Ordinal);
        Assert.DoesNotContain("segredo123", xml, StringComparison.Ordinal);

        var profile = XDocument.Parse(result.Assets.Single(static a => a.RelativePath == WifiFeatureHandler.ProfileFile).Content);
        Assert.Equal("Casa O'Brien", profile.Root!.Element(Wlan + "name")!.Value);
        Assert.Equal("WPA2PSK", profile.Descendants(Wlan + "authentication").Single().Value);
        Assert.Equal("segredo123", profile.Descendants(Wlan + "keyMaterial").Single().Value);

        var script = result.Assets.Single(static a => a.RelativePath == WifiFeatureHandler.ScriptFile).Content;
        Assert.Contains("$ssid = 'Casa O''Brien'", script, StringComparison.Ordinal);
        Assert.Contains("user=all", script, StringComparison.Ordinal);
        Assert.Contains(result.Report.Issues, static i => i.Code == "wifi.passwordInMedia");
    }

    [Fact]
    public void BuildProfile_Wpa3Oculta_TemTransicaoENonBroadcast()
    {
        var profile = XDocument.Parse(WifiFeatureHandler.BuildProfile(
            new WifiSettings(WifiMode.Configure, "Lab", WifiAuthentication.Wpa3Personal, Hidden: true), "12345678"));

        Assert.Equal("WPA3SAE", profile.Descendants(Wlan + "authentication").Single().Value);
        Assert.Equal("true", profile.Descendants(Wlan + "nonBroadcast").Single().Value);
        Assert.Single(profile.Descendants(), static e => e.Name.LocalName == "transitionMode");
    }

    [Fact]
    public void BuildProfile_Aberta_SemChave()
    {
        var profile = XDocument.Parse(WifiFeatureHandler.BuildProfile(new WifiSettings(WifiMode.Configure, "Livre", WifiAuthentication.Open), null));

        Assert.Equal("open", profile.Descendants(Wlan + "authentication").Single().Value);
        Assert.Empty(profile.Descendants(Wlan + "sharedKey"));
    }

    [Fact]
    public void Compile_ConfigurarSemSenha_Erro()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), With(new WifiSettings(WifiMode.Configure, "Casa")));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Report.Issues, static i => i.Code == "wifi.password");
    }

    [Fact]
    public void Compile_ConfigurarSemSsid_Erro()
    {
        var result = Compiler.Compile(UnattendDocument.CreateEmpty(), With(new WifiSettings(WifiMode.Configure, " ")));

        Assert.Contains(result.Report.Issues, static i => i.Code == "wifi.ssid.empty");
    }

    [Theory]
    [InlineData("1234567", false)]
    [InlineData("12345678", true)]
    [InlineData("0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF", true)]
    public void CheckPassword_Wpa(string password, bool valid)
    {
        Assert.Equal(valid, WifiSettings.CheckPassword(password) is null);
    }
}
