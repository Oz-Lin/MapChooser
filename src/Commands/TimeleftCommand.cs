using System;
using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Models;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Commands;

public class TimeleftCommand
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly MapChooserConfig _config;

	public TimeleftCommand(ISwiftlyCore core, PluginState state, MapChooserConfig config)
	{
		_core = core;
		_state = state;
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
		if (_state.WarmupRunning)
		{
			sender.SendChat(playerLocalizer["map_chooser.timeleft.prefix"] + " " + playerLocalizer["map_chooser.general.validation.warmup"]);
			return;
		}
		float? num = MapTimeLeft.Seconds(_core, _state);
		string text;
		if (num.HasValue)
		{
			float valueOrDefault = num.GetValueOrDefault();
			if (valueOrDefault > 1f)
			{
				TimeSpan timeSpan = TimeSpan.FromSeconds(valueOrDefault);
				text = ((timeSpan.Hours > 0) ? playerLocalizer["map_chooser.timeleft.remaining_time_hour", new object[3]
				{
					timeSpan.Hours.ToString("00"),
					timeSpan.Minutes.ToString("00"),
					timeSpan.Seconds.ToString("00")
				}] : ((timeSpan.Minutes <= 0) ? playerLocalizer["map_chooser.timeleft.remaining_time_second", new object[1] { timeSpan.Seconds }] : playerLocalizer["map_chooser.timeleft.remaining_time_minute", new object[2] { timeSpan.Minutes, timeSpan.Seconds }]));
			}
			else
			{
				text = playerLocalizer["map_chooser.timeleft.time_over"];
			}
		}
		else
		{
			int? num2 = MapTimeLeft.Rounds(_core, _state, delegate(InvalidOperationException ex)
			{
				_core.Logger.LogWarning(ex, "GameRules not available in TimeleftCommand - using default values");
			});
			if (num2.HasValue)
			{
				int valueOrDefault2 = num2.GetValueOrDefault();
				text = ((valueOrDefault2 <= 1) ? playerLocalizer["map_chooser.timeleft.last_round"] : playerLocalizer["map_chooser.timeleft.remaining_rounds", new object[1] { valueOrDefault2 }]);
			}
			else
			{
				text = playerLocalizer["map_chooser.timeleft.no_time_limit"];
			}
		}
		sender.SendChat(playerLocalizer["map_chooser.timeleft.prefix"] + " " + text);
	}
}
