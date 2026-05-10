namespace ExternalSorting.Sorters;

public class RunMerger
{
    public void MergeGroup(List<string> files, string outputFile)
    {
        List<BinaryReader> readers = new List<BinaryReader>();
        PriorityQueue<(int Value, int ReaderIndex), int> queue = new PriorityQueue<(int, int), int>();

        try
        {
            // Перше значення кожної серії додається до пріоритетної черги.
            for (int i = 0; i < files.Count; i++)
            {
                BinaryReader reader = new BinaryReader(File.Open(files[i], FileMode.Open));
                readers.Add(reader);

                if (reader.BaseStream.Position < reader.BaseStream.Length)
                {
                    int value = reader.ReadInt32();
                    queue.Enqueue((value, i), value);
                }
            }

            using BinaryWriter writer = new BinaryWriter(File.Open(outputFile, FileMode.Create));

            // Завжди записується найменше доступне значення, після чого з тієї
            // самої серії зчитується наступне.
            while (queue.Count > 0)
            {
                var item = queue.Dequeue();
                writer.Write(item.Value);

                BinaryReader reader = readers[item.ReaderIndex];

                if (reader.BaseStream.Position < reader.BaseStream.Length)
                {
                    int nextValue = reader.ReadInt32();
                    queue.Enqueue((nextValue, item.ReaderIndex), nextValue);
                }
            }
        }
        finally
        {
            foreach (BinaryReader reader in readers)
            {
                reader.Dispose();
            }
        }
    }

    public List<string> MergeOnePhase(List<string> runs, int groupSize, string tempDirectory)
    {
        List<string> newRuns = new List<string>();

        for (int i = 0; i < runs.Count; i += groupSize)
        {
            // Один прохід зливає сусідні серії у меншу кількість файлів.
            List<string> group = runs.GetRange(i, Math.Min(groupSize, runs.Count - i));
            string output = Path.Combine(tempDirectory, $"merged_{Guid.NewGuid():N}.bin");

            MergeGroup(group, output);
            newRuns.Add(output);

            foreach (string file in group)
            {
                File.Delete(file);
            }
        }

        Console.WriteLine($"Після проходу залишилось серій: {newRuns.Count}");
        return newRuns;
    }
}
