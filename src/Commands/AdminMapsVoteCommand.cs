using System.Collections.Generic;
using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Menu;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Players;

namespace MapChooser.Commands;

public class AdminMapsVoteCommand
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly MapLister _mapLister;

	private readonly EndOfMapVoteManager _eofManager;

	private readonly MapChooserConfig _config;

	private readonly MapChooserMenus _menus;

	private const int CountdownSeconds = 5;

	public AdminMapsVoteCommand(ISwiftlyCore core, PluginState state, MapLister mapLister, EndOfMapVoteManager eofManager, MapChooserConfig config, MapChooserMenus menus)
	{
		_core = core;
		_state = state;
		_mapLister = mapLister;
		_eofManager = eofManager;
		_config = config;
		_menus = menus;
	}

	public void Execute(ICommandContext context)
	{
		if (!context.IsSentByPlayer)
		{
			context.Reply("This command can only be used by players.");
			return;
		}
		IPlayer sender = context.Sender;
		_menus.Open(sender, BuildMenu(sender));
	}

	public IMenu BuildMenu(IPlayer player)
	{
		return new AdminMapsVoteMenu(_core, _mapLister, _eofManager).Build(player, (List<string> maps) => _eofManager.ScheduleCustomVote(maps, 5, _config.EndOfMap.VoteDuration));
	}
}
