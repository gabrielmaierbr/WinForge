namespace WinForge.Unattend.Tests.Fixtures;

/// <summary>XML de exemplo anonimizados para testes.</summary>
internal static class Samples
{
    /// <summary>XML importado com comentário, componente desconhecido e extensão de terceiro.</summary>
    public const string ImportedWithExtensions = """
        <?xml version="1.0" encoding="utf-8"?>
        <unattend xmlns="urn:schemas-microsoft-com:unattend" xmlns:wcm="http://schemas.microsoft.com/WMIConfig/2002/State">
          <!-- comentário do autor original -->
          <settings pass="specialize">
            <component name="Microsoft-Windows-Deployment" processorArchitecture="amd64" publicKeyToken="31bf3856ad364e35" language="neutral" versionScope="nonSxS">
              <RunSynchronous>
                <RunSynchronousCommand wcm:action="add">
                  <Order>1</Order>
                  <Path>cmd.exe /c echo exemplo</Path>
                </RunSynchronousCommand>
              </RunSynchronous>
            </component>
            <component name="Microsoft-Windows-Shell-Setup" processorArchitecture="amd64" publicKeyToken="31bf3856ad364e35" language="neutral" versionScope="nonSxS">
              <ComputerName>ANTIGO-01</ComputerName>
            </component>
          </settings>
          <Extensions xmlns="https://schneegans.de/windows/unattend-generator/">
            <File path="C:\Windows\Setup\Scripts\exemplo.ps1">Write-Host 'ok'</File>
          </Extensions>
        </unattend>
        """;

    public const string WithDtd = """
        <?xml version="1.0"?>
        <!DOCTYPE unattend [ <!ENTITY x "expandido"> ]>
        <unattend xmlns="urn:schemas-microsoft-com:unattend"><settings pass="specialize">&x;</settings></unattend>
        """;

    public const string WrongRoot = """<root xmlns="urn:schemas-microsoft-com:unattend" />""";

    public const string WrongNamespace = """<unattend xmlns="urn:exemplo" />""";
}
