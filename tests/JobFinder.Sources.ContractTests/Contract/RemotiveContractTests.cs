using JobFinder.Sources.Remotive;

namespace JobFinder.Sources.ContractTests.Contract;

/// <summary>La suite aplicada a Remotive, sobre la respuesta real grabada el 2026-12-06.</summary>
public sealed class RemotiveContractTests : JobSourceContractTests<RemotiveSource>
{
    protected override string SourceId => "remotive";

    protected override int ExpectedPostingsInOkFixture => 5;

    protected override bool RequiresAttribution => true;
}
