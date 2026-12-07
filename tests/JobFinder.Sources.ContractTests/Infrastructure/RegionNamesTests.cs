using JobFinder.Sources.Abstractions;
using JobFinder.Sources.Infrastructure;

namespace JobFinder.Sources.ContractTests.Infrastructure;

/// <summary>Tabla compartida de nombres de región → vocabulario cerrado (Jobicy, Remotive).</summary>
public sealed class RegionNamesTests
{
    [Theory]
    [InlineData("Worldwide", Regions.Worldwide)]
    [InlineData("anywhere", Regions.Worldwide)]
    [InlineData(" Americas ", Regions.Americas)]
    [InlineData("Latin America", Regions.Latam)]
    [InlineData("North America", Regions.NorthAmerica)]
    [InlineData("EMEA", Regions.Emea)]
    [InlineData("USA timezones", null)]
    [InlineData("Colombia", null)]
    [InlineData(null, null)]
    public void SRC_004_region_names_map_to_vocabulary_or_null(string? name, string? expected) =>
        RegionNames.ToRegion(name).Should().Be(expected);
}
