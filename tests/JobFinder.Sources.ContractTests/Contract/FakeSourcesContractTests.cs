using System.Text.Json;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Fakes;

namespace JobFinder.Sources.ContractTests.Contract;

/// <summary>La suite aplicada a la fuente JSON de prueba, como se aplicará a cada fuente real.</summary>
public sealed class FakeBoardSourceContractTests : JobSourceContractTests<FakeBoardSource>
{
    protected override string SourceId => "fake-board";

    protected override int ExpectedPostingsInOkFixture => 3;

    protected override bool RequiresAttribution => true;
}

/// <summary>La suite aplicada a la fuente ATS de prueba.</summary>
public sealed class FakeAtsSourceContractTests : JobSourceContractTests<FakeAtsSource>
{
    protected override string SourceId => "fake-ats";

    protected override int ExpectedPostingsInOkFixture => 2;

    protected override SourceQuery Query { get; } = SourceQuery.Empty with
    {
        Settings = JsonSerializer.SerializeToElement(new { boards = new[] { "acme" } }),
    };
}
