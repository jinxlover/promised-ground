using System.Numerics;
using Dirtside.Sim;

namespace Dirtside.Play;

/// <summary>
/// The one style set of the interface (plan H, item 20): glass panels, hairlines, sizes, the top bar. Every number comes from data/interface.json ("style") through
/// <see cref="InterfaceData"/>, read once; nothing here is a literal of its own. Colours are linear, sizes in points (pixels at scale 1).
/// </summary>
public static class UiStyle
{
    private static StyleData S => InterfaceData.Now.Style;

    /// <summary>Panel fill, and the top bar's (lighter still).</summary>
    public static readonly Vector4 Glass = Colour(S.Glass, new StyleData().Glass), GlassStrip = Colour(S.GlassStrip, new StyleData().GlassStrip);
    /// <summary>Alpha of the hairline under a panel's title, of the hairline round a panel, of a floating label's plate, of a tip.</summary>
    public static readonly float TitleHairline = S.TitleHairline, EdgeAlpha = S.EdgeAlpha, Plate = S.Plate, Tip = S.Tip;
    /// <summary>Width of the hairline round panels, and the corners' rounding.</summary>
    public static readonly float Edge = S.Edge, Round = S.Round;
    /// <summary>Inside a panel: padding, a row, a row of the top bar, the gap between rows, the title's height.</summary>
    public static readonly float Pad = S.Pad, Row = S.Row, StripRow = S.StripRow, Gap = S.Gap, TitleBar = S.TitleBar;
    /// <summary>Letter sizes: body, small, the top bar, titles.</summary>
    public static readonly float TextBody = S.TextBody, TextSmall = S.TextSmall, TextStrip = S.TextStrip, TextTitle = S.TextTitle;
    /// <summary>Words on see-through glass get a shadow this far down and right, this dark (times the words' alpha), while the fill's alpha is below ShadowBelow.</summary>
    public static readonly float ShadowOffset = S.ShadowOffset, ShadowAlpha = S.ShadowAlpha, ShadowBelow = S.ShadowBelow;
    /// <summary>A button's fill, resting and under the mouse; the lit one's orange underline.</summary>
    public static readonly float HoverFrom = S.HoverFrom, HoverTo = S.HoverTo, Underline = S.Underline;
    /// <summary>The window size at which the interface is drawn at scale 1.</summary>
    public static readonly float ScaleWidth = MathF.Max(1, S.ScaleWidth), ScaleHeight = MathF.Max(1, S.ScaleHeight);
    /// <summary>The top bar's height; where notices (PAUSED) stand under it; where the side panels begin.</summary>
    public static readonly float TopBar = S.TopBar, NoticeY = S.NoticeY, PanelsY = S.PanelsY;
    /// <summary>The resource strip: a cell's width, the colour square, the amount's slot, the fill line and its alpha, the share of room at which the line turns orange.</summary>
    public static readonly float Cell = S.Cell, Square = S.Square, AmountSlot = S.AmountSlot, FillLine = S.FillLine, FillAlpha = S.FillAlpha, FullAt = S.FullAt;
    /// <summary>The goods in the resource strip, in order. Howitzers and mortars join at the end while there are some.</summary>
    public static readonly Good[] Goods = S.Goods is { Length: > 0 } g ? g : new StyleData().Goods;

    /// <summary>v0.1.1 (A4, data/interface.json "cards"): a tile's size, its picture, the card's picture, the card's width, an icon in a price row, a good's icon on the top bar (points),
    /// and the colour of a number in a price you can't pay now.</summary>
    public static readonly float Tile = MathF.Max(24, InterfaceData.Now.Cards.Tile), TilePicture = MathF.Max(8, InterfaceData.Now.Cards.TilePicture), CardPicture = MathF.Max(16, InterfaceData.Now.Cards.CardPicture),
        CardWide = MathF.Max(120, InterfaceData.Now.Cards.CardWide), RowIcon = MathF.Max(6, InterfaceData.Now.Cards.RowIcon), TopIcon = MathF.Max(6, InterfaceData.Now.Cards.TopIcon),
        TopBright = Math.Clamp(InterfaceData.Now.Cards.TopBright, 0.5f, 3), TopPlate = Math.Clamp(InterfaceData.Now.Cards.TopPlate, 0, 1); // v0.1.1b (note 28)
    /// <summary>v0.1.2 (app): from the colour set the player chose (<see cref="Palette"/>).</summary>
    public static Vector4 Short => Palette.Short;

    /// <summary>A colour from data: [r, g, b, a]; the default if it isn't four numbers.</summary>
    public static Vector4 Colour(float[]? v, float[] fallback) => v is { Length: 4 } ? new Vector4(v[0], v[1], v[2], v[3]) : new Vector4(fallback[0], fallback[1], fallback[2], fallback[3]);
}
