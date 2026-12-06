using System.Xml.Linq;

namespace JobFinder.Architecture.Tests;

/// <summary>
/// Dependencias permitidas entre proyectos (docs/architecture.md §1, ADR-002).
/// Se leen los .csproj y no las referencias de ensamblado: el compilador elimina del metadata las
/// referencias que no se usan, así que una dependencia declarada pero aún no usada pasaría inadvertida.
/// </summary>
public sealed class ProjectReferenceTests
{
    [Fact]
    public void Architecture_modules_do_not_reference_concrete_sources()
    {
        IReadOnlyList<string> references = ProjectReferencesOf("JobFinder.Modules");

        references.Should().NotContain("JobFinder.Sources",
            "los módulos dependen del contrato (Sources.Abstractions), nunca de los adaptadores concretos");
    }

    [Fact]
    public void Architecture_sources_abstractions_has_no_project_references()
    {
        IReadOnlyList<string> references = ProjectReferencesOf("JobFinder.Sources.Abstractions");

        references.Should().BeEmpty("el contrato de fuentes no depende de ningún otro proyecto de JobFinder");
    }

    private static List<string> ProjectReferencesOf(string projectName)
    {
        string csproj = Path.Combine(RepositoryRoot(), "src", projectName, $"{projectName}.csproj");
        File.Exists(csproj).Should().BeTrue($"el proyecto {projectName} debe existir en src/");

        return XDocument.Load(csproj)
            .Descendants("ProjectReference")
            .Select(reference => Path.GetFileNameWithoutExtension(reference.Attribute("Include")!.Value.Replace('\\', '/')))
            .ToList();
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "JobFinder.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("No se encontró JobFinder.slnx subiendo desde el directorio de tests.");
    }
}
