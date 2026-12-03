using System;

namespace TldLevels.Viewer
{

/// <summary>One level file found in the game data folder.</summary>
public sealed class ViewerLevel
{
    public int Id;
    public string SceneName;

    /// <summary>
    /// In-game display name from the LocalizedSceneNames table, when the
    /// level has one ("Upper Dam" for level111); empty when unknown.
    /// </summary>
    public string Name = string.Empty;

    public string SourcePath;
    public long SizeBytes;
    public bool Exported;

    public double Megabytes => SizeBytes / (1024.0 * 1024.0);

    public string Label =>
        Name.Length == 0
            ? $"{SceneName}  ·  {(Exported ? "exported" : "convert")}  ·  {Megabytes:F1} MB"
            : $"{Name}  ({SceneName})  ·  {(Exported ? "exported" : "convert")}  ·  {Megabytes:F1} MB";

    public bool Matches(string filter) =>
        string.IsNullOrEmpty(filter)
        || SceneName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0
        || Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
}
}
