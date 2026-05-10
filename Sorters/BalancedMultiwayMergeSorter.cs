namespace ExternalSorting.Sorters;

public class BalancedMultiwayMergeSorter : ExternalSorterBase
{
    private readonly BlockRunCreator _runCreator;
    private readonly RunMerger _runMerger = new();

    public BalancedMultiwayMergeSorter(string tempDirectory, int blockSize) : base(tempDirectory)
    {
        _runCreator = new BlockRunCreator(tempDirectory, blockSize);
    }

    public override string Name => "Збалансоване багатошляхове злиття";

    protected override SortStatistics SortCore(string inputFile, string outputFile)
    {
        Console.WriteLine("Створення відсортованих блоків...");
        List<string> runs = _runCreator.CreateSortedBlockRuns(inputFile);
        Console.WriteLine($"Створено серій: {runs.Count}");

        int passCount = 0;
        int tempFileCount = runs.Count;

        // Чотиришляхове злиття швидше зменшує кількість серій, ніж попарне.
        while (runs.Count > 1)
        {
            runs = _runMerger.MergeOnePhase(runs, 4, TempDirectory);
            tempFileCount += runs.Count;
            passCount++;
        }

        File.Copy(runs[0], outputFile, true);

        return new SortStatistics
        {
            PassCount = passCount,
            TempFileCount = tempFileCount
        };
    }
}
