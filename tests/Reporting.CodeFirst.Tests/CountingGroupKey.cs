namespace Reporting.CodeFirst.Tests;

internal sealed class CountingGroupKey(string label)
{
    public int ReadCount { get; private set; }

    public override string ToString()
    {
        ReadCount++;
        return label;
    }
}
