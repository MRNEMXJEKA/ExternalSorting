namespace ExternalSorting.Sorters;

public class BalancedMultiwayMergeSorter : ExternalSorterBase
{
    private const int WayCount = 4;
    private const int FileBufferSize = 4 * 1024 * 1024;

    public BalancedMultiwayMergeSorter(string tempDirectory) : base(tempDirectory)
    {
    }

    public override string Name => "Збалансоване багатошляхове злиття";

    protected override SortStatistics SortCore(string inputFile, string outputFile)
    {
        Directory.CreateDirectory(TempDirectory);

        string[] firstGroup = CreateTapeGroup(0);
        string[] secondGroup = CreateTapeGroup(1);

        DeleteTapes(firstGroup);
        DeleteTapes(secondGroup);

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

        Console.WriteLine($"Початковий розподіл природних серій у {WayCount} файлів...");
        int runCount = DistributeInitialRuns(inputFile, firstGroup);

        Console.WriteLine($"Створено природних серій: {runCount:N0}");

        string[] sourceGroup = firstGroup;
        string[] destinationGroup = secondGroup;
        int pass = 0;

        while (runCount > 1)
        {
            pass++;

            Console.WriteLine($"Прохід {pass}: {WayCount}-шляхове злиття серій...");
            runCount = MergeOnePass(sourceGroup, destinationGroup, runCount);

            Console.WriteLine($"Після проходу залишилось серій: {runCount:N0}");

            (sourceGroup, destinationGroup) = (destinationGroup, sourceGroup);
        }

        CopyFirstNonEmptyTape(sourceGroup, outputFile);
        DeleteTapes(firstGroup);
        DeleteTapes(secondGroup);

        return new SortStatistics
        {
            PassCount = pass,
            TempFileCount = WayCount * 2
        };
    }

    private string[] CreateTapeGroup(int groupIndex)
    {
        string[] files = new string[WayCount];

        for (int i = 0; i < files.Length; i++)
        {
            files[i] = Path.Combine(TempDirectory, $"balanced_{groupIndex}_{i}.bin");
        }

        return files;
    }

    private static int DistributeInitialRuns(string sourceFile, string[] destinationFiles)
    {
        using RunReader source = new RunReader(sourceFile);
        using TapeWriterSet writers = new TapeWriterSet(destinationFiles);

        int runCount = 0;
        int destinationIndex = 0;

        while (source.HasValue)
        {
            CopyRun(source, writers.GetPlainWriter(destinationIndex));

            runCount++;
            destinationIndex++;

            if (destinationIndex == destinationFiles.Length)
            {
                destinationIndex = 0;
            }
        }

        return runCount;
    }

    private static int MergeOnePass(string[] sourceFiles, string[] destinationFiles, int previousRunCount)
    {
        int sourceCount = Math.Min(previousRunCount, sourceFiles.Length);

        using TapeReaderSet readers = new TapeReaderSet(sourceFiles, sourceCount);
        using TapeWriterSet writers = new TapeWriterSet(destinationFiles, readers.Count);

        int activeSourceCount = readers.Count;
        int destinationCount = activeSourceCount;
        int[] activeMap = new int[sourceFiles.Length];

        for (int i = 0; i < activeSourceCount; i++)
        {
            activeMap[i] = i;
        }

        int outputRunCount = 0;
        int destinationIndex = 0;

        while (activeSourceCount > 0)
        {
            outputRunCount++;

            int selectableSourceCount = activeSourceCount;

            while (selectableSourceCount > 0)
            {
                int selectedMapIndex = SelectMinimumReader(readers, activeMap, selectableSourceCount);
                RunState state = readers[activeMap[selectedMapIndex]].CopyCurrentTo(writers.GetRunWriter(destinationIndex));

                if (state == RunState.EndOfFile)
                {
                    activeSourceCount--;
                    selectableSourceCount--;
                    activeMap[selectedMapIndex] = activeMap[selectableSourceCount];
                    activeMap[selectableSourceCount] = activeMap[activeSourceCount];
                }
                else if (state == RunState.EndOfRun)
                {
                    selectableSourceCount--;
                    (activeMap[selectedMapIndex], activeMap[selectableSourceCount]) =
                        (activeMap[selectableSourceCount], activeMap[selectedMapIndex]);
                }
            }

            destinationIndex++;

            if (destinationIndex == destinationCount)
            {
                destinationIndex = 0;
            }
        }

        int physicalRunCount = writers.RunCount;
        return physicalRunCount == 0 ? outputRunCount : physicalRunCount;
    }

    private static int SelectMinimumReader(TapeReaderSet readers, int[] activeMap, int selectableSourceCount)
    {
        int selectedMapIndex = 0;
        int minimumValue = readers[activeMap[0]].Current;

        for (int i = 1; i < selectableSourceCount; i++)
        {
            int currentValue = readers[activeMap[i]].Current;

            if (currentValue < minimumValue)
            {
                minimumValue = currentValue;
                selectedMapIndex = i;
            }
        }

        return selectedMapIndex;
    }

    private static void CopyRun(RunReader source, BinaryWriter destination)
    {
        while (source.HasValue)
        {
            RunState state = source.CopyCurrentTo(destination);

            if (state != RunState.SameRun)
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

    private static void CopyFirstNonEmptyTape(string[] sourceFiles, string outputFile)
    {
        string? sortedFile = sourceFiles.FirstOrDefault(file => new FileInfo(file).Length > 0);

        if (sortedFile is null)
        {
            using (CreateWriter(outputFile))
            {
            }

            return;
        }

        using FileStream source = new FileStream(
            sortedFile,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            FileBufferSize,
            FileOptions.SequentialScan);

        using FileStream destination = new FileStream(
            outputFile,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            FileBufferSize,
            FileOptions.SequentialScan);

        source.CopyTo(destination, FileBufferSize);
    }

    private static void DeleteTapes(string[] files)
    {
        foreach (string file in files)
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }

    private enum RunState
    {
        SameRun,
        EndOfRun,
        EndOfFile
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

        public RunState CopyCurrentTo(BinaryWriter writer)
        {
            int value = Current;
            writer.Write(value);

            return MoveNextAfter(value);
        }

        public RunState CopyCurrentTo(RunWriter writer)
        {
            int value = Current;
            writer.Write(value);

            return MoveNextAfter(value);
        }

        public void Dispose()
        {
            _reader.Dispose();
        }

        private RunState MoveNextAfter(int previousValue)
        {
            if (!TryReadNext(out int nextValue))
            {
                HasValue = false;
                return RunState.EndOfFile;
            }

            Current = nextValue;
            HasValue = true;

            return nextValue < previousValue ? RunState.EndOfRun : RunState.SameRun;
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

    private sealed class TapeReaderSet : IDisposable
    {
        private readonly List<RunReader> _readers = new List<RunReader>();

        public TapeReaderSet(string[] files, int count)
        {
            for (int i = 0; i < count; i++)
            {
                RunReader reader = new RunReader(files[i]);

                if (reader.HasValue)
                {
                    _readers.Add(reader);
                }
                else
                {
                    reader.Dispose();
                }
            }
        }

        public int Count => _readers.Count;

        public RunReader this[int index] => _readers[index];

        public void Dispose()
        {
            foreach (RunReader reader in _readers)
            {
                reader.Dispose();
            }
        }
    }

    private sealed class TapeWriterSet : IDisposable
    {
        private readonly RunWriter[] _runWriters;
        private readonly BinaryWriter[] _plainWriters;

        public TapeWriterSet(string[] files)
        {
            _plainWriters = new BinaryWriter[files.Length];
            _runWriters = [];

            for (int i = 0; i < files.Length; i++)
            {
                _plainWriters[i] = CreateWriter(files[i]);
            }
        }

        public TapeWriterSet(string[] files, int count)
        {
            _plainWriters = [];
            _runWriters = new RunWriter[count];

            for (int i = 0; i < count; i++)
            {
                _runWriters[i] = new RunWriter(files[i]);
            }

            for (int i = count; i < files.Length; i++)
            {
                using (CreateWriter(files[i]))
                {
                }
            }
        }

        public BinaryWriter GetPlainWriter(int index)
        {
            return _plainWriters[index];
        }

        public RunWriter GetRunWriter(int index)
        {
            return _runWriters[index];
        }

        public int RunCount => _runWriters.Sum(writer => writer.RunCount);

        public void Dispose()
        {
            foreach (BinaryWriter writer in _plainWriters)
            {
                writer.Dispose();
            }

            foreach (RunWriter writer in _runWriters)
            {
                writer.Dispose();
            }
        }
    }
}
