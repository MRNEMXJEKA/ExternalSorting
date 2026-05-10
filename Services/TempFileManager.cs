namespace ExternalSortingVariant7Simple.Services;

public class TempFileManager
{
    private readonly string _tempDirectory;

    public TempFileManager(string tempDirectory)
    {
        _tempDirectory = tempDirectory;
    }

    public void Recreate()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, true);
        }

        Directory.CreateDirectory(_tempDirectory);
    }
}
