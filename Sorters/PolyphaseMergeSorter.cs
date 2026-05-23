namespace ExternalSorting.Sorters;

public class PolyphaseMergeSorter : ExternalSorterBase
{
    private const int TapeCount = 6;
    private const int SourceTapeCount = TapeCount - 1;
    private const int FileBufferSize = 4 * 1024 * 1024;

    public PolyphaseMergeSorter(string tempDirectory) : base(tempDirectory)
    {
    }

    public override string Name => "Багатофазне сортування";

    protected override SortStatistics SortCore(string inputFile, string outputFile)
    {
        Directory.CreateDirectory(TempDirectory);

        Tape[] tapes = CreateTapes();
        DeleteTapes(tapes);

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

        Console.WriteLine($"Початковий горизонтальний розподіл серій у {SourceTapeCount} файлів...");

        DistributionState state = DistributeInitialRuns(inputFile, tapes);

        Console.WriteLine($"Створено природних серій: {state.RealRunCount:N0}");
        Console.WriteLine($"Рівень розподілу: {state.Level}");

        if (state.RealRunCount <= 1)
        {
            CopyFirstNonEmptyTape(tapes, outputFile);
            DeleteTapes(tapes);

            return new SortStatistics
            {
                PassCount = 0,
                TempFileCount = TapeCount
            };
        }

        int phase = MergePolyphase(tapes, state);

        CopyTapeToOutput(tapes[state.TapeMap[0]], outputFile);
        DeleteTapes(tapes);

        return new SortStatistics
        {
            PassCount = phase,
            TempFileCount = TapeCount
        };
    }

    private Tape[] CreateTapes()
    {
        Tape[] tapes = new Tape[TapeCount];

        for (int i = 0; i < tapes.Length; i++)
        {
            tapes[i] = new Tape(Path.Combine(TempDirectory, $"polyphase_{i}.bin"));
        }

        return tapes;
    }

    private static DistributionState DistributeInitialRuns(string sourceFile, Tape[] tapes)
    {
        int[] idealRuns = new int[TapeCount];
        int[] dummyRuns = new int[TapeCount];
        int[] tapeMap = new int[TapeCount];

        for (int i = 0; i < SourceTapeCount; i++)
        {
            idealRuns[i] = 1;
            dummyRuns[i] = 1;
            tapeMap[i] = i;
            tapes[i].PrepareForOutput();
        }

        tapeMap[TapeCount - 1] = TapeCount - 1;
        tapes[TapeCount - 1].PrepareEmpty();

        int level = 1;
        int selectedTapeIndex = 0;
        int realRunCount = 0;

        using NaturalRunReader source = new NaturalRunReader(sourceFile);

        while (source.HasValue)
        {
            SelectNextDestination(idealRuns, dummyRuns, ref selectedTapeIndex, ref level);

            Tape destination = tapes[selectedTapeIndex];
            source.CopyRunTo(destination);
            realRunCount++;
        }

        foreach (Tape tape in tapes)
        {
            tape.CloseWriter();
        }

        return new DistributionState(idealRuns, dummyRuns, tapeMap, level, realRunCount);
    }

    private static void SelectNextDestination(
        int[] idealRuns,
        int[] dummyRuns,
        ref int selectedTapeIndex,
        ref int level)
    {
        if (dummyRuns[selectedTapeIndex] < dummyRuns[selectedTapeIndex + 1])
        {
            selectedTapeIndex++;
        }
        else
        {
            if (dummyRuns[selectedTapeIndex] == 0)
            {
                level++;
                int first = idealRuns[0];

                for (int i = 0; i < SourceTapeCount; i++)
                {
                    dummyRuns[i] = first + idealRuns[i + 1] - idealRuns[i];
                    idealRuns[i] = first + idealRuns[i + 1];
                }
            }

            selectedTapeIndex = 0;
        }

        dummyRuns[selectedTapeIndex]--;
    }

    private static int MergePolyphase(Tape[] tapes, DistributionState state)
    {
        int[] idealRuns = state.IdealRuns;
        int[] dummyRuns = state.DummyRuns;
        int[] tapeMap = state.TapeMap;
        int[] activeTapes = new int[SourceTapeCount];
        int phase = 0;
        int level = state.Level;

        while (level > 0)
        {
            phase++;

            int runMergesInPhase = idealRuns[SourceTapeCount - 1];
            int outputTape = tapeMap[TapeCount - 1];
            dummyRuns[TapeCount - 1] = 0;

            tapes[outputTape].PrepareForOutput();

            Console.WriteLine(
                $"Фаза {phase}: злиття з {SourceTapeCount} можливих джерел у f{outputTape}, операцій: {runMergesInPhase:N0}");

            for (int mergeIndex = 0; mergeIndex < runMergesInPhase; mergeIndex++)
            {
                int activeCount = 0;

                for (int i = 0; i < SourceTapeCount; i++)
                {
                    if (dummyRuns[i] > 0)
                    {
                        dummyRuns[i]--;
                    }
                    else
                    {
                        activeTapes[activeCount] = tapeMap[i];
                        activeCount++;
                    }
                }

                if (activeCount == 0)
                {
                    dummyRuns[TapeCount - 1]++;
                }
                else
                {
                    MergeOneRun(tapes, activeTapes, activeCount, tapes[outputTape]);
                }
            }

            tapes[outputTape].CloseWriter();
            RotateTapes(idealRuns, dummyRuns, tapeMap);
            level--;
        }

        return phase;
    }

    private static void MergeOneRun(Tape[] tapes, int[] activeTapes, int activeCount, Tape outputTape)
    {
        MergeInput[] inputs = new MergeInput[activeCount];
        int inputCount = 0;

        for (int i = 0; i < activeCount; i++)
        {
            Tape tape = tapes[activeTapes[i]];

            if (!tape.HasUnreadRun)
            {
                throw new InvalidOperationException("Очікувана серія у багатофазному джерелі не знайдена.");
            }

            int runLength = tape.TakeNextRunLength();
            inputs[inputCount] = new MergeInput(tape, runLength);
            inputCount++;
        }

        int outputRunLength = 0;

        while (inputCount > 0)
        {
            int minIndex = SelectMinimumInput(inputs, inputCount);
            MergeInput selected = inputs[minIndex];

            outputTape.Write(selected.Current);
            outputRunLength++;

            if (selected.MoveNext())
            {
                inputs[minIndex] = selected;
            }
            else
            {
                inputCount--;
                inputs[minIndex] = inputs[inputCount];
            }
        }

        outputTape.AddRunLength(outputRunLength);
    }

    private static int SelectMinimumInput(MergeInput[] inputs, int inputCount)
    {
        int minIndex = 0;
        int minimum = inputs[0].Current;

        for (int i = 1; i < inputCount; i++)
        {
            if (inputs[i].Current < minimum)
            {
                minimum = inputs[i].Current;
                minIndex = i;
            }
        }

        return minIndex;
    }

    private static void RotateTapes(int[] idealRuns, int[] dummyRuns, int[] tapeMap)
    {
        int oldOutputTape = tapeMap[TapeCount - 1];
        int oldOutputDummyRuns = dummyRuns[TapeCount - 1];
        int lastIdealRunCount = idealRuns[SourceTapeCount - 1];

        for (int i = TapeCount - 1; i >= 1; i--)
        {
            tapeMap[i] = tapeMap[i - 1];
            dummyRuns[i] = dummyRuns[i - 1];
            idealRuns[i] = idealRuns[i - 1] - lastIdealRunCount;
        }

        tapeMap[0] = oldOutputTape;
        dummyRuns[0] = oldOutputDummyRuns;
        idealRuns[0] = lastIdealRunCount;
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

    private static void CopyFirstNonEmptyTape(Tape[] tapes, string outputFile)
    {
        Tape? tape = tapes.FirstOrDefault(item => item.RunCount > 0);

        if (tape is null)
        {
            using (CreateWriter(outputFile))
            {
            }

            return;
        }

        CopyTapeToOutput(tape, outputFile);
    }

    private static void CopyTapeToOutput(Tape tape, string outputFile)
    {
        tape.CloseReader();
        tape.CloseWriter();

        using FileStream source = new FileStream(
            tape.Path,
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

    private static void DeleteTapes(Tape[] tapes)
    {
        foreach (Tape tape in tapes)
        {
            tape.Dispose();

            if (File.Exists(tape.Path))
            {
                File.Delete(tape.Path);
            }
        }
    }

    private sealed record DistributionState(
        int[] IdealRuns,
        int[] DummyRuns,
        int[] TapeMap,
        int Level,
        int RealRunCount);

    private sealed class NaturalRunReader : IDisposable
    {
        private readonly BinaryReader _reader;

        public NaturalRunReader(string file)
        {
            _reader = CreateReader(file);
            HasValue = TryReadNext(out int value);
            Current = value;
        }

        public bool HasValue { get; private set; }

        public int Current { get; private set; }

        public void CopyRunTo(Tape tape)
        {
            int runLength = 0;

            while (HasValue)
            {
                int value = Current;
                tape.Write(value);
                runLength++;

                if (!TryReadNext(out int nextValue))
                {
                    HasValue = false;
                    break;
                }

                Current = nextValue;

                if (nextValue < value)
                {
                    break;
                }
            }

            tape.AddRunLength(runLength);
        }

        public void Dispose()
        {
            _reader.Dispose();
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

    private sealed class Tape : IDisposable
    {
        private readonly List<int> _runLengths = new List<int>();
        private BinaryReader? _reader;
        private BinaryWriter? _writer;
        private int _nextRunIndex;

        public Tape(string path)
        {
            Path = path;
        }

        public string Path { get; }

        public int RunCount => _runLengths.Count;

        public bool HasUnreadRun => _nextRunIndex < _runLengths.Count;

        public void PrepareEmpty()
        {
            CloseReader();
            CloseWriter();
            _runLengths.Clear();
            _nextRunIndex = 0;

            using (CreateWriter(Path))
            {
            }
        }

        public void PrepareForOutput()
        {
            CloseReader();
            CloseWriter();
            _runLengths.Clear();
            _nextRunIndex = 0;
            _writer = CreateWriter(Path);
        }

        public void AddRunLength(int length)
        {
            if (length <= 0)
            {
                return;
            }

            _runLengths.Add(length);
        }

        public int TakeNextRunLength()
        {
            int length = _runLengths[_nextRunIndex];
            _nextRunIndex++;
            return length;
        }

        public int Read()
        {
            _reader ??= CreateReader(Path);
            return _reader.ReadInt32();
        }

        public void Write(int value)
        {
            if (_writer is null)
            {
                throw new InvalidOperationException("Стрічка не відкрита для запису.");
            }

            _writer.Write(value);
        }

        public void CloseReader()
        {
            _reader?.Dispose();
            _reader = null;
        }

        public void CloseWriter()
        {
            _writer?.Dispose();
            _writer = null;
        }

        public void Dispose()
        {
            CloseReader();
            CloseWriter();
        }
    }

    private struct MergeInput
    {
        private readonly Tape _tape;
        private int _remaining;

        public MergeInput(Tape tape, int runLength)
        {
            _tape = tape;
            _remaining = runLength - 1;
            Current = tape.Read();
        }

        public int Current { get; private set; }

        public bool MoveNext()
        {
            if (_remaining == 0)
            {
                return false;
            }

            Current = _tape.Read();
            _remaining--;

            return true;
        }
    }
}
