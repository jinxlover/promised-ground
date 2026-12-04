"""Toy model of one Sexton district. Run: python data/bug_cycle.py
Shell and salt are never created: they move between the ground, living bodies and the dead. Sap is made daily by gardens,
and gardens only grow as well as the salt left in the ground allows. Memory lives in bodies and passes on only if the dead are returned."""
import json, os
KIND = {  # shell, salt, sap, days to raise
 "Keeper": (2, 1, 2, 1), "Carrier": (3, 1, 3, 2), "Rider": (1, 0, 1, 1), "Hurrier": (4, 1, 4, 2), "Shoveller": (8, 2, 4, 3), "Censer": (6, 2, 8, 3),
 "Lych": (10, 2, 4, 3), "Beadle": (10, 4, 8, 6), "Mourner": (8, 2, 8, 3), "Underminer": (8, 2, 6, 3), "Bier": (30, 6, 12, 6), "Verger": (400, 80, 120, 20)}
NIGHT_TEN = {"Rider": 60, "Shoveller": 14, "Hurrier": 5, "Censer": 2, "Bier": 2, "Beadle": 2}   # two links, never one: DOCTRINE.md 3b
COPPER = {"Beadle": 4, "Comb": 60, "Great Comb": 400}                           # what carries the hive link. Dug once, then used again and again
BUILT = {"Comb": (120, 20, 60, 2), "Great Comb": (800, 120, 300, 12)}           # shell, salt, sap, days for six Masons. Circles: DOCTRINE.md 3b
SHELL, SALT, SAP = 4, 1, 3             # an average body
SALT0, SHELL0, GARDEN = 12000, 16000, 120  # ground salt, ground shell, sap a day at full health
UPKEEP, AGE = 0.10, 0.02               # sap a day each; share that dies of age each day

def run(days=200, scrape_from=None, scrapers=0, raid_every=0, raid_loss=0, returned=1.0, give_back=0, stop=None):
    """returned = share of the raid dead that gets home. give_back = salt a day put back by a Return yard."""
    pop, sap, salt, shell, know, lost = 750.0, 300.0, float(SALT0), float(SHELL0), 100.0, 0.0
    start = salt + pop * SALT + shell + pop * SHELL; taken = given = 0.0; log = []
    for d in range(1, days + 1):
        if scrape_from and d >= scrape_from and not (stop and d >= stop):
            t = min(salt, 300 * scrapers); u = min(shell, 300 * scrapers); salt -= t; shell -= u; taken += t + u       # one scraper lifts 400 barrow earth a day: 300 salt, 300 shell
        if give_back and stop and d >= stop: salt += give_back; given += give_back
        health = min(1.0, salt / SALT0); sap += GARDEN * health - pop * UPKEEP
        dead = pop * AGE
        if sap < 0: h = min(pop - dead, -sap / SAP); dead += h; sap = 0.0       # hunger: the weakest go, and feed the rest
        pop -= dead; salt += dead * SALT; shell += dead * SHELL                 # the old and hungry are always returned
        if raid_every and d % raid_every == 0:
            k = min(pop * .5, raid_loss); pop -= k; salt += k * returned * SALT; shell += k * returned * SHELL
            lost += k * (1 - returned); taken += k * (1 - returned) * (SALT + SHELL); know *= 1 - (1 - returned) * k / (pop + k)
        born = max(0.0, min(sap / SAP * .5, pop * .12, salt / SALT, shell / SHELL)); sap -= born * SAP; salt -= born * SALT; shell -= born * SHELL; pop += born
        log.append((d, pop, 100 * health, know))
        assert abs(salt + shell + pop * (SALT + SHELL) + taken - given - start) < 1e-3, "matter was created or lost"
    return log
S = [("Left alone", dict()),
     ("We raid them, the dead go home", dict(raid_every=5, raid_loss=80, returned=.95)),
     ("We raid them and burn the dead", dict(raid_every=5, raid_loss=80, returned=.05)),
     ("One scraper from day 8", dict(scrape_from=8, scrapers=1)),
     ("Three scrapers from day 8", dict(scrape_from=8, scrapers=3)),
     ("One scraper, stopped on day 30", dict(scrape_from=8, scrapers=1, stop=30)),
     ("One scraper, stopped on day 30, then a Return yard", dict(scrape_from=8, scrapers=1, stop=30, give_back=80))]
rows = []
for n, k in S:
    L = run(**k); at = lambda d: L[d - 1]
    low = next((x[0] for x in L if x[2] < 75), None)
    rows.append((n, [round(at(d)[1]) for d in (10, 40, 100, 200)], round(at(40)[2]), round(at(200)[2]), round(at(200)[3]), low))
    print("%-52s bugs d10/40/100/200 %-24s ground d40 %3d%% d200 %3d%%  memory left %3d%%  hungry from day %s" % ((n,) + rows[-1][1:2] + rows[-1][2:]))
tot = [sum(KIND[k][i] * q for k, q in NIGHT_TEN.items()) for i in range(3)]
print("night-ten force costs shell/salt/sap", tot, "= bodies", sum(NIGHT_TEN.values()), "; days of spare garden sap:", round(tot[2] / (GARDEN * .4), 1))
json.dump(dict(kinds=KIND, night_ten=NIGHT_TEN, night_ten_cost=tot, copper=COPPER, built=BUILT, scenarios=rows), open(os.path.join(os.path.dirname(__file__), "bug_cycle.json"), "w"), indent=1)
