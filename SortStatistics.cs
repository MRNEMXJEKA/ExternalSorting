namespace ExternalSortingVariant7Simple;

public class SortStatistics
{
    public string MethodName { get; set; } = string.Empty;
    public TimeSpan ElapsedTime { get; set; }
    public int PassCount { get; set; }
    public int TempFileCount { get; set; }
    public bool IsSorted { get; set; }
}
