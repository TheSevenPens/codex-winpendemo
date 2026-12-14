#if FAULTS
namespace Pen.Interaction;

internal static class Faults
{
    private static readonly string? Name = Environment.GetEnvironmentVariable("PEN_FAULT");
    internal static bool Has(string name) => Name == name;
}
#endif
