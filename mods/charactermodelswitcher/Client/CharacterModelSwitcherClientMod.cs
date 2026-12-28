using CharacterModelSwitcher.Shared;
using LocalExile.Client.Sdk;

namespace CharacterModelSwitcher.Client;

/// <summary>
/// Client-side LECE settings persisted via <see cref="IModSettingsService"/> and editable in Pause Menu → Mods.
/// Server is authoritative per character: local settings are synced from the server on login/character switch.
/// </summary>
public sealed class CharacterModelSwitcherClientSettings
{
    public string Model { get; set; } = CharacterModelCatalog.DefaultKey;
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

        if (!string.Equals(_settings.Model, normalized, StringComparison.OrdinalIgnoreCase))
        {
            _settings.Model = normalized;
            _suppressSettingsChanged = true;
            try { ctx.Settings.Save(_settings); }
            finally { _suppressSettingsChanged = false; }
        }
    }

    private void OnSettingsChanged()
    {
        if (_unloading || _suppressSettingsChanged || !_synced || _context is not { } ctx) return;

        _settings = ctx.Settings.Load<CharacterModelSwitcherClientSettings>();
        if (!CharacterModelCatalog.TryNormalize(_settings.Model, out string normalized, out _))
        {
            _settings.Model = _lastSyncedModel;
            _suppressSettingsChanged = true;
            try { ctx.Settings.Save(_settings); }
            finally { _suppressSettingsChanged = false; }
            return;
        }

        if (string.Equals(normalized, _lastSyncedModel, StringComparison.OrdinalIgnoreCase))
            return;

        _lastSyncedModel = normalized;
        ctx.Net.Send(new SetModelRequestMessage(normalized));
    }
}
