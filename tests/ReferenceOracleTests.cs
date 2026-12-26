using System.Text;
using Xunit;

namespace Trysac.UnityAssetAuditor.Tests;

/// <summary>Compares the scanner with a simple oracle on generated scenes.</summary>
public sealed class ReferenceOracleTests
{
    private static int Next(ref ulong state, int bound)
    {
        state = unchecked((state * 6364136223846793005UL) + 1442695040888963407UL);
        return (int)((state >> 33) % (ulong)bound);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(42UL)]
    [InlineData(2024UL)]
    public void BrokenReferenceLinesMatchTheOracle(ulong seed)
    {
        var pool = new List<string>
        {
            Fixtures.GuidA,
            Fixtures.GuidB,
            "0000000000000000e000000000000000",
            "0000000000000000f000000000000000",
            Fixtures.GuidMissing,
            Fixtures.GuidMissingToo,
        };
        var state = seed;
        var builder = new StringBuilder("%YAML 1.1\n");
        var expected = new List<int>();
        for (var i = 0; i < 200; i++)
        {
            var lineNumber = i + 2;
            if (Next(ref state, 3) == 0)
            {
                builder.Append("  m_Name: plain\n");
                continue;
            }
            var index = Next(ref state, pool.Count);
            builder.Append("  m_Script: {fileID: 1, guid: ").Append(pool[index]).Append(", type: 3}\n");
            if (index >= 4)
            {
                expected.Add(lineNumber);
            }
        }

        using var project = new TempProject();
        project.Write("Assets/a.meta", Fixtures.PlainMeta(Fixtures.GuidA));
        project.Write("Assets/b.meta", Fixtures.PlainMeta(Fixtures.GuidB));
        project.Write("Assets/Generated.unity", builder.ToString());
        var actual = AssetAuditor.Audit(project.Root)
            .Where(f => f.Code == "BROKEN_REFERENCE")
            .Select(f => f.Line!.Value)
            .ToList();
        Assert.Equal(expected, actual);
    }
}
