using System.Xml.Linq;

namespace WinForge.Unattend.Xml;

/// <summary>Namespaces, passes e atributos padrão do arquivo de resposta.</summary>
public static class UnattendNames
{
    public static readonly XNamespace Unattend = "urn:schemas-microsoft-com:unattend";
    public static readonly XNamespace Wcm = "http://schemas.microsoft.com/WMIConfig/2002/State";
    public static readonly XNamespace Xsi = "http://www.w3.org/2001/XMLSchema-instance";

    public const string PublicKeyToken = "31bf3856ad364e35";

    public static class Passes
    {
        public const string WindowsPE = "windowsPE";
        public const string OfflineServicing = "offlineServicing";
        public const string Generalize = "generalize";
        public const string Specialize = "specialize";
        public const string AuditSystem = "auditSystem";
        public const string AuditUser = "auditUser";
        public const string OobeSystem = "oobeSystem";
    }

    public static class Components
    {
        public const string InternationalCoreWinPE = "Microsoft-Windows-International-Core-WinPE";
        public const string InternationalCore = "Microsoft-Windows-International-Core";
        public const string ShellSetup = "Microsoft-Windows-Shell-Setup";
        public const string Setup = "Microsoft-Windows-Setup";
    }

    public static XName U(string localName) => Unattend + localName;
}
