using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Jobs.Matching;

/// <summary>
/// Qué países contiene cada región del vocabulario (JOB-002): <c>CO</c> está en <c>LATAM</c> y en
/// <c>AMERICAS</c>. <c>WORLDWIDE</c> contiene a todos y no se lista. Una región que no contiene al país
/// de residencia no lo hace elegible.
/// </summary>
public static class RegionMembership
{
    private static readonly string[] Latam =
        ["AR", "BO", "BR", "CL", "CO", "CR", "CU", "DO", "EC", "GT", "HN", "HT", "MX", "NI", "PA", "PE", "PR", "PY", "SV", "UY", "VE"];

    private static readonly string[] NorthAmerica = ["US", "CA"];

    private static readonly string[] Caribbean =
        ["AG", "AI", "AW", "BB", "BL", "BM", "BQ", "BS", "BZ", "CW", "DM", "FK", "GD", "GF", "GL", "GP", "GY", "JM", "KN", "KY",
         "LC", "MF", "MQ", "MS", "PM", "SR", "SX", "TC", "TT", "VC", "VG", "VI"];

    private static readonly string[] Europe =
        ["AD", "AL", "AT", "AX", "BA", "BE", "BG", "BY", "CH", "CY", "CZ", "DE", "DK", "EE", "ES", "FI", "FO", "FR", "GB", "GG",
         "GI", "GR", "HR", "HU", "IE", "IM", "IS", "IT", "JE", "LI", "LT", "LU", "LV", "MC", "MD", "ME", "MK", "MT", "NL", "NO",
         "PL", "PT", "RO", "RS", "RU", "SE", "SI", "SJ", "SK", "SM", "UA", "VA"];

    private static readonly string[] MiddleEastAndAfrica =
        ["AE", "AM", "AZ", "BH", "GE", "IL", "IQ", "IR", "JO", "KW", "LB", "OM", "PS", "QA", "SA", "SY", "TR", "YE",
         "AO", "BF", "BI", "BJ", "BW", "CD", "CF", "CG", "CI", "CM", "CV", "DJ", "DZ", "EG", "EH", "ER", "ET", "GA", "GH", "GM",
         "GN", "GQ", "GW", "KE", "KM", "LR", "LS", "LY", "MA", "MG", "ML", "MR", "MU", "MW", "MZ", "NA", "NE", "NG", "RE", "RW",
         "SC", "SD", "SH", "SL", "SN", "SO", "SS", "ST", "SZ", "TD", "TG", "TN", "TZ", "UG", "YT", "ZA", "ZM", "ZW"];

    private static readonly string[] Apac =
        ["AF", "AS", "AU", "BD", "BN", "BT", "CC", "CK", "CN", "CX", "FJ", "FM", "GU", "HK", "ID", "IN", "JP", "KG", "KH", "KI",
         "KP", "KR", "KZ", "LA", "LK", "MH", "MM", "MN", "MO", "MP", "MV", "MY", "NC", "NF", "NP", "NR", "NU", "NZ", "PF", "PG",
         "PH", "PK", "PW", "SB", "SG", "TH", "TJ", "TK", "TL", "TM", "TO", "TV", "TW", "UZ", "VN", "VU", "WF", "WS"];

    /// <summary>Países de cada región (sin <c>WORLDWIDE</c>).</summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> Countries { get; } =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [Regions.Latam] = Set(Latam),
            [Regions.NorthAmerica] = Set(NorthAmerica),
            [Regions.Americas] = Set([.. Latam, .. NorthAmerica, .. Caribbean]),
            [Regions.Europe] = Set(Europe),
            [Regions.Emea] = Set([.. Europe, .. MiddleEastAndAfrica]),
            [Regions.Apac] = Set(Apac),
        };

    /// <summary>Si <paramref name="region"/> contiene a <paramref name="country"/>; <c>WORLDWIDE</c> contiene a todos.</summary>
    public static bool Contains(string region, string country) =>
        region == Regions.Worldwide || (Countries.TryGetValue(region, out IReadOnlySet<string>? countries) && countries.Contains(country));

    private static HashSet<string> Set(string[] codes) => new(codes, StringComparer.Ordinal);
}
