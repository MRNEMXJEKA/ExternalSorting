namespace ExternalSorting.Sorters;

public class PolyphaseMergeSorter : ExternalSorterBase
{
    private readonly BlockRunCreator _runCreator;
    private readonly RunMerger _runMerger = new();

    public PolyphaseMergeSorter(string tempDirectory, int blockSize) : base(tempDirectory)
    {
        _runCreator = new BlockRunCreator(tempDirectory, blockSize);
    }

    public override string Name => "Багатофазне сортування";

    protected override SortStatistics SortCore(string inputFile, string outputFile)
    {
        Console.WriteLine("Створення відсортованих блоків...");
        List<string> runs = _runCreator.CreateSortedBlockRuns(inputFile);

        Console.WriteLine($"Створено серій: {runs.Count}");
        Console.WriteLine("Нерівномірний розподіл серій за схемою Фібоначчі...");

        Queue<string?> fileA = new Queue<string?>();
        Queue<string?> fileB = new Queue<string?>();
        Queue<string?> fileC = new Queue<string?>();

        // Серії розподіляються нерівномірно для імітації багатофазної схеми.
        DistributeRunsForPolyphase(runs, fileA, fileB);

        int phase = 0;
        int tempFileCount = runs.Count;

        // У кожній фазі дві непорожні черги зливаються у порожню.
        while (CountRealRuns(fileA, fileB, fileC) > 1)
        {
            phase++;
            Console.WriteLine($"Фаза {phase}: A={fileA.Count}, B={fileB.Count}, C={fileC.Count}");

            int createdFiles;

            if (fileA.Count == 0) createdFiles = MergePolyphaseStep(fileB, fileC, fileA);
            else if (fileB.Count == 0) createdFiles = MergePolyphaseStep(fileA, fileC, fileB);
            else createdFiles = MergePolyphaseStep(fileA, fileB, fileC);

            tempFileCount += createdFiles;
        }

        string result = GetLastRealRun(fileA, fileB, fileC);
        File.Copy(result, outputFile, true);

        return new SortStatistics
        {
            PassCount = phase,
            TempFileCount = tempFileCount
        };
    }

    private static void DistributeRunsForPolyphase(List<string> runs, Queue<string?> first, Queue<string?> second)
    {
        int a = 1;
        int b = 1;

        // Кількості, близькі до чисел Фібоначчі, зменшують число фіктивних серій.
        while (a + b < runs.Count)
        {
            int next = a + b;
            a = b;
            b = next;
        }

        int firstCount = b;
        int secondCount = a;
        int index = 0;

        for (int i = 0; i < firstCount; i++)
        {
            first.Enqueue(index < runs.Count ? runs[index++] : null);
        }

        for (int i = 0; i < secondCount; i++)
        {
            second.Enqueue(index < runs.Count ? runs[index++] : null);
        }
    }

    private int MergePolyphaseStep(Queue<string?> input1, Queue<string?> input2, Queue<string?> output)
    {
        int operations = Math.Min(input1.Count, input2.Count);
        int createdFiles = 0;

        for (int i = 0; i < operations; i++)
        {
            string? first = input1.Dequeue();
            string? second = input2.Dequeue();

            // Null означає фіктивну серію: вона бере участь у фазі, але не має файлу.
            if (first == null && second == null)
            {
                output.Enqueue(null);
            }
            else if (first == null)
            {
                output.Enqueue(second);
            }
            else if (second == null)
            {
                output.Enqueue(first);
            }
            else
            {
                string merged = Path.Combine(TempDirectory, $"poly_{Guid.NewGuid():N}.bin");
                _runMerger.MergeGroup(new List<string> { first, second }, merged);
                output.Enqueue(merged);
                createdFiles++;

                File.Delete(first);
                File.Delete(second);
            }
        }

        return createdFiles;
    }

    private static int CountRealRuns(params Queue<string?>[] queues)
    {
        int count = 0;

        foreach (Queue<string?> queue in queues)
        {
            foreach (string? item in queue)
            {
                if (item != null) count++;
            }
        }

        return count;
    }

    private static string GetLastRealRun(params Queue<string?>[] queues)
    {
        foreach (Queue<string?> queue in queues)
        {
            foreach (string? item in queue)
            {
                if (item != null) return item;
            }
        }

        throw new InvalidOperationException("Результуюча серія не знайдена.");
    }
}
