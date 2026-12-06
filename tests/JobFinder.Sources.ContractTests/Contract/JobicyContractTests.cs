using JobFinder.Sources.Jobicy;

namespace JobFinder.Sources.ContractTests.Contract;

/// <summary>La suite aplicada a Jobicy, sobre la respuesta real grabada el 2026-12-06.</summary>
public sealed class JobicyContractTests : JobSourceContractTests<JobicySource>
{
    protected override string SourceId => "jobicy";

    protected override int ExpectedPostingsInOkFixture => 5;

    protected override bool RequiresAttribution => true;
}
