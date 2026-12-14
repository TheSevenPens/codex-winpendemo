#if FAULTS
namespace Pen.App.Stage1;

internal static class Faults
{
    private static readonly string? Name = Environment.GetEnvironmentVariable("PEN_FAULT");
    internal static bool Has(string name) => Name == name;
}
#endif
