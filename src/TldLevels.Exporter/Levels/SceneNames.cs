using System.Buffers.Binary;
using System.Text;
using AssetRipper.IO.Files.SerializedFiles;
using AssetRipper.IO.Files.SerializedFiles.Parser;
using AssetRipper.IO.Files.Streams.Smart;

namespace TldLevels.Exporter.Levels;

/// <summary>
/// In-game display names for level files, read from the game's own installed
/// data instead of a hardcoded table.
/// <para>
/// Unity build settings in <c>globalgamemanagers</c> list scenes in build
/// order; since Unity 5.3 the <c>levelN</c> file is build index N. The
/// <c>LocalizedSceneNames</c> asset in <c>resources.assets</c> maps each scene
/// name to a localization key, and the <c>Localization</c> asset tables map
/// those keys to localized strings. English is the first language column.
/// </para>
/// <para>
/// Variants such as <c>_STORY</c>, <c>_MISSION</c>, <c>_Light</c> or
/// <c>-GP...</c> inherit the display name of their base scene. Scenes with no
/// entry (menus, cinematics, helper scenes) have no display name; callers fall
/// back to the level file name.
/// </para>
/// </summary>
public sealed class SceneNames
{
	private const short BuildSettingsClassId = 141;
	private const short MonoBehaviourClassId = 114;
	private const int MonoBehaviourHeaderSize = 28;
	private const int MaxStringTableEntries = 1_000_000;

	private static readonly string[] VariantSuffixes = ["_STORY", "_MISSION", "_Light"];

	private readonly Dictionary<int, string> _byLevel;

	private SceneNames(Dictionary<int, string> byLevel)
	{
		_byLevel = byLevel;
	}

	/// <summary>The in-game display name of a level, or null when unknown.</summary>
	public string? NameFor(int levelId) => _byLevel.GetValueOrDefault(levelId);

	public static SceneNames Load(string inputDirectory)
	{
		string buildSettingsPath = Path.Combine(inputDirectory, "globalgamemanagers");
		string resourcesPath = Path.Combine(inputDirectory, "resources.assets");

		IReadOnlyList<string> scenes = ReadBuildScenes(buildSettingsPath);
		(Dictionary<string, string> sceneKeys, Dictionary<string, string> localized) = ReadLocalization(resourcesPath);

		Dictionary<int, string> names = [];
		for (int levelId = 0; levelId < scenes.Count; levelId++)
		{
			string? name = ResolveName(scenes[levelId], sceneKeys, localized);
			if (name is not null)
			{
				names[levelId] = name;
			}
		}

		return new SceneNames(names);
	}

	private static IReadOnlyList<string> ReadBuildScenes(string path)
	{
		SerializedFile file = LoadSerializedFile(path);
		ObjectInfo? buildSettings = null;
		foreach (ObjectInfo candidate in file.Objects)
		{
			if (candidate.ClassID == BuildSettingsClassId)
			{
				buildSettings = candidate;
				break;
			}
		}

		if (buildSettings is null)
		{
			throw new InvalidDataException($"No BuildSettings object found in {path}.");
		}

		byte[] data = buildSettings.Value.ObjectData;
		int position = 0;
		int count = ReadCount(data, ref position, path);
		List<string> scenes = new(count);
		for (int i = 0; i < count; i++)
		{
			string scenePath = ReadString(data, ref position, path);
			scenes.Add(Path.GetFileNameWithoutExtension(scenePath));
		}

		return scenes;
	}

	private static (Dictionary<string, string> SceneKeys, Dictionary<string, string> Localized) ReadLocalization(string path)
	{
		SerializedFile file = LoadSerializedFile(path);
		Dictionary<string, string> sceneKeys = new(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, string> localized = new(StringComparer.Ordinal);

		foreach (ObjectInfo candidate in file.Objects)
		{
			if (candidate.ClassID != MonoBehaviourClassId)
			{
				continue;
			}

			byte[] data = candidate.ObjectData;
			if (data.Length < MonoBehaviourHeaderSize + 4)
			{
				continue;
			}

			string name;
			int position = MonoBehaviourHeaderSize;
			try
			{
				name = ReadString(data, ref position, path);
			}
			catch (InvalidDataException)
			{
				continue;
			}

			if (name.Equals("LocalizedSceneNames", StringComparison.Ordinal))
			{
				ReadSceneNameTable(data, ref position, path, sceneKeys);
			}
			else if (name.Equals("Localization", StringComparison.Ordinal)
				|| name.StartsWith("Localization_OverflowData_", StringComparison.Ordinal))
			{
				ReadLocalizationTable(data, ref position, path, localized);
			}
		}

		if (sceneKeys.Count == 0)
		{
			throw new InvalidDataException($"No LocalizedSceneNames table found in {path}.");
		}

		if (localized.Count == 0)
		{
			throw new InvalidDataException($"No Localization table found in {path}.");
		}

		return (sceneKeys, localized);
	}

	private static void ReadSceneNameTable(
		byte[] data,
		ref int position,
		string path,
		Dictionary<string, string> sceneKeys)
	{
		int count = ReadCount(data, ref position, path);
		for (int i = 0; i < count; i++)
		{
			string scene = ReadString(data, ref position, path);
			string key = ReadString(data, ref position, path);
			_ = ReadString(data, ref position, path);
			if (scene.Length > 0 && key.Length > 0)
			{
				sceneKeys[scene] = key;
			}
		}
	}

	private static void ReadLocalizationTable(
		byte[] data,
		ref int position,
		string path,
		Dictionary<string, string> localized)
	{
		int count = ReadCount(data, ref position, path);
		for (int i = 0; i < count; i++)
		{
			string key = ReadString(data, ref position, path);
			int valueCount = ReadCount(data, ref position, path);
			if (valueCount == 0)
			{
				continue;
			}

			string english = ReadString(data, ref position, path).Trim();
			for (int j = 1; j < valueCount; j++)
			{
				_ = ReadString(data, ref position, path);
			}

			if (key.Length > 0 && english.Length > 0)
			{
				localized.TryAdd(key, english);
			}
		}
	}

	private static string? ResolveName(
		string scene,
		Dictionary<string, string> sceneKeys,
		Dictionary<string, string> localized)
	{
		string current = scene;
		while (true)
		{
			if (TryResolveExact(current, sceneKeys, localized, out string? name))
			{
				return name;
			}

			int cut = -1;
			foreach (string suffix in VariantSuffixes)
			{
				if (current.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
				{
					cut = current.Length - suffix.Length;
					break;
				}
			}

			if (cut <= 0)
			{
				int dash = current.IndexOf('-');
				if (dash > 0)
				{
					cut = dash;
				}
			}

			if (cut <= 0)
			{
				break;
			}

			current = current[..cut];
		}

		// Some helper variants (for example BlackrockRegion_WILDLIFE or
		// GreyMothersHouseA_DialogueTest) are not listed verbatim in the scene
		// table. They still belong to an identifiable base scene.
		string? baseScene = null;
		foreach (string known in sceneKeys.Keys)
		{
			if (known.Length < scene.Length
				&& scene.StartsWith(known, StringComparison.OrdinalIgnoreCase)
				&& (scene[known.Length] == '_' || scene[known.Length] == '-')
				&& (baseScene is null || known.Length > baseScene.Length))
			{
				baseScene = known;
			}
		}

		return baseScene is not null && TryResolveExact(baseScene, sceneKeys, localized, out string? fallback)
			? fallback
			: null;
	}

	private static bool TryResolveExact(
		string scene,
		Dictionary<string, string> sceneKeys,
		Dictionary<string, string> localized,
		out string? name)
	{
		if (sceneKeys.TryGetValue(scene, out string? key) && localized.TryGetValue(key, out string? value))
		{
			name = value;
			return true;
		}

		name = null;
		return false;
	}

	private static SerializedFile LoadSerializedFile(string path)
	{
		if (!File.Exists(path))
		{
			throw new FileNotFoundException($"Game data file not found: {path}", path);
		}

		// Read the whole file in one request, then parse in memory. AssetRipper's
		// FromFile seeks to every object separately, which is very slow over the
		// VirtualBox shared folder for resources.assets' 100k objects.
		byte[] bytes = File.ReadAllBytes(path);
		using SmartStream stream = SmartStream.CreateMemory(bytes);
		return SerializedFileScheme.Default.Read(stream, path, Path.GetFileName(path));
	}

	private static int ReadCount(byte[] data, ref int position, string path)
	{
		int count = ReadInt32(data, ref position, path);
		if (count < 0 || count > MaxStringTableEntries)
		{
			throw new InvalidDataException($"Unexpected element count {count} in {path}.");
		}

		return count;
	}

	private static int ReadInt32(byte[] data, ref int position, string path)
	{
		if (position < 0 || position > data.Length - 4)
		{
			throw new InvalidDataException($"Unexpected end of data in {path}.");
		}

		int value = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(position, 4));
		position += 4;
		return value;
	}

	private static string ReadString(byte[] data, ref int position, string path)
	{
		int length = ReadInt32(data, ref position, path);
		if (length < 0 || length > data.Length - position)
		{
			throw new InvalidDataException($"Invalid string length {length} in {path}.");
		}

		string value = length == 0
			? string.Empty
			: Encoding.UTF8.GetString(data, position, length);
		position += length;
		position = (position + 3) & ~3;
		if (position > data.Length)
		{
			throw new InvalidDataException($"String padding extends past the object data in {path}.");
		}

		return value;
	}
}
