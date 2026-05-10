namespace ExternalSortingVariant7Simple.Sorters;

public interface IExternalSorter
{
    string Name { get; }
    SortStatistics Sort(string inputFile, string outputFile);
}
