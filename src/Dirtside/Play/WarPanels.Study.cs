using Dirtside.Sim;

namespace Dirtside.Play;

// v0.3.5 (v035-raid, C17): the ship's panel says one line while a young is studied beside it: "Study 2:10", minutes and seconds left (BuildingNow.Study). Nothing else is said of the raid.
public sealed partial class WarPanels
{
    /// <summary>The words of the last whole second shown, made again only when it changes.</summary>
    private string _studyWords = ""; private int _studyShown = -1;

    partial void StudyLine(IUi ui, in BuildingNow b)
    {
        if (b.Study <= 0) return; var left = (int)MathF.Ceiling(b.Study);
        if (left != _studyShown) { _studyShown = left; _studyWords = $"Study {left / 60}:{left % 60:00}"; }
        ui.Text(_studyWords, Ui.Bone, 14);
    }
}
