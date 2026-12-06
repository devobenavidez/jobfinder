using JobFinder.Sources.GetOnBoard;

namespace JobFinder.Sources.ContractTests.Contract;

/// <summary>La suite aplicada a Get on Board, sobre la respuesta real grabada el 2026-12-06.</summary>
public sealed class GetOnBoardContractTests : JobSourceContractTests<GetOnBoardSource>
{
    protected override string SourceId => "getonbrd";

    protected override int ExpectedPostingsInOkFixture => 5;

    protected override bool RequiresAttribution => true;
}
