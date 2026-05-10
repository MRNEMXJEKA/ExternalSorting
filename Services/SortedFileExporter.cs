namespace ExternalSortingVariant7Simple.Services;

public class SortedFileExporter
{
    public void ExportBinaryToText(string binaryFile, string textFile)
    {
        using BinaryReader reader = new BinaryReader(File.Open(binaryFile, FileMode.Open));
        using StreamWriter writer = new StreamWriter(File.Open(textFile, FileMode.Create));

        while (reader.BaseStream.Position < reader.BaseStream.Length)
        {
            writer.WriteLine(reader.ReadInt32());
        }
    }
}
