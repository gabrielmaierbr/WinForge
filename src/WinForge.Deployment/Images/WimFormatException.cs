namespace WinForge.Deployment.Images;

public sealed class WimFormatException : Exception
{
    public WimFormatException()
    {
    }

    public WimFormatException(string message)
        : base(message)
    {
    }

    public WimFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
