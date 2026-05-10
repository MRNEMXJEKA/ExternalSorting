namespace ExternalSorting.Sorters;

public class NaturalMergeSorter : ExternalSorterBase
{
    public NaturalMergeSorter(string tempDirectory) : base(tempDirectory)
    {
    }

    public override string Name => "Метод природного злиття";

    protected override SortStatistics SortCore(string inputFile, string outputFile)
    {
        Console.WriteLine("Пошук природних серій у вхідному файлі...");

        string currentFile = Path.Combine(TempDirectory, "natural_0.bin");
        List<int> runLengths = CreateNaturalRunFile(inputFile, currentFile);

        Console.WriteLine($"Знайдено природних серій: {runLengths.Count:N0}");

        int pass = 0;
        int tempFileCount = 1;

        // Природні серії зливаються попарно, доки не залишиться одна серія.
        while (runLengths.Count > 1)
        {
            pass++;
            string nextFile = Path.Combine(TempDirectory, $"natural_{pass}.bin");
            Console.WriteLine($"Прохід {pass}: злиття {runLengths.Count:N0} серій...");

            runLengths = MergeNaturalRuns(currentFile, nextFile, runLengths);

            if (File.Exists(currentFile))
            {
                File.Delete(currentFile);
            }

            currentFile = nextFile;
            tempFileCount++;

            Console.WriteLine($"Після проходу залишилось серій: {runLengths.Count:N0}");
        }

        File.Copy(currentFile, outputFile, true);

        return new SortStatistics
        {
            PassCount = pass,
            TempFileCount = tempFileCount
        };
    }

    private static List<int> CreateNaturalRunFile(string sourceFile, string runFile)
    {
        List<int> runLengths = new List<int>();

        using BinaryReader reader = new BinaryReader(File.Open(sourceFile, FileMode.Open));
        using BinaryWriter writer = new BinaryWriter(File.Open(runFile, FileMode.Create));

        if (reader.BaseStream.Length == 0)
        {
            return runLengths;
        }

        int previous = reader.ReadInt32();
        writer.Write(previous);

        int currentRunLength = 1;

        // Нова природна серія починається тоді, коли порушується порядок.
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            int current = reader.ReadInt32();

            if (current < previous)
            {
                runLengths.Add(currentRunLength);
                currentRunLength = 0;
            }

            writer.Write(current);
            currentRunLength++;
            previous = current;
        }

        runLengths.Add(currentRunLength);
        return runLengths;
    }

    private static List<int> MergeNaturalRuns(string sourceFile, string destinationFile, List<int> runLengths)
    {
        List<int> newRunLengths = new List<int>();

        using BinaryReader reader = new BinaryReader(File.Open(sourceFile, FileMode.Open));
        using BinaryWriter writer = new BinaryWriter(File.Open(destinationFile, FileMode.Create));

        // Сусідні природні серії зливаються у більші відсортовані серії.
        for (int i = 0; i < runLengths.Count; i += 2)
        {
            int firstLength = runLengths[i];

            if (i + 1 >= runLengths.Count)
            {
                CopyRun(reader, writer, firstLength);
                newRunLengths.Add(firstLength);
                continue;
            }

            int secondLength = runLengths[i + 1];
            MergeTwoSequentialRuns(reader, writer, firstLength, secondLength);
            newRunLengths.Add(firstLength + secondLength);
        }

        return newRunLengths;
    }

    private static void CopyRun(BinaryReader reader, BinaryWriter writer, int length)
    {
        for (int i = 0; i < length; i++)
        {
            writer.Write(reader.ReadInt32());
        }
    }

    private static void MergeTwoSequentialRuns(BinaryReader reader, BinaryWriter writer, int firstLength, int secondLength)
    {
        // Перша серія буферизується, бо друга серія йде одразу після неї в тому самому файлі.
        int[] firstRun = new int[firstLength];

        for (int i = 0; i < firstLength; i++)
        {
            firstRun[i] = reader.ReadInt32();
        }

        int firstIndex = 0;
        int secondRead = 0;

        bool hasSecond = secondLength > 0;
        int secondValue = hasSecond ? reader.ReadInt32() : 0;

        if (hasSecond)
        {
            secondRead = 1;
        }

        while (firstIndex < firstLength && hasSecond)
        {
            if (firstRun[firstIndex] <= secondValue)
            {
                writer.Write(firstRun[firstIndex]);
                firstIndex++;
            }
            else
            {
                writer.Write(secondValue);

                if (secondRead < secondLength)
                {
                    secondValue = reader.ReadInt32();
                    secondRead++;
                }
                else
                {
                    hasSecond = false;
                }
            }
        }

        while (firstIndex < firstLength)
        {
            writer.Write(firstRun[firstIndex]);
            firstIndex++;
        }

        while (hasSecond)
        {
            writer.Write(secondValue);

            if (secondRead < secondLength)
            {
                secondValue = reader.ReadInt32();
                secondRead++;
            }
            else
            {
                hasSecond = false;
            }
        }
    }
}
