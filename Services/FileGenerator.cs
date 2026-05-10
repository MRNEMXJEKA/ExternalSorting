namespace ExternalSorting.Services;

public class FileGenerator
{
    public void Generate(string filePath, int count)
    {
        Random random = new Random();

        using BinaryWriter writer = new BinaryWriter(File.Open(filePath, FileMode.Create));

        // Числа генеруються по одному, тому весь масив не зберігається в пам'яті.
        for (int i = 0; i < count; i++)
        {
            writer.Write(random.Next(0, int.MaxValue));

            if ((i + 1) % 1_000_000 == 0)
            {
                Console.WriteLine($"Згенеровано {i + 1:N0} елементів...");
            }
        }

        Console.WriteLine($"Файл {filePath} створено. Кількість елементів: {count:N0}");
        Console.WriteLine($"Повний шлях: {Path.GetFullPath(filePath)}");
    }
}
