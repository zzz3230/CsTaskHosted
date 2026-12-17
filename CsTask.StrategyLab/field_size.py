"""Опыт 14. Число участников включает собственную заявку. Сравнение на общих сериях."""
import sys
import numpy as np
import reconstruct as r
import top10 as ten
import tournament as cup

SEEDS = {"train": [11690, 61293], "check": [714561, 291813], "fresh": [816321, 69193]}
SIZES = [*range(30, 41), 50]
FAMILIES = ("regular", "strong", "graph")
PRECISION = 10000 if '--exact' in sys.argv else 100
DIVISOR = 10000 // PRECISION
PUBLISHED = np.rint(r.board[:, 0] * PRECISION).astype(int)


def simulate(part):
    blocks, scales, values, labels, scores = ten.dataset(part)
    names = labels + ["cup", "rescue"] + [f"L{s}" for s in scales if s != 1]
    result = {}
    for seed in SEEDS[part]:
        ids, panel, rng = cup.panelgen(blocks, seed, 120000)
        ratings = r.roster(panel, "mix", rng, round_scores=False)
        visible = ratings.copy()
        visible[:, :, 0] = np.round(visible[:, :, 0], 2)
        selected, _ = r.neighbors(r.features(visible), r.features(r.unique[None])[0], 2400)
        if PRECISION == 100:
            ratings = visible
        for conditioned, ix in [(True, selected), (False, np.arange(2400))]:
            if part == "train" and not conditioned:
                continue
            observed = np.rint(r.repeated(ratings[ix])[:, :, 0] * PRECISION).astype(int)
            shift = PUBLISHED.max() - observed.max(axis=1, keepdims=True)
            indices = ids[ix]
            totals = np.concatenate([scores[g, 0].sum(axis=1) for g in np.split(indices, 12)])
            data = values[indices]
            late = cup.race(data, scales, 1.15, 700, 0, 1.25, 80)[0]
            alternatives = data[:, :, 0].sum(axis=1)[:, scales != 1]
            ours = np.column_stack((np.rint(totals / DIVISOR), np.rint(late / DIVISOR),
                                    ten.rescue(data, scales, 80, 0, 1.03, divisor=DIVISOR)[0],
                                    np.rint(alternatives / DIVISOR))).astype(int)
            assert ours.shape == (len(ix), len(names))
            for family in FAMILIES:
                joined = ten.entrants(panel[ix], observed, data, scales, rng, family, PRECISION)
                modes = ["fixed", "model"] if conditioned else ["random"]
                for mode in modes:
                    rivals, x = joined, ours
                    if mode == "fixed":
                        rivals = joined + shift
                        rivals[:, :18] = PUBLISHED
                        x = ours + shift
                    # Один и тот же префикс соперников при расширении состава.
                    cut = np.stack([np.sort(rivals[:, :n-1])[:, -10] for n in SIZES], axis=1)
                    assert np.all(np.diff(cut, axis=1) >= 0)
                    win = (x[:, None, :] > cut[:, :, None]).mean(axis=0)
                    shared = (x[:, None, :] >= cut[:, :, None]).mean(axis=0)
                    result.setdefault((mode, family), []).append((win, shared, cut))
    return names, result


def summarize(parts):
    names, results = zip(*(simulate(p) for p in parts))
    assert all(n == names[0] for n in names)
    strict, tied, bars = {}, {}, {}
    for key in results[0]:
        win, shared, cut = zip(*(v for res in results for v in res[key]))
        strict[key] = 100 * np.mean(win, axis=0)
        tied[key] = 100 * np.mean(shared, axis=0)
        bars[key] = np.median(np.concatenate(cut), axis=0) / PRECISION
    def average(mode):
        return np.mean([strict[mode, f][:-1] for f in FAMILIES[:2]], axis=(0, 1))
    main = average("fixed")
    print(parts, "strict, fixed / model / random, fixed with ties, graph")
    order = np.argsort(-main)
    selected = ["higher0.3", "linear", "cup", "blend0.3", "vote0.5", "rescue", "count0.75", "vote0.75"]
    for i in dict.fromkeys([*order[:6], *map(names[0].index, selected)]):
        print(names[0][i], np.round([main[i], average("model")[i],
              average("random")[i] if "train" not in parts else np.nan,
              np.mean([tied["fixed", f][:-1, i] for f in FAMILIES[:2]]),
              strict["fixed", "graph"][:-1, i].mean()], 3))
    if "train" in parts:
        return
    for res in results:
        print("control", np.round([np.mean([v[0][:-1, names[0].index(n)] for f in FAMILIES[:2]
                                            for v in res["fixed", f]]) * 100 for n in selected], 3))
    print("N, profile, median, strict", *selected, "with ties", *selected[:3])
    for n in [30, 35, 40, 50]:
        j = SIZES.index(n)
        for family in FAMILIES:
            k = ("fixed", family)
            print(n, family, bars[k][j], *[f"{a[k][j,names[0].index(s)]:.2f}"
                  for a, subset in [(strict, selected), (tied, selected[:3])] for s in subset])


if __name__ == "__main__":
    summarize(["train"] if sys.argv[1] == "train" else ["check", "fresh"])
