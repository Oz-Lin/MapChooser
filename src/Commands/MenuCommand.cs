using MapChooser.Menu;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Commands;

public class MenuCommand
{
	private readonly ISwiftlyCore _core;

	private readonly MapChooserMenus _menus;

	public MenuCommand(ISwiftlyCore core, MapChooserMenus menus)
	{
		_core = core;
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
		IMenu menu = _menus.BuildHub(sender);
		if (menu != null)
		{
			menu.Open(sender);
			return;
		}
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(sender);
		sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.hub.empty"]);
	}
}
