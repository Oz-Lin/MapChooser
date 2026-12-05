using System;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Players;

namespace MapChooser.Menu;

internal sealed record NumericComponentContext(IMenu Menu, IMenuSession Session, IMenuComponent Component, bool IsFocused, bool IsEnabled, Func<string, string> Translate) : IMenuComponentRenderContext
{
	public IPlayer Player => Session.Player;

	public string RendererId => "centerhtml";
}
