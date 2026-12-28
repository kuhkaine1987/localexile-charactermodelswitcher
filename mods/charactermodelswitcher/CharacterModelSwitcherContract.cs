namespace CharacterModelSwitcher.Shared;

/// <summary>Client → Server request to change the active character's visual model.</summary>
public sealed record SetModelRequestMessage(string Model);

/// <summary>Server → Client authoritative sync of the active character's saved visual model.</summary>
public sealed record ModelStateSyncMessage(string Model, string CharacterName);

/// <summary>Canonical selectable character model definitions shared by server and client halves.</summary>
public static class CharacterModelCatalog
{
    public const string DefaultKey = "default";

    public static readonly (string Key, string Label, int ClassRow)[] Models =
    [
        ("marauder", "Marauder", 0),
        ("witch", "Witch", 1),
        ("scion", "Scion", 2),
        ("ranger", "Ranger", 3),
        ("duelist", "Duelist", 4),
        ("shadow", "Shadow", 5),
        ("templar", "Templar", 6),
    ];

    public static bool TryNormalize(string? input, out string key, out int? classRow)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            key = DefaultKey;
            classRow = null;
            return false;
        }

        string token = input.Trim().ToLowerInvariant();
        switch (token)
        {
            case "default":
            case "reset":
            case "none":
            case "own":
                key = DefaultKey;
                classRow = null;
                return true;
            case "marauder":
            case "str":
                key = "marauder";
                classRow = 0;
                return true;
            case "witch":
            case "int":
                key = "witch";
                classRow = 1;
                return true;
            case "scion":
            case "strdexint":
                key = "scion";
                classRow = 2;
                return true;
            case "ranger":
            case "dex":
                key = "ranger";
                classRow = 3;
                return true;
            case "duelist":
            case "strdex":
                key = "duelist";
                classRow = 4;
                return true;
            case "shadow":
            case "dexint":
                key = "shadow";
                classRow = 5;
                return true;
            case "templar":
            case "strint":
                key = "templar";
                classRow = 6;
                return true;
            default:
                key = DefaultKey;
                classRow = null;
                return false;
        }
    }

    public static string LabelOf(string? key)
    {
        if (!TryNormalize(key, out string normalized, out int? row) || row is null)
            return "Default (Class's Own)";

        for (int i = 0; i < Models.Length; i++)
            if (Models[i].Key == normalized)
                return Models[i].Label;

        return normalized;
    }

    public static string NameOfRow(int row)
    {
        for (int i = 0; i < Models.Length; i++)
            if (Models[i].ClassRow == row)
                return Models[i].Label;

        return $"Row {row}";
    }

    public static string ValidNamesList() =>
        "default, marauder, witch, scion, ranger, duelist, shadow, templar";
}
