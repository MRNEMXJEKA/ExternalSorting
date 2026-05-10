namespace ExternalSorting.Services;

public class FileSortValidator
{
    public bool IsSorted(string fileName)
    {
        if (!File.Exists(fileName)) return false;

        using BinaryReader reader = new BinaryReader(File.Open(fileName, FileMode.Open));

        if (reader.BaseStream.Length == 0) return true;

        int previous = reader.ReadInt32();

        // Файл перевіряється послідовно шляхом порівняння сусідніх значень.
        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            int current = reader.ReadInt32();

            if (current < previous)
            {
                return false;
            }

            previous = current;
        }

        return true;
    }
}
