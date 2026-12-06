namespace JobFinder.Sources.Infrastructure;

/// <summary>Elige la URL para aplicar y la de detalle (SRC-002).</summary>
public static class ApplyLinks
{
    /// <summary>
    /// Si la fuente da el formulario directo del ATS en <c>https</c>, ese es <c>Apply</c> y la página
    /// del agregador queda en <c>Detail</c>. Sin ATS directo <c>https</c>, la página del agregador es
    /// <c>Apply</c> y el enlace directo, si lo hay, queda en <c>Detail</c>: una URL <c>http</c> haría
    /// descartar la oferta entera. Las URL que no son absolutas <c>http(s)</c> se ignoran.
    /// </summary>
    public static (Uri? Apply, Uri? Detail) Choose(string? directAtsUrl, string? boardPageUrl)
    {
        Uri? direct = ParseWeb(directAtsUrl);
        Uri? board = ParseWeb(boardPageUrl);
        (Uri? apply, Uri? detail) = direct is null || (!IsHttps(direct) && board is not null && IsHttps(board))
            ? (board, direct)
            : (direct, board);
        return (apply, detail == apply ? null : detail);
    }

    private static bool IsHttps(Uri uri) => uri.Scheme == Uri.UriSchemeHttps;

    private static Uri? ParseWeb(string? value) =>
        Uri.TryCreate(value?.Trim(), UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri
            : null;
}
