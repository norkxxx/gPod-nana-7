using Nana;
using SPTarkov.Common.Semver.Implementations;

// SPT validates both the range in IModMetadata and the referenced Core assembly version.
var mod = new ModMetadata();
var semver = new SemanticVersioningSemVer();
var core = typeof(ModMetadata).Assembly.GetReferencedAssemblies()
    .Single(a => a.Name == "SPTarkov.Server.Core").Version;
if (core != new Version(4, 1, 0, 0))
    throw new Exception($"Expected the 4.1.0 Core reference, got {core}.");
Console.WriteLine($"gPod {mod.Version} | Core {core} | SPT {mod.SptVersion}");

void Check(string candidate, bool expected)
{
    var match = semver.Satisfies(new SemanticVersioning.Version(candidate), mod.SptVersion);
    if (match != expected)
        throw new Exception($"SPT {candidate} expected {expected}, got {match}.");
    Console.WriteLine($"OK {candidate} {(match ? "accepted" : "excluded")}");
}

foreach (var patch in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 10, 99, 999, 99999999 })
    Check($"4.1.{patch}", true);
Check("4.1.7+build.40743", true);
foreach (var outside in new[] { "3.11.0", "4.0.99", "4.2.0", "4.10.0", "5.0.0" })
    Check(outside, false);
