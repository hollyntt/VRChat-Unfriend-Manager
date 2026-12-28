using System.Numerics;

namespace VRCUFM.UI;

/// <summary>One entry in the toast stack, drawn by <see cref="UIWidgets.DrawToasts"/> and added via <c>Program.ShowToast</c>.</summary>
public class ToastItem
{
    public string Title = "";
    public string Msg = "";
    public float Remaining;
    public Vector4 TextCol = UITheme.Accent;
}
