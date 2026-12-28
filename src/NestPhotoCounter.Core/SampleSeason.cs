namespace NestPhotoCounter.Core;

/// <summary>The species and the observer until the app can open a season file.</summary>
internal static class SampleSeason
{
    /// <summary>The sample counts have their own database, so that they never mix with a real season.</summary>
    public const string DatabaseName = "sample-season";

    public static Observer Observer { get; } = new(new("5f0c1a52-3f0e-4b52-9d0c-6f1f4d1c7a10"), "Sample observer");

    public static IReadOnlyList<Species> Species { get; } =
    [
        new(new("0b8d5c1e-7a43-4f0b-8a55-2d6c1f9e3b01"), "White stork", '1'),
        new(new("c4e2a7d9-1b6f-4d38-9f27-8e5a0c3d6b02"), "Mute swan", '2'),
        new(new("7d91f3b6-5c28-4ea4-b1d3-94f7a2e80c03"), "Osprey", 'O'),
        new(new("e63a08c5-92d7-4c1f-a86b-3b50d7f41e04"), "Barn swallow", 'S'),
        new(new("29f74eb1-d80a-4395-8c62-c71e6a9b5d05"), "Unknown bird", 'X'),
    ];
}
