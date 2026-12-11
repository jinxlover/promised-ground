namespace Dirtside.Places;

// v0.3.4 contract (wave 0): the place pass's hook for the turning gun mounts. v034-sky implements Mounts in Places/MountDraw.cs (as DefenceDraw.cs turns the spotlight's yoke): for each
// IWar.CopyMounts row, "<kind name>_mount.place" turned by Yaw at the place head's "mountAt", "<kind name>_barrels.place" pitched by Pitch at "barrelsAt" when it exists. Nothing allocated per body.
public sealed partial class PlacesPart
{
    /// <summary>Each frame, after Defences.</summary>
    partial void Mounts(Dirtside.Live.LiveContext c);
}
