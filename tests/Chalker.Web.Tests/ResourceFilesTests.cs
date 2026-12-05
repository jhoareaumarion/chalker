using System.Xml.Linq;

namespace Chalker.Web.Tests;

// ADR 0009: every interface text exists in French; an empty value is a defect.
public class ResourceFilesTests
{
    public static TheoryData<string> ResourceFiles() =>
        [.. Directory.GetFiles(Path.Combine(RepositoryRoot(), "src", "Chalker.Web", "Resources"), "*.resx").Select(f => Path.GetFileName(f)!)];

    [Theory]
    [MemberData(nameof(ResourceFiles))]
    public void Every_resource_file_is_French_and_has_no_empty_text(string file)
    {
        Assert.EndsWith(".fr.resx", file, StringComparison.Ordinal);

        var data = XDocument.Load(Path.Combine(RepositoryRoot(), "src", "Chalker.Web", "Resources", file)).Root!.Elements("data").ToList();

        Assert.NotEmpty(data);
        Assert.All(data, d => Assert.False(string.IsNullOrWhiteSpace(d.Element("value")?.Value), $"{file}: {d.Attribute("name")!.Value} is empty"));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "Chalker.slnx")))
        {
            directory = directory.Parent;
        }

        return directory.FullName;
    }
}
