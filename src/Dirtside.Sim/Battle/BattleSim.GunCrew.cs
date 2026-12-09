using GunCrewData = Dirtside.Sim.Battle.BattleData.GunCrewData;

namespace Dirtside.Sim.Battle;

// v0.1.6 (crews, plan item 9; the owner, 8 Dec 2026: "Artillery crews need full animations and to be in the correct spots around the gun"). A gun's crew stand at the posts where the gun
// is worked, in the gun's own frame (war.json gunCrew), so they turn with it: the layer at the sight, the loader at the breech (a mortar's beside the muzzle), the ammo carrier at the
// shell stack, the commander a little apart. The able men take the jobs in that order, so when one falls the next steps up. Their work runs from the gun's last shot (Tube.ShotAt):
// first the crew make ready (Tube.Hold, gunCrew.ready: the howitzer's layer pulls the lanyard, a mortar's loader lets the bomb go, the rest duck), then the round leaves; they stay
// ducked a moment (ears), the loader swabs the breech, the carrier takes a shell from the stack and brings it to the hand-over
// spot, the loader rams it home, the commander points out the target; between times they stand at their posts. Rifles are slung for all of it (the picture stows them for these acts).
// The howitzer tank's crew do the same work in its turret (their places are the model's seats; its layer sits at the sight); none of its crew carries a rocket tube.
public sealed partial class BattleSim
{
    /// <summary>Where job <paramref name="job"/> of gun t stands and which way he faces (the rules' yaw). Jobs past the commander are more ammo carriers, standing behind the first.</summary>
    private (float X, float Z, float Yaw) GunPost(Tube t, int job)
    {
        var posts = _d.GunCrew.PostsOf(t.Mortar); var extra = job > GunCrewData.HandOver ? job - GunCrewData.Commander : 0; var p = posts[extra > 0 ? GunCrewData.Ammo : Math.Clamp(job, 0, GunCrewData.HandOver)];
        float left = p.Length > 0 ? p[0] : 0, ahead = (p.Length > 1 ? p[1] : 0) - extra * 0.8f, turn = p.Length > 2 ? p[2] * (MathF.PI / 180) : 0; var (s, c) = MathF.SinCos(t.Yaw);
        return (t.X + left * c + ahead * s, t.Z - left * s + ahead * c, t.Yaw + turn); // the gun's model: its left is (cos, -sin), ahead (sin, cos), as the picture turns it
    }

    /// <summary>The crew's posts round gun k as it is set (a new pit, a gun set up again, the battle's own guns): each man at the post of his place in the crew.</summary>
    private void GunPosts(Tube t, Squad q)
    {
        for (var m = 0; m < q.Count; m++) { var job = m < GunCrewData.Jobs ? m : m + 1; var (x, z, _) = GunPost(t, job); q.PostX[m] = x; q.PostZ[m] = z; q.PostNode[m] = -1; } // past the commander: skip the hand-over spot
    }

    /// <summary>His job: how many able men stand before him in the crew (layer, loader, carrier, commander, then more carriers).</summary>
    private int CrewJob(Tube t, int i) { var n = 0; for (var m = t.First; m < i && m < t.First + t.Count; m++) if (_b[m].Able) n++; return n < GunCrewData.Jobs ? n : n + 1; }

    /// <summary>One of a gun's crew at the gun in its pit (from Served): to his post, then his part of the work. Many threads: writes only himself and his own post.</summary>
    private void CrewWork(int i, ref Body b, Squad q, Tube t)
    {
        var c = _d.GunCrew; var job = CrewJob(t, i); var since = (_tick - t.ShotAt) * Dt; var reload = (t.Mortar ? _d.Mortar : _d.Howitzer).Reload; var handAt = c.Ears + c.Lift + c.Carry;
        var ready = t.Hold > 0; /* making ready: the round leaves at gunCrew.ready (Fires.cs, Squads.cs) */ var working = ready || t.Busy || since < MathF.Max(reload, handAt + c.Load); var ears = ready || since < c.Ears; var at = job; var act = Act.AtPost; var carries = false;
        switch (job)
        {
            case GunCrewData.Layer: act = t.Mortar ? working ? Act.Work : Act.AtPost : ready || since < c.Pull ? Act.Pull : ears ? Act.Ears : working ? Act.Lay : Act.AtPost; break; // the howitzer's layer fires it by the lanyard; the mortar's kneels at its sight
            case GunCrewData.Loader:
                if (t.Mortar && ready) act = Act.Load; // a mortar's loader lets the bomb go down the tube: that is the shot
                else if (ears) act = Act.Ears;
                else if (!t.Mortar && since < c.Ears + c.Swab) act = Act.Swab;
                else if (since >= handAt && (t.Mortar ? t.Busy : since < handAt + c.Load)) act = Act.Load; // a mortar's loader holds the bomb at the muzzle until it goes
                break;
            case GunCrewData.Commander: act = ears ? Act.Ears : t.Busy && (since < c.Ears + c.Spot || since > reload * 1.5f) ? Act.Spot : Act.AtPost; break; // and while the gun is laid for its first shot
            default: // an ammo carrier
                if (ears) act = Act.Ears;
                else if (working && since < c.Ears + c.Lift) act = Act.Lift;
                else if (_w is not null && working && since < handAt + c.Load && job == GunCrewData.Ammo) { at = GunCrewData.HandOver; carries = true; act = Act.Carry; } // he brings it to the loader and holds it out (the view gives him the shell: BattleSim.cs; war only: the battle has no shell to draw, so there he stays at the stack)
                break;
        }
        var (px, pz, face) = GunPost(t, at); if ((uint)b.Slot < (uint)q.PostX.Length) { q.PostX[b.Slot] = px; q.PostZ[b.Slot] = pz; q.PostNode[b.Slot] = -1; }
        b.Job = BodyJob.Crew; var far = (b.X - px) * (b.X - px) + (b.Z - pz) * (b.Z - pz) > 16; var kind = _d.Kinds[b.Kind];
        if (!GoTo(i, ref b, px, pz, -1, (far ? kind.Run : kind.Walk) * b.Pace, 0.25f)) { Do(ref b, carries ? Act.Carry : far ? Act.Run : Act.Walk); return; }
        b.VX = b.VZ = 0; Do(ref b, act); b.Yaw = b.AimYaw = Turn(b.Yaw, face, 6 * Dt);
    }

    /// <summary>One of the howitzer tank's crew in its turret (from Man while he rides): he rides along (RidesAlong puts him at his seat), then works the gun as a pit's crew does, by his
    /// place in the crew, which is his place in the model (howitzer_tank.vehicle.json: commander, layer, loader, ammo carrier). The layer stays on his seat under the sight hood (there is
    /// no standing room under the roof): he lays and fires the gun seated (Lay and Pull; the picture plays them seated on a carrier). Writes only himself.</summary>
    private void GunTankCrew(ref Body b)
    {
        var was = b.Act; var t0 = b.ActTime; RidesAlong(ref b); if (!b.Riding || b.Act == Act.Board || _w is null) return; b.Act = was; b.ActTime = t0;
        var k = b.Carrier - FirstTruck; if ((uint)k >= (uint)_w.Rides.Length || !_w.Rides[k].GunTank) { Do(ref b, Act.Ride); return; }
        ref readonly var r = ref _w.Rides[k]; var c = _d.GunCrew; var since = (_tick - r.ShotAt) * Dt; var ready = r.Hold > 0; var ears = ready || since < c.Ears; var working = ready || r.Mission || r.Cool > 0;
        Act act; switch (b.Slot)
        {
            case 0: act = ears ? Act.Ears : working && since < c.Ears + c.Spot || r.Mission && r.Cool <= 0 ? Act.Spot : Act.AtPost; break; // the commander (the squad's sergeant)
            case 1: act = ready || since < c.Pull ? Act.Pull : working ? Act.Lay : Act.Ride; break; // the layer, seated at the sight: he fires it; off a mission he rides
            case 2: act = ears ? Act.Ears : since < c.Ears + c.Swab ? Act.Swab : since >= c.Ears + c.Lift + c.Carry && since < c.Ears + c.Lift + c.Carry + c.Load ? Act.Lift : Act.AtPost; break; // the loader: the breech is low, he stoops to it
            default: act = ears ? Act.Ears : working && since < c.Ears + c.Lift ? Act.Lift : Act.AtPost; break; // the carrier, at the ready shells in the wall
        }
        Do(ref b, act); b.Job = BodyJob.Crew;
    }

    /// <summary>The howitzer tank's crew: its sergeant commands, the rest are riflemen (the squad's usual machine gunner, his mate and the rocket soldier have no place in a gun's crew).</summary>
    private void GunTankRoles(Squad q)
    {
        var w = WeaponFor(Role.Rifleman);
        for (var i = q.First + 1; i < q.First + q.Count; i++)
        {
            ref var b = ref _b[i]; if (b.Gone || b.Side != Side.Humans || b.Role is not (Role.Gunner or Role.Assistant or Role.Launcher or Role.Medic or Role.Engineer)) continue;
            b.Role = Role.Rifleman; b.Kind = (byte)Rifleman; b.Hp = b.Full = _d.Kinds[Rifleman].Health; b.Rounds = w.Magazine; b.Mags = w.Magazines; b.Mounds = 0;
        }
    }
}
