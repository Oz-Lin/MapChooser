using System;
using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;

namespace MapChooser.Commands;

public sealed class AdminExtendCommand(ISwiftlyCore core, PluginState state, ExtendManager extensions, MapChooserConfig config)
{
	public void Execute(ICommandContext context)
	{
		if (!config.AdminExtend.Enabled)
		{
			return;
		}
		if (!string.IsNullOrWhiteSpace(config.AdminExtend.Permission))
		{
			if (context.IsSentByPlayer)
			{
				IPlayer sender = context.Sender;
				if (sender == null || !sender.IsValid || !core.Permission.PlayerHasPermission(sender.SteamID, config.AdminExtend.Permission))
				{
					goto IL_006c;
				}
			}
			int result = config.AdminExtend.DefaultMinutes;
			if (context.Args.Length > 1 || (context.Args.Length == 1 && !int.TryParse(context.Args[0], out result)) || result < 1 || result > config.AdminExtend.MaxMinutes || config.AdminExtend.MaxMinutes > 1440)
			{
				context.Reply(core.Localizer["map_chooser.extension.usage", new object[1] { Math.Clamp(config.AdminExtend.MaxMinutes, 1, 1440) }]);
			}
			else if (state.WarmupRunning || state.EofVoteHappening || state.ExtensionVoteHappening || state.MapChangeScheduled || state.MapSwitchInFlight || state.MatchEnded)
			{
				context.Reply(core.Localizer["map_chooser.extension.busy"]);
			}
			else
			{
				extensions.ExtendMap(result, 0, config.AdminExtend.RoundBased, ExtensionQuota.None);
			}
			return;
		}
		goto IL_006c;
		IL_006c:
		context.Reply(core.Localizer["map_chooser.extension.no_permission"]);
	}
}
