namespace WinForge.Studio.Models;

/// <summary>Opção de lista com valor tipado e rótulo em português.</summary>
public sealed record ChoiceOption<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
