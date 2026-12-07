namespace JobFinder.Modules.Jobs;

/// <summary>Orden de los resultados de una ejecución (JOB-009): determinista aun con empates.</summary>
public static class ResultOrder
{
    /// <summary>Mayor puntaje, luego vista más recientemente, luego el id del grupo.</summary>
    public static List<RunResultItem> Sort(IEnumerable<RunResultItem> items) =>
    [
        .. items
            .OrderByDescending(item => item.Score)
            .ThenByDescending(item => item.FirstSeenAt)
            .ThenBy(item => item.GroupId),
    ];
}
