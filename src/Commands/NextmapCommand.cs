using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Commands;

public class NextmapCommand
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly MapCycleManager? _cycleManager;

	private readonly MapChooserConfig? _config;

	public NextmapCommand(ISwiftlyCore core, PluginState state, MapCycleManager? cycleManager = null, MapChooserConfig? config = null)
	{
		_core = core;
		_state = state;
		_cycleManager = cycleManager;
		_config = config;
	}

	public void Execute(ICommandContext context)
	{
		if (!context.IsSentByPlayer)
		{
			return;
		}
		IPlayer sender = context.Sender;
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(sender);
		if (!string.IsNullOrEmpty(_state.NextMap))
		{
			sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.next_map_decided", new object[1] { _state.NextMap }]);
			return;
		}
		if (_cycleManager != null)
		{
			MapChooserConfig? config = _config;
			if (config != null && config.Cycle.Enabled)
			{
				if (_config.Cycle.RandomOrder)
				{
					sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.cycle.next_map_random"]);
					return;
				}
				Map map = _cycleManager.PreviewNextMap();
				if (map != null)
				{
					sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.cycle.next_map", new object[1] { map.Name }]);
					return;
				}
			}
		}
		sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.next_map_not_decided"]);
	}
}
