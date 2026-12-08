"""v0.1.2 (armour W4): pictures for a vehicle's parts on the machine cards (module.<does>, IWar.CopyModules says which a layout has). Drawn from shapes like the rest
of the sheet (make_icons.py): engine, transmission, tracks, wheels, turret ring, breech, barrel, sight, shell rack, digging arm, and the four seats."""
import math


def icons(k):
    def gear(p, x, y, r, c):
        """A cog: teeth round a disc, a hole in the middle."""
        for n in range(8):
            a = n * math.pi / 4; p.bar(x, y, x + math.cos(a) * (r + 7), y + math.sin(a) * (r + 7), 9, c)
        p.disc(x, y, r, c); p.disc(x, y, r * 0.35, k.DARK, lit=False)

    def engine(p):
        """The engine: a block with its cylinders on top, the fan on its face."""
        p.box(24, 54, 98, 104, k.IRON, r=4)
        for x in (32, 50, 68, 86): p.box(x - 7, 34, x + 7, 56, k.STEEL, r=2)
        p.disc(102, 78, 16, k.DARK); p.line([(92, 78), (112, 78)], k.STEEL, 3); p.line([(102, 68), (102, 88)], k.STEEL, 3)

    def transmission(p):
        """The gearbox: two cogs meshed."""
        gear(p, 44, 70, 20, k.IRON); gear(p, 86, 58, 14, k.STEEL)

    def tracks(p):
        """A track run: the belt round its road wheels."""
        p.tracks(14, 114, 72, 36)

    def wheels(p):
        """An axle with a wheel at each end."""
        p.bar(26, 72, 102, 72, 8, k.IRON); p.wheel(24, 72, 22); p.wheel(104, 72, 22)

    def turret(p):
        """The turret on its ring: a dome over a toothed ring."""
        p.box(18, 82, 110, 96, k.IRON, r=6)
        for x in range(24, 108, 10): p.box(x, 92, x + 5, 102, k.DARK, r=1)
        p.poly([(30, 82), (40, 50), (88, 50), (98, 82)], k.OLIVE); p.bar(88, 62, 122, 60, 8, k.DARK)

    def breech(p):
        """The breech: the heavy block behind the gun, its round mouth and the lever."""
        p.box(26, 40, 96, 100, k.STEEL, r=6); p.disc(61, 70, 17, k.DARK, lit=False); p.disc(61, 70, 9, k.INK if hasattr(k, "INK") else k.DARK, lit=False)
        p.bar(96, 52, 118, 30, 8, k.IRON); p.disc(118, 30, 6, k.RED, lit=False)

    def barrel(p):
        """The barrel, with its muzzle brake."""
        p.bar(10, 88, 104, 40, 12, k.IRON); p.box(98, 30, 122, 50, k.DARK, r=3)

    def optics(p):
        """The sight: a periscope head with its blue glass."""
        p.box(46, 50, 82, 112, k.OLIVE, r=3); p.box(36, 20, 92, 54, k.OLIVE_D, r=4); p.box(44, 28, 84, 44, k.BLUE, r=3)

    def rack(p):
        """The shell rack: shells standing in a frame, one hot."""
        p.box(14, 92, 114, 106, k.DARK, r=2)
        for n, x in enumerate((26, 48, 70, 92)):
            c = k.FIRE if n == 2 else k.BRASS if hasattr(k, "BRASS") else k.YELLOW
            p.box(x - 8, 46, x + 8, 92, c, r=2); p.poly([(x - 8, 46), (x, 26), (x + 8, 46)], k.SHELL if hasattr(k, "SHELL") else k.OLIVE)

    def arm(p):
        """The digging arm: boom, stick and bucket."""
        p.bar(20, 104, 62, 34, 12, k.YELLOW); p.bar(62, 34, 98, 70, 10, k.YELLOW); p.poly([(90, 66), (118, 70), (110, 100), (88, 92)], k.IRON); p.disc(62, 34, 7, k.DARK, lit=False)

    def crewman(p, colour):
        """A crewman's head in his padded helmet, his badge colour on it."""
        p.disc(54, 74, 26, k.BONE); p.poly([(26, 70), (32, 44), (54, 36), (76, 44), (82, 70)], k.OLIVE_D); p.box(40, 50, 68, 58, colour, r=2)

    def driver(p):
        """The driver: his head and the steering wheel."""
        crewman(p, k.BLUE); p.ring(100, 86, 18, k.DARK, 6); p.line([(84, 86), (116, 86)], k.DARK, 4); p.line([(100, 86), (100, 104)], k.DARK, 4)

    def gunner(p):
        """The gunner: his head and the cross of his sight."""
        crewman(p, k.RED); p.ring(100, 84, 16, k.RED, 4); p.line([(100, 62), (100, 106)], k.RED, 3, ink=False); p.line([(78, 84), (122, 84)], k.RED, 3, ink=False)

    def loader(p):
        """The loader: his head and a shell in his arms."""
        crewman(p, k.YELLOW); p.box(88, 70, 106, 112, k.YELLOW, r=2); p.poly([(88, 70), (97, 52), (106, 70)], k.OLIVE)

    def commander(p):
        """The commander: his head and his field glasses."""
        crewman(p, k.WHITE); p.disc(92, 92, 11, k.DARK); p.disc(114, 92, 11, k.DARK); p.box(96, 84, 110, 92, k.DARK, r=2); p.disc(92, 92, 5, k.BLUE, lit=False); p.disc(114, 92, 5, k.BLUE, lit=False)

    return {"module.engine": engine, "module.transmission": transmission, "module.tracks": tracks, "module.wheels": wheels, "module.turret": turret, "module.breech": breech,
            "module.barrel": barrel, "module.optics": optics, "module.rack": rack, "module.arm": arm, "module.driver": driver, "module.gunner": gunner, "module.loader": loader,
            "module.commander": commander}
