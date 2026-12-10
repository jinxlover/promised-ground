namespace Dirtside.Play;

// v0.3.2 contract (wave 0), E:/Dirtside-data/v032-prep/contract.md section 7. Owned by the contract: the hands' hooks each track fills in its own file (a partial method has one body).
// Until a track fills its hook the call is dropped by the compiler, so the hands work exactly as in v0.3.1.
public sealed partial class Commands
{
    /// <summary>v032-guns (G04): Hand.WalkEnd, each frame: the mouse sets where the Walk ends, a left click fires it, right click or Esc puts it away.</summary>
    partial void WalkEndHand(PlayContext c, PlayInput input);
    /// <summary>v032-workers (G24): Hand.MendBox, each frame: the Mend box's drag and let go (MendTool.cs).</summary>
    partial void MendBoxHand(PlayContext c, PlayInput input);
    /// <summary>v032-orbit (G01): Hand.Call, each frame: the call's aim on the ground, the click or drag that calls it (CommandsCalls.cs).</summary>
    partial void CallHand(PlayContext c, PlayInput input);
    /// <summary>v032-orbit (G01): in Press before the number keys: the "calls" key lights the bar; while lit, 1 to 4 pick a call (take the keys so the group keys don't see them).</summary>
    partial void CallKeys(PlayContext c, PlayInput input);
    /// <summary>v032-guns (G04): in Press before the formation keys: while aiming (Aim, Draw, Sure, WalkEnd) aim.field, aim.walk, aim.hold pick the shape (take the keys); while the Sowers'
    /// or the howitzer tank's fire click is armed, aim.hold toggles its Hold. Not with Ctrl, Alt or the build bar open.</summary>
    partial void AimShapeKeys(PlayContext c, PlayInput input);
}
