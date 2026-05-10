namespace ExternalSorting.Sorters;

public class BlockRunCreator
{
    private readonly string _tempDirectory;
    private readonly int _blockSize;

    public BlockRunCreator(string tempDirectory, int blockSize)
    {
        _tempDirectory = tempDirectory;
        _blockSize = blockSize;
    }

    public List<string> CreateSortedBlockRuns(string sourceFile)
    {
        List<string> runs = new List<string>();
        List<int> block = new List<int>(_blockSize);

        using BinaryReader reader = new BinaryReader(File.Open(sourceFile, FileMode.Open));

        // Зчитується обмежений блок, сортується в пам'яті та зберігається як серія.
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            block.Add(reader.ReadInt32());

            if (block.Count == _blockSize)
            {
                SaveSortedRun(block, runs);
                Console.WriteLine($"Створено блоків: {runs.Count}");
                block.Clear();
            }
        }

        if (block.Count > 0)
        {
            SaveSortedRun(block, runs);
        }

        return runs;
    }

    private void SaveSortedRun(List<int> block, List<string> runs)
    {
        // Кожна тимчасова серія сортується перед записом на диск.
        block.Sort();

        string path = Path.Combine(_tempDirectory, $"run_{runs.Count}.bin");
        runs.Add(path);

        using BinaryWriter writer = new BinaryWriter(File.Open(path, FileMode.Create));

        foreach (int value in block)
        {
            writer.Write(value);
        }
    }
}
