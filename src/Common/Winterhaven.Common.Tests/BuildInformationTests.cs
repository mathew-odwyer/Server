using System;
using NUnit.Framework;
using NuGet.Versioning;

namespace Winterhaven.Common.Tests;

[TestFixture]
internal sealed class BuildInformationTests
{
    [Test]
    public void VersionShouldReturnValidSemVer()
    {
        Assert.That(SemanticVersion.TryParse(BuildInformation.Version, out _), Is.True,
            $"Version '{BuildInformation.Version}' is not a valid semantic version.");
    }
}
