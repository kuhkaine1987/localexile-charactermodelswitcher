using System.Text.Json.Serialization;
using CharacterModelSwitcher.Shared;
using LocalExile.Client.Sdk;

namespace CharacterModelSwitcher.Client;

/// <summary>
/// Selectable character models exposed as an enum so LECE infers a <c>Choice</c> dropdown in Pause Menu → Mods
/// even when <c>settings.json</c> is not deployed beside <c>charactermodelswitcher.Client.dll</c> (e.g. Waypoint).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CharacterModelOption
{
    Default = 0,
    Marauder = 1,
    Witch = 2,
    Scion = 3,
    Ranger = 4,
    Duelist = 5,
    Shadow = 6,
    Templar = 7,
}

/// <summary>
/// Client-side LECE settings persisted via <see cref="IModSettingsService"/> and editable in Pause Menu → Mods.
/// Server is authoritative per character: local settings are synced from the server on login/character switch.
/// </summary>
public sealed class CharacterModelSwitcherClientSettings
{
    [JsonPropertyName("model")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public CharacterModelOption Model { get; set; } = CharacterModelOption.Default;
}

/// <summary>
/// Pure-managed LECE client half of the dual-side Character Model Switcher mod (zero <c>rawAccess</c>).
/// Synchronizes the active character's saved model with the Pause Menu → Mods dropdown and forwards user changes
/// to the server without ever sending stale values on connect or pinning the collectible ALC with static JSON caches.
/// </summary>
public sealed class CharacterModelSwitcherClientMod : IClientMod
{
    private IClientContext? _context;
    private CharacterModelSwitcherClientSettings _settings = new();
    private string _lastSyncedModel = CharacterModelCatalog.DefaultKey;
    private bool _synced;
    private bool _suppressSettingsChanged;
    private bool _unloading;

    public void Load(IClientContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _unloading = false;
        _synced = false;
        _lastSyncedModel = CharacterModelCatalog.DefaultKey;

        _settings = context.Settings.Load<CharacterModelSwitcherClientSettings>();
        context.Settings.Changed += OnSettingsChanged;
        context.Game.Lifecycle.Disconnected += OnDisconnected;
        context.TrackDisposable(context.Net.OnGameThread<ModelStateSyncMessage>(OnServerStateSync));

        context.Logger.Info("Character Model Switcher client plugin loaded (managed settings sync, rawAccess=false).");
    }

    public void Unload()
    {
        _unloading = true;
        if (_context is { } ctx)
        {
            ctx.Settings.Changed -= OnSettingsChanged;
            ctx.Game.Lifecycle.Disconnected -= OnDisconnected;
        }

        _synced = false;
        _lastSyncedModel = CharacterModelCatalog.DefaultKey;
        _context = null;
    }

    private void OnDisconnected(string? _)
    {
        _synced = false;
        _lastSyncedModel = CharacterModelCatalog.DefaultKey;
    }

    private void OnServerStateSync(ModelStateSyncMessage sync)
    {
        if (_unloading || _context is not { } ctx) return;

        string normalized = CharacterModelCatalog.TryNormalize(sync.Model, out string key, out _)
            ? key
            : CharacterModelCatalog.DefaultKey;

        _synced = true;
        _lastSyncedModel = normalized;

        string desiredPersisted = ResolvePersistedChoiceValue(ctx, normalized);
        var rawValues = ctx.Settings.GetRawValues();
        string? currentRaw = rawValues.TryGetValue("model", out object? existing)
            ? existing?.ToString()
            : null;

        if (!string.Equals(currentRaw, desiredPersisted, StringComparison.Ordinal))
        {
            _settings.Model = ToOption(normalized);
            _suppressSettingsChanged = true;
            try { ctx.Settings.SetRawValue("model", desiredPersisted); }
            finally { _suppressSettingsChanged = false; }
        }
    }

    private void OnSettingsChanged()
    {
        if (_unloading || _suppressSettingsChanged || !_synced || _context is not { } ctx) return;

        string normalized;
        var rawValues = ctx.Settings.GetRawValues();
        if (rawValues.TryGetValue("model", out object? rawModel)
            && CharacterModelCatalog.TryNormalize(rawModel?.ToString(), out string rawKey, out _))
        {
            normalized = rawKey;
            _settings.Model = ToOption(normalized);
        }
        else
        {
            _settings = ctx.Settings.Load<CharacterModelSwitcherClientSettings>();
            normalized = ToNormalizedKey(_settings.Model);
        }

        if (string.Equals(normalized, _lastSyncedModel, StringComparison.OrdinalIgnoreCase))
            return;

        _lastSyncedModel = normalized;
        ctx.Net.Send(new SetModelRequestMessage(normalized));
    }

    private static string ResolvePersistedChoiceValue(IClientContext ctx, string normalizedKey)
    {
        if (ctx.Settings.Schema?.Fields is { } fields)
        {
            for (int i = 0; i < fields.Count; i++)
            {
                var field = fields[i];
                if (!string.Equals(field.Key, "model", StringComparison.OrdinalIgnoreCase)
                    || field.Choices is not { Count: > 0 } choices)
                    continue;

                for (int j = 0; j < choices.Count; j++)
                {
                    if (string.Equals(choices[j], normalizedKey, StringComparison.OrdinalIgnoreCase))
                        return choices[j];
                }
            }
        }

        return ToOption(normalizedKey).ToString();
    }

    private static CharacterModelOption ToOption(string normalizedKey) => normalizedKey.ToLowerInvariant() switch
    {
        "marauder" => CharacterModelOption.Marauder,
        "witch" => CharacterModelOption.Witch,
        "scion" => CharacterModelOption.Scion,
        "ranger" => CharacterModelOption.Ranger,
        "duelist" => CharacterModelOption.Duelist,
        "shadow" => CharacterModelOption.Shadow,
        "templar" => CharacterModelOption.Templar,
        _ => CharacterModelOption.Default,
    };

    private static string ToNormalizedKey(CharacterModelOption option) =>
        CharacterModelCatalog.TryNormalize(option.ToString(), out string key, out _)
            ? key
            : CharacterModelCatalog.DefaultKey;
}
