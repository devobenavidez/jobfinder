using JobFinder.Sources.Himalayas;

namespace JobFinder.Sources.ContractTests.Contract;

/// <summary>La suite aplicada a Himalayas, sobre la respuesta real grabada el 2026-12-06.</summary>
public sealed class HimalayasContractTests : JobSourceContractTests<HimalayasSource>
{
    protected override string SourceId => "himalayas";

    protected override int ExpectedPostingsInOkFixture => 5;

    protected override bool RequiresAttribution => true;
}
