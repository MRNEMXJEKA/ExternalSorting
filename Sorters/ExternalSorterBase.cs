using System.Diagnostics;

namespace ExternalSortingVariant7Simple.Sorters;

public abstract class ExternalSorterBase : IExternalSorter
{
    protected readonly string TempDirectory;

    protected ExternalSorterBase(string tempDirectory)
    {
        TempDirectory = tempDirectory;
    }

    public abstract string Name { get; }

    public SortStatistics Sort(string inputFile, string outputFile)
    {
        Stopwatch timer = Stopwatch.StartNew();
        SortStatistics statistics = SortCore(inputFile, outputFile);
        timer.Stop();

        statistics.MethodName = Name;
        statistics.ElapsedTime = timer.Elapsed;

        return statistics;
    }

    protected abstract SortStatistics SortCore(string inputFile, string outputFile);
}
