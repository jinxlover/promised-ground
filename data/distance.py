"""Travel times on Tilth. Run: python data/distance.py   (a day is 2400 s: 26 min light, 4 dusk, 10 night)"""
import json
DAY = 2400; J = json.load(open("data/recipes.json"))
WAYS = {"On foot, stopping at night": (2, 1600), "Mule, no road": (4, 1600), "Mule, built road": (8, 2400), "Train": (20, 2400), "Dray aircraft (12 km hops)": (40, 2400)}
PLACES = {"First hills": 1.5, "Second colony": 9, "The Sextons' great court": 18, "Far side of Tilth": 30}
def t(km, v, act):
    s = km * 1000 / v
    return "%.0f min" % (s / 60) if s <= act else "%.1f days" % (s / act)
if __name__ == "__main__":
    print("| | " + " | ".join("%s, %g km" % p for p in PLACES.items()) + " |\n|---|" + "---|" * len(PLACES))
    for n, (v, a) in WAYS.items(): print("| %s | " % n + " | ".join(t(k, v, a) for k in PLACES.values()) + " |")
    print("\nkm a day:", {n: v * a / 1000 for n, (v, a) in WAYS.items()})
    for k in (9, 18): print("rail for %d km at 10 m a piece: %d pieces; days at 60 a day: %.0f, at 200 a day: %.0f" % (k, k * 100, k * 100 / 60, k * 100 / 200))
    print("march to the court, real hours at normal speed: %.1f" % (18000 / 2 / 1600 * DAY / 3600), "| bug force at 3 m/s for 1400 s a day, days from the court: %.1f" % (18000 / 3 / 1400))
    print("60 districts of 4 km:", 60 * 16, "square km, about", round((60 * 16) ** .5), "km across")
