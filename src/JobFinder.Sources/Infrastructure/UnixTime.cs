namespace JobFinder.Sources.Infrastructure;

/// <summary>Fechas en segundos Unix de las fuentes; fuera de rango es desconocido, no una excepción.</summary>
internal static class UnixTime
{
    private const long MinSeconds = -62_135_596_800; // DateTimeOffset.MinValue
    private const long MaxSeconds = 253_402_300_799; // DateTimeOffset.MaxValue

    /// <summary>Convierte <paramref name="seconds"/>; <c>null</c> si falta o no cabe en <see cref="DateTimeOffset"/>.</summary>
    internal static DateTimeOffset? FromSeconds(long? seconds) =>
        seconds is >= MinSeconds and <= MaxSeconds ? DateTimeOffset.FromUnixTimeSeconds(seconds.Value) : null;
}
