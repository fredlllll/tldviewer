using System.Collections.Generic;

namespace TldLevels.Viewer
{

/// <summary>
/// In-game display names for levels. Mirrors the exporter's SceneNames: a
/// level file is named levelN, but the N-th entry of the game's
/// LocalizedSceneNames table is generally a different scene, so the mapping
/// is explicit for the levels that have one. Levels without an entry are
/// only known by file name.
/// </summary>
public static class LevelNames
{
    private static readonly Dictionary<int, string> Names = new Dictionary<int, string>
    {
        { 108, "Pleasant Valley" },
        { 109, "Mountain Town" },
        { 110, "Mountain Lake" },
        { 111, "Upper Dam" },
        { 112, "Mountain Town Bridge" },
        { 113, "Coastal Highway" },
        { 114, "Pleasant Valley" },
        { 115, "Coastal Highway" },
    };

    public static string? For(int levelId) =>
        Names.TryGetValue(levelId, out string name) ? name : null;
}
}
