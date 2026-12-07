using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Sources.Abstractions;
using static JobFinder.Modules.Tests.Jobs.JobTestData;

namespace JobFinder.Modules.Tests.Jobs;

public sealed class SourceQueriesTests
{
    [Fact]
    public void JOB_010_query_ignores_term_order()
    {
        ProfileDefinition a = Profile() with { Keywords = [".NET", "Angular", "C#"], TitleTerms = ["Senior", "Lead"] };
        ProfileDefinition b = Profile() with { Keywords = ["C#", ".NET", "Angular"], TitleTerms = ["Lead", "Senior"] };

        SourceQuery qa = SourceQueries.From(a, Now);
        SourceQuery qb = SourceQueries.From(b, Now);

        SourceQueries.Hash(qa).Should().Be(SourceQueries.Hash(qb), "reordenar términos no debe gastar otra llamada");
        qa.Keywords.Should().Equal(qb.Keywords, "las fuentes reciben la misma consulta que da la clave del caché");
    }

    [Fact]
    public void JOB_010_query_hash_changes_with_terms()
    {
        ProfileDefinition a = Profile() with { Keywords = [".NET"] };
        ProfileDefinition b = Profile() with { Keywords = [".NET", "Angular"] };

        SourceQueries.Hash(SourceQueries.From(a, Now)).Should().NotBe(SourceQueries.Hash(SourceQueries.From(b, Now)));
    }
}
