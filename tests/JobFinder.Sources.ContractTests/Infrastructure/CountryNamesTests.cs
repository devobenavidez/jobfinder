using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;

namespace JobFinder.Sources.ContractTests.Infrastructure;

/// <summary>Tabla compartida de nombres de país en inglés → ISO alfa-2 (Himalayas, Get on Board).</summary>
public sealed class CountryNamesTests
{
    [Fact]
    public void SRC_004_country_name_table_covers_every_iso_code_with_valid_codes()
    {
        CountryNames.Codes.Should().AllSatisfy(c => CountryCodes.IsValid(c).Should().BeTrue($"'{c}' debe ser ISO alfa-2"));
        CountryCodes.All.Except(CountryNames.Codes).Should().BeEmpty("cada país asignado debe tener al menos un nombre");
    }

    [Theory]
    [InlineData("Colombia", "CO")]
    [InlineData("  chile ", "CL")]
    [InlineData("South Korea", "KR")]
    [InlineData("Remote", null)]
    [InlineData(null, null)]
    public void SRC_004_country_names_map_to_iso_or_null(string? name, string? expected) =>
        CountryNames.ToCode(name).Should().Be(expected);
}
