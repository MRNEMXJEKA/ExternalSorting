namespace ExternalSorting.Sorters;

public class NaturalMergeSorter : ExternalSorterBase
{
    private const int FileBufferSize = 4 * 1024 * 1024;

    public NaturalMergeSorter(string tempDirectory) : base(tempDirectory)
    {
    }

    public override string Name => "Метод природного злиття";

    protected override SortStatistics SortCore(string inputFile, string outputFile)
    {
        Directory.CreateDirectory(TempDirectory);

        string firstTape = Path.Combine(TempDirectory, "natural_a.bin");
        string secondTape = Path.Combine(TempDirectory, "natural_b.bin");

        DeleteIfExists(firstTape);
        DeleteIfExists(secondTape);

        if (new FileInfo(inputFile).Length == 0)
        {
            using (CreateWriter(outputFile))
            {   
            }

            return new SortStatistics
            {
                PassCount = 0,
                TempFileCount = 0
            };
        }

        CopySourceToWorkFile(inputFile, outputFile);

        Console.WriteLine("Сортування природним злиттям максимальних серій...");

        int pass = 0;

        while (true)
        {
            Console.WriteLine("Фаза розподілу: серії з C у A та B...");
            int sourceRunCount = DistributeRuns(outputFile, firstTape, secondTape);

            Console.WriteLine($"Знайдено природних серій: {sourceRunCount:N0}");

            if (sourceRunCount <= 1)
            {
                break;
            }

            pass++;
            Console.WriteLine($"Прохід {pass}, фаза злиття: серії з A та B у C...");

            int mergedRunCount = MergeDistributedRuns(firstTape, secondTape, outputFile);

            Console.WriteLine($"Після проходу залишилось серій: {mergedRunCount:N0}");

            if (mergedRunCount <= 1)
            {
                break;
            }
        }

        DeleteIfExists(firstTape);
        DeleteIfExists(secondTape);

        return new SortStatistics
        {
            PassCount = pass,
            TempFileCount = 2
        };
    }

    private static int DistributeRuns(string sourceFile, string firstTape, string secondTape)
    {
        using RunReader source = new RunReader(sourceFile);
        using BinaryWriter firstWriter = CreateWriter(firstTape);
        using BinaryWriter secondWriter = CreateWriter(secondTape);

        int runCount = 0;
        bool writeToFirstTape = true;

        while (source.HasValue)
        {
            BinaryWriter destination = writeToFirstTape ? firstWriter : secondWriter;
            CopyRun(source, destination);

            runCount++;
            writeToFirstTape = !writeToFirstTape;
        }

        return runCount;
    }

    private static int MergeDistributedRuns(string firstTape, string secondTape, string destinationFile)
    {
        using RunReader first = new RunReader(firstTape);
        using RunReader second = new RunReader(secondTape);
        using RunWriter destination = new RunWriter(destinationFile);

        while (first.HasValue && second.HasValue)
        {
            MergeRun(first, second, destination);
        }

        while (first.HasValue)
        {
            CopyRun(first, destination);
        }

        while (second.HasValue)
        {
            CopyRun(second, destination);
        }

        return destination.RunCount;
    }

    private static void MergeRun(RunReader first, RunReader second, RunWriter destination)
    {
        bool firstRunEnded = false;
        bool secondRunEnded = false;

        while (first.HasValue && second.HasValue && !firstRunEnded && !secondRunEnded)
        {
            if (first.Current <= second.Current)
            {
                firstRunEnded = first.CopyCurrentTo(destination);
            }
            else
            {
                secondRunEnded = second.CopyCurrentTo(destination);
            }
        }

        if (firstRunEnded)
        {
            CopyRun(second, destination);
        }
        else if (secondRunEnded)
        {
            CopyRun(first, destination);
        }
    }

    private static void CopyRun(RunReader source, BinaryWriter destination)
    {
        while (source.HasValue)
        {
            bool runEnded = source.CopyCurrentTo(destination);

            if (runEnded)
            {
                break;
            }
        }
    }

    private static void CopyRun(RunReader source, RunWriter destination)
    {
        while (source.HasValue)
        {
            bool runEnded = source.CopyCurrentTo(destination);

            if (runEnded)
            {
                break;
            }
        }
    }

    private static BinaryReader CreateReader(string file)
    {
        FileStream stream = new FileStream(
            file,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            FileBufferSize,
            FileOptions.SequentialScan);

        return new BinaryReader(stream);
    }

    private static BinaryWriter CreateWriter(string file)
    {
        FileStream stream = new FileStream(
            file,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            FileBufferSize,
            FileOptions.SequentialScan);

        return new BinaryWriter(stream);
    }

    private static void CopySourceToWorkFile(string sourceFile, string workFile)
    {
        if (Path.GetFullPath(sourceFile).Equals(Path.GetFullPath(workFile), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }   

        using FileStream source = new FileStream(
            sourceFile,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            FileBufferSize,
            FileOptions.SequentialScan);

        using FileStream destination = new FileStream(
            workFile,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            FileBufferSize,
            FileOptions.SequentialScan);

        source.CopyTo(destination, FileBufferSize);
    }

    private static void DeleteIfExists(string file)
    {
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }

    private sealed class RunReader : IDisposable
    {
        private readonly BinaryReader _reader;

        public RunReader(string file)
        {
            _reader = CreateReader(file);
            HasValue = TryReadNext(out int value);
            Current = value;
        }

        public bool HasValue { get; private set; }

        public int Current { get; private set; }

        public bool CopyCurrentTo(BinaryWriter writer)
        {
            int value = Current;
            writer.Write(value);

            return MoveNextAfter(value);
        }

        public bool CopyCurrentTo(RunWriter writer)
        {
            int value = Current;
            writer.Write(value);

            return MoveNextAfter(value);
        }

        public void Dispose()
        {
            _reader.Dispose();
        }

        private bool MoveNextAfter(int previousValue)
        {
            if (!TryReadNext(out int nextValue))
            {
                HasValue = false;
                return true;
            }

            Current = nextValue;
            HasValue = true;

            return nextValue < previousValue;
        }

        private bool TryReadNext(out int value)
        {
            if (_reader.BaseStream.Position >= _reader.BaseStream.Length)
            {
                value = 0;
                return false;
            }

            value = _reader.ReadInt32();
            return true;
        }
    }

    private sealed class RunWriter : IDisposable
    {
        private readonly BinaryWriter _writer;
        private bool _hasLastValue;
        private int _lastValue;

        public RunWriter(string file)
        {
            _writer = CreateWriter(file);
        }

        public int RunCount { get; private set; }

        public void Write(int value)
        {
            if (!_hasLastValue || value < _lastValue)
            {
                RunCount++;
            }

            _writer.Write(value);
            _lastValue = value;
            _hasLastValue = true;
        }

        public void Dispose()
        {
            _writer.Dispose();
        }
    }
}
