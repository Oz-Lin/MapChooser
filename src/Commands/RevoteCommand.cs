using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Commands;

public class RevoteCommand
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly EndOfMapVoteManager _eofManager;

	private readonly MapChooserConfig _config;

	private readonly VipExtendVoteManager? _vipVote;

	public RevoteCommand(ISwiftlyCore core, PluginState state, EndOfMapVoteManager eofManager, MapChooserConfig config, VipExtendVoteManager? vipVote = null)
	{
		_core = core;
		_state = state;
		_eofManager = eofManager;
		_config = config;
		_vipVote = vipVote;
	}

	public void Execute(ICommandContext context)
	{
		if (context.IsSentByPlayer)
		{
			IPlayer sender = context.Sender;
			VipExtendVoteManager? vipVote = _vipVote;
			if (vipVote != null && vipVote.IsActive)
			{
				_vipVote.OpenBallot(sender);
			}
			else if (CanRevote(sender))
			{
				_eofManager.OpenVoteMenu(sender);
			}
		}
	}

	public IMenu? BuildMenu(IPlayer player)
	{
		VipExtendVoteManager? vipVote = _vipVote;
		if (vipVote == null || !vipVote.IsActive)
		{
			if (!CanRevote(player))
			{
				return null;
			}
			return _eofManager.BuildBallot(player);
		}
		return _vipVote.BuildBallot(player);
	}

	private bool CanRevote(IPlayer player)
	{
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
		if (!_config.AllowSpectatorsToVote)
		{
			CCSPlayerController controller = player.Controller;
			if (((controller != null) ? new byte?(controller.TeamNum) : ((byte?)null)) == 1)
			{
				player.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.spectator"]);
				return false;
			}
		}
		if (!_state.EofVoteHappening)
		{
			player.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.revote.no_vote_active"]);
			return false;
		}
		return true;
	}
}
