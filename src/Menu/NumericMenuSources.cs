using SwiftlyS2.Shared.Menu;

namespace MapChooser.Menu;

internal sealed class NumericMenuSources : IMenuInputMethodSource, IMenuRendererSource
{
	private readonly string menuId;

	private readonly string selectedRendererId;

	public int Priority => int.MaxValue;

	public NumericMenuSources(string menuId, string selectedRendererId)
	{
		this.menuId = menuId;
		this.selectedRendererId = selectedRendererId;
	}

	public bool TryGetInputMethod(string id, out MenuInputMethod method)
	{
		method = MenuInputMethod.Buttons;
		return id == menuId;
	}

	public bool TryGetRenderer(string id, out string rendererId)
	{
		rendererId = selectedRendererId;
		return id == menuId;
	}
}
