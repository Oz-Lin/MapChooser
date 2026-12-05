using System.Linq;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Players;

namespace MapChooser.Menu;

internal sealed class NumericMenuRenderer(IMenuRenderer html) : IMenuRenderer
{
	private sealed record NumericRenderContext(IMenuRenderContext Original, MenuFrame Frame) : IMenuRenderContext
	{
		public IMenu Menu => Original.Menu;

		public IMenuSession Session => Original.Session;

		public IPlayer Player => Original.Player;

		public void ReportUnsupported(MenuNode node)
		{
			Original.ReportUnsupported(node);
		}
	}

	public const string RendererId = "mapchooser.compat.numeric-html";

	public string Id => "mapchooser.compat.numeric-html";

	public void Render(IMenuRenderContext context)
	{
		NumericFrameNode numericFrameNode = context.Frame.Header.OfType<NumericFrameNode>().FirstOrDefault();
		if ((object)numericFrameNode != null)
		{
			html.Render(new NumericRenderContext(context, numericFrameNode.Frame));
		}
	}

	public void Clear(IPlayer player)
	{
		html.Clear(player);
	}
}
