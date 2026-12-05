using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MapChooser.Dependencies;
using MapChooser.Menu;
using MapChooser.Models;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Menu.Components;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Helpers;

public sealed class VipExtendVoteManager : IDisposable
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly ExtendManager _extensions;

	private readonly MapChooserConfig _config;

	private readonly ExtensionBallot _ballot = new ExtensionBallot();

	private readonly Dictionary<int, (ulong Session, IMenu Menu)> _menus = new Dictionary<int, (ulong, IMenu)>();

	private CancellationTokenSource? _timer;

	private DateTime _end;

	private bool _disposed;

	public bool IsActive => _ballot.Active;

	public VipExtendVoteManager(ISwiftlyCore core, PluginState state, ExtendManager extensions, MapChooserConfig config)
	{
		_core = core;
		_state = state;
		_extensions = extensions;
		_config = config;
	}

	private bool CanVote(IPlayer player)
	{
		if (player.IsValid && !player.IsFakeClient)
		{
			if (!_config.AllowSpectatorsToVote)
			{
				CCSPlayerController controller = player.Controller;
				return ((controller != null) ? new byte?(controller.TeamNum) : ((byte?)null)) > 1;
			}
			return true;
		}
		return false;
	}

	public void Execute(ICommandContext context)
	{
		if (_disposed || !_config.VipExtend.Enabled)
		{
			return;
		}
		if (!string.IsNullOrWhiteSpace(_config.VipExtend.Permission))
		{
			if (context.IsSentByPlayer)
			{
				IPlayer sender = context.Sender;
				if (sender == null || !sender.IsValid || !_core.Permission.PlayerHasPermission(sender.SteamID, _config.VipExtend.Permission))
				{
					goto IL_0074;
				}
			}
			if (IsActive)
			{
				IPlayer sender2 = context.Sender;
				if (sender2 != null)
				{
					OpenBallot(sender2);
				}
				return;
			}
			if (_state.WarmupRunning || _state.EofVoteHappening || _state.MapChangeScheduled || _state.MapSwitchInFlight || _state.MatchEnded)
			{
				context.Reply(_core.Localizer["map_chooser.extension.busy"]);
				return;
			}
			int voteDuration = _config.VipExtend.VoteDuration;
			bool flag = ((voteDuration < 1 || voteDuration > 300) ? true : false);
			bool flag2 = flag;
			if (!flag2)
			{
				bool flag3 = !_config.VipExtend.LegacyPlurality;
				if (flag3)
				{
					int votePercentage = _config.VipExtend.VotePercentage;
					bool flag4 = ((votePercentage < 1 || votePercentage > 100) ? true : false);
					flag3 = flag4;
				}
				flag2 = flag3;
			}
			if (flag2 || !_extensions.CanExtend(_config.VipExtend.ExtendTimeStep, _config.VipExtend.ExtendRoundStep, _config.VipExtend.RoundBased, ExtensionQuota.Vip))
			{
				context.Reply(_core.Localizer["map_chooser.extension.unavailable"]);
				return;
			}
			IPlayer[] array = _core.PlayerManager.GetAllPlayers().Where(CanVote).ToArray();
			if (array.Length == 0)
			{
				context.Reply(_core.Localizer["map_chooser.extension.unavailable"]);
				return;
			}
			long generation = _ballot.Start();
			_state.ExtensionVoteHappening = true;
			_end = DateTime.UtcNow.AddSeconds(_config.VipExtend.VoteDuration);
			IPlayer[] array2 = array;
			foreach (IPlayer player in array2)
			{
				OpenBallot(player);
			}
			_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.extension.vip_started"]);
			StartTimer(generation);
			return;
		}
		goto IL_0074;
		IL_0074:
		context.Reply(_core.Localizer["map_chooser.extension.no_permission"]);
	}

	private void StartTimer(long generation)
	{
		_timer?.Cancel();
		_timer = _core.Scheduler.DelayAndRepeatBySeconds(1f, 1f, delegate
		{
			Tick(generation);
		});
		_core.Scheduler.StopOnMapChange(_timer);
	}

	public IMenu? BuildBallot(IPlayer player)
	{
		if (_disposed || !IsActive || !CanVote(player))
		{
			return null;
		}
		long generation = _ballot.Generation;
		ulong playerSession = player.SessionId;
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
		IMenuBuilder menuBuilder = _core.CreateMapChooserMenu("mapchooser.compat.vip-extend");
		menuBuilder.AddHeader(new TitleComponent(playerLocalizer["map_chooser.extension.vip_title"])
		{
			Overflow = MenuTextOverflow.None
		});
		bool[] array = new bool[2] { true, false };
		foreach (bool yes in array)
		{
			ButtonComponent component = new ButtonComponent(playerLocalizer[yes ? "map_chooser.extension.yes" : "map_chooser.extension.no"], delegate(MenuActionContext ctx)
			{
				_core.Scheduler.NextTick(delegate
				{
					Cast(ctx.Player, playerSession, generation, yes);
				});
				return ValueTask.CompletedTask;
			})
			{
				Tag = (yes ? "Yes" : "No")
			};
			menuBuilder.Add(component);
		}
		IMenu menu = menuBuilder.Build().WithDefaultOption();
		menu.Tag = "VipExtendVoteMenu";
		_menus[player.Slot] = (playerSession, menu);
		return menu;
	}

	public void OpenBallot(IPlayer player)
	{
		BuildBallot(player)?.Open(player);
	}

	private Dictionary<int, ulong> EligibleSessions()
	{
		return _core.PlayerManager.GetAllPlayers().Where(CanVote).ToDictionary((IPlayer p) => p.Slot, (IPlayer p) => p.SessionId);
	}

	private void Cast(IPlayer player, ulong playerSession, long generation, bool yes)
	{
		if (_state.MatchEnded || _state.MapSwitchInFlight || _state.MapChangeScheduled || _state.EofVoteHappening)
		{
			Reset();
		}
		else if (!_disposed && IsActive && CanVote(player) && player.SessionId == playerSession && _ballot.Cast(generation, player.Slot, playerSession, yes))
		{
			DismissOwned(player);
			player.SendChat(_core.Translation.GetPlayerLocalizer(player)["map_chooser.extension.recorded"]);
			Dictionary<int, ulong> dictionary = EligibleSessions();
			_ballot.Prune(dictionary);
			if (dictionary.Count > 0 && _ballot.Count >= dictionary.Count)
			{
				Finish(generation);
			}
		}
	}

	private void Tick(long generation)
	{
		if (_disposed || !IsActive || generation != _ballot.Generation)
		{
			return;
		}
		if (_state.MatchEnded || _state.MapSwitchInFlight || _state.MapChangeScheduled || _state.EofVoteHappening)
		{
			Reset();
			return;
		}
		_ballot.Prune(EligibleSessions());
		if (DateTime.UtcNow >= _end)
		{
			Finish(generation);
		}
	}

	private void Finish(long generation)
	{
		if (!_disposed && IsActive && generation == _ballot.Generation)
		{
			_ballot.Prune(EligibleSessions());
			int yes = _ballot.Yes;
			int no = _ballot.No;
			bool num = ExtensionPolicy.VotePassed(yes, no, _config.VipExtend.VotePercentage, _config.VipExtend.LegacyPlurality, Random.Shared.Next);
			Reset();
			if (num)
			{
				_extensions.ExtendMap(_config.VipExtend.ExtendTimeStep, _config.VipExtend.ExtendRoundStep, _config.VipExtend.RoundBased, ExtensionQuota.Vip);
				return;
			}
			_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.extension.vip_failed", new object[2] { yes, no }]);
		}
	}

	public void RemovePlayer(int slot)
	{
		_ballot.Remove(slot);
		_menus.Remove(slot);
	}

	private void DismissOwned(IPlayer player)
	{
		if (_menus.TryGetValue(player.Slot, out (ulong, IMenu) value) && value.Item1 == player.SessionId)
		{
			IMenuSession session = _core.Menu.GetSession(player);
			if (session?.Menu == value.Item2)
			{
				session.Dismiss();
			}
		}
	}

	public void Reset()
	{
		_ballot.Reset();
		_state.ExtensionVoteHappening = false;
		_timer?.Cancel();
		_timer = null;
		try
		{
			if (_menus.Count <= 0)
			{
				return;
			}
			foreach (IPlayer item in from p in _core.PlayerManager.GetAllPlayers()
				where p.IsValid
				select p)
			{
				DismissOwned(item);
			}
		}
		catch (Exception exception)
		{
			_core.Logger.LogWarning(exception, "MapChooser: VIP menu cleanup during lifecycle transition");
		}
		finally
		{
			_menus.Clear();
		}
	}

	public void Dispose()
	{
		_disposed = true;
		Reset();
	}
}
