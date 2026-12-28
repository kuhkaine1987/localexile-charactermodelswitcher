using System.Collections.Concurrent;
using System.Text.Json;
using CharacterModelSwitcher.Shared;
using GameServer.Modding;
using LocalExile.Client.ServerBridge.Lite;
using static Program;

namespace CharacterModelSwitcher.Server;

/// <summary>
/// Server half of the dual-side Character Model Switcher mod (pure managed, zero <c>rawAccess</c>).
/// Overrides <see cref="GameEvents.PlayerVisualClassRow"/> per character and triggers a same-instance reload
/// at the player's current position so <c>PlayerClass</c>, fitted gear/MTX meshes, rig, animations, contact
/// timing, and player clones/mirages all switch cleanly without altering gameplay class identity.
/// </summary>
public sealed class CharacterModelSwitcherMod : IMod, IDisposable
{
    const string ModId = "charactermodelswitcher";
    const string SaveFileName = "characters.json";
    const byte HostRulesetId = LiteWireCodec.DefaultHostRulesetId; // 0xA0

    static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    readonly ConcurrentDictionary<string, string> _modelsByCharacter = new(StringComparer.OrdinalIgnoreCase);
    readonly Lock _saveLock = new();
    ServerBridgeLite<Player>? _bridge;
    string _owner = ModId;
    string _savePath = "";

    public void Load(IModContext mod)
    {
        _owner = mod.Manifest.Id;
        _savePath = Path.Combine("data", "mods", _owner, SaveFileName);
        LoadSavedModels();

        var bridge = ServerBridgeLite.Create<Player>(
            channel: ModId,
            sendFullPacketAsync: static (player, packet, log) => Program.Send(player, packet, log),
            clientModId: ModId,
            isClientClosed: static player => player.Closed || player.LeavingArea,
            getConnectionKey: static player => $"{player.Connection.Remote}#{player.Id}",
            sendChatReplyAsync: static (player, text) =>
                player.Commands is { } commands ? commands.Reply(text) : Task.CompletedTask,
            onError: (where, ex) => Console.WriteLine($"[{_owner}] bridge {where} failed: {ex.Message}"));

        _bridge = bridge;

        bridge.OnPluginReady(async (player, _, _) =>
            await SendStateSyncAsync(player).ConfigureAwait(false));

        bridge.On<SetModelRequestMessage>(async (player, msg) =>
        {
            if (!CharacterModelCatalog.TryNormalize(msg.Model, out string key, out _))
            {
                await SendStateSyncAsync(player).ConfigureAwait(false);
                return;
            }
            await ApplyModelChoiceAsync(player, key, notifyChat: false).ConfigureAwait(false);
        });

        global::Client.OnRuleset(_owner, HostRulesetId, async (channel, innerPayload) =>
        {
            byte[] fullPacket = LiteWireCodec.EncodeFullRulesetPacket(
                LiteWireCodec.ClientRulesetOpcode,
                HostRulesetId,
                innerPayload.Span);
            return await bridge.TryHandleRulesetActionAsync(channel.Player, fullPacket).ConfigureAwait(false);
        });

        global::Client.OnCommand(_owner, async (channel, line) =>
            await bridge.TryHandleChatCommandAsync(channel.Player, line).ConfigureAwait(false));

        GameEvents.PlayerVisualClassRow.Add(_owner, OnResolveVisualClassRow);
        GameEvents.ClientReady.Add(_owner, OnClientReady);
        GameEvents.PlayerLeaving.Add(_owner, OnPlayerLeaving);

        GameEvents.Command(
            _owner,
            "model",
            "/model [class|default|reset|list] (switch character model)",
            OnCommand);
    }

    public void Dispose()
    {
        _bridge?.Dispose();
        _bridge = null;
        _modelsByCharacter.Clear();
    }

    int? OnResolveVisualClassRow(Player player, int currentRow)
    {
        string charName = CharacterName(player);
        if (string.IsNullOrEmpty(charName)) return null;
        if (!_modelsByCharacter.TryGetValue(charName, out string? savedKey)) return null;
        return CharacterModelCatalog.TryNormalize(savedKey, out _, out int? row) ? row : null;
    }

    string GetSavedKey(Player player)
    {
        string charName = CharacterName(player);
        if (!string.IsNullOrEmpty(charName)
            && _modelsByCharacter.TryGetValue(charName, out string? saved)
            && CharacterModelCatalog.TryNormalize(saved, out string normalized, out _))
            return normalized;

        return CharacterModelCatalog.DefaultKey;
    }

    async Task OnClientReady(Player player)
    {
        if (player.Closed || player.LeavingArea) return;
        await SendStateSyncAsync(player).ConfigureAwait(false);
    }

    Task OnPlayerLeaving(Player player, string reason)
    {
        _bridge?.Remove(player);
        return Task.CompletedTask;
    }

    async Task SendStateSyncAsync(Player player)
    {
        if (_bridge is null || player.Closed || player.LeavingArea) return;
        string charName = CharacterName(player);
        await _bridge.TrySendAsync(player, new ModelStateSyncMessage(GetSavedKey(player), charName))
            .ConfigureAwait(false);
    }

    async Task OnCommand(Player player, string[] args)
    {
        string charName = CharacterName(player);
        string realClass = CharacterModelCatalog.NameOfRow(player.Character.ClassRow);
        string savedKey = GetSavedKey(player);
        string activeModel = CharacterModelCatalog.NameOfRow(Game.VisualClassRow(player));

        if (args.Length == 0 || args[0].Trim().Equals("status", StringComparison.OrdinalIgnoreCase))
        {
            string morphNote = Game.WornMorph(player) is not null
                ? " (town morph MTX currently active)"
                : "";
            player.Commands?.Reply(
                $"Character model: {CharacterModelCatalog.LabelOf(savedKey)} [active: {activeModel}, class: {realClass}]{morphNote}. Usage: /model <{CharacterModelCatalog.ValidNamesList()}>");
            return;
        }

        string arg = args[0].Trim();
        if (arg.Equals("list", StringComparison.OrdinalIgnoreCase)
            || arg.Equals("help", StringComparison.OrdinalIgnoreCase))
        {
            player.Commands?.Reply(
                $"Selectable models for {charName}: {CharacterModelCatalog.ValidNamesList()} (aliases: reset, str, int, strdexint, dex, strdex, dexint, strint).");
            return;
        }

        if (!CharacterModelCatalog.TryNormalize(arg, out string normalizedKey, out _))
        {
            player.Commands?.Reply(
                $"Unknown model '{arg}'. Valid values: {CharacterModelCatalog.ValidNamesList()} (or 'reset').");
            return;
        }

        await ApplyModelChoiceAsync(player, normalizedKey, notifyChat: true).ConfigureAwait(false);
    }

    async Task ApplyModelChoiceAsync(Player player, string normalizedKey, bool notifyChat)
    {
        string charName = CharacterName(player);
        int beforeRow = Game.VisualClassRow(player);

        SetSavedModel(charName, normalizedKey);

        int afterRow = Game.VisualClassRow(player);
        await SendStateSyncAsync(player).ConfigureAwait(false);

        string label = CharacterModelCatalog.LabelOf(normalizedKey);
        if (beforeRow == afterRow)
        {
            if (notifyChat)
                player.Commands?.Reply($"Character model is already {label} ({CharacterModelCatalog.NameOfRow(afterRow)}).");
            return;
        }

        if (Game.WornMorph(player) is not null)
        {
            player.Commands?.Reply(
                $"Character model saved as {label}. It will appear when your town morph MTX is removed or you leave town.");
            return;
        }

        if (player.PlayerLife == 0 || player.LeavingArea || player.Closed)
        {
            player.Commands?.Reply(
                $"Character model saved as {label}. It will apply when you respawn or enter the next area.");
            return;
        }

        if (notifyChat)
            player.Commands?.Reply($"Switching character model to {label}...");

        await Game.ChangeArea(player, Game.SameInstanceReload(player), $"character model switched to {normalizedKey}")
            .ConfigureAwait(false);
    }

    void SetSavedModel(string charName, string normalizedKey)
    {
        if (string.IsNullOrEmpty(charName)) return;

        if (normalizedKey == CharacterModelCatalog.DefaultKey)
            _modelsByCharacter.TryRemove(charName, out _);
        else
            _modelsByCharacter[charName] = normalizedKey;

        SaveModels();
    }

    void LoadSavedModels()
    {
        _modelsByCharacter.Clear();
        if (string.IsNullOrEmpty(_savePath) || !File.Exists(_savePath)) return;

        try
        {
            string json = File.ReadAllText(_savePath);
            var loaded = JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOptions);
            if (loaded is null) return;

            foreach (var (charName, rawValue) in loaded)
            {
                if (string.IsNullOrWhiteSpace(charName)) continue;
                if (CharacterModelCatalog.TryNormalize(rawValue, out string key, out _)
                    && key != CharacterModelCatalog.DefaultKey)
                    _modelsByCharacter[charName] = key;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[{_owner}] failed to load {_savePath}: {ex.Message}");
        }
    }

    void SaveModels()
    {
        if (string.IsNullOrEmpty(_savePath)) return;

        lock (_saveLock)
        {
            try
            {
                string? dir = Path.GetDirectoryName(_savePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                var snapshot = new SortedDictionary<string, string>(_modelsByCharacter, StringComparer.OrdinalIgnoreCase);
                string json = JsonSerializer.Serialize(snapshot, JsonOptions);
                string tmpPath = _savePath + ".tmp";
                File.WriteAllText(tmpPath, json);
                File.Move(tmpPath, _savePath, overwrite: true);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[{_owner}] failed to save {_savePath}: {ex.Message}");
            }
        }
    }
}
