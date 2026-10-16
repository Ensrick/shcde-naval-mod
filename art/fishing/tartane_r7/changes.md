# Tartane R7 — cast-net retrieval research and rejected motion probe

**State: REJECTED as animation, 2026-10-15.** R6's author-accepted deck walk
and turn, and the R1 approved hull scale, remain unchanged. No game file or
sprite was installed.

The existing R3/R6 gear is a circular weighted **cast net**, not a long seine.
One fisher can normally cast and retrieve one such net; another can assist
when a catch is unusually heavy. The handline is pulled by hand, not wound on
a deck reel. It tensions brail lines that gather the weighted rim into a bag,
which is lifted over the gunwale and opened above a catch tub. See
[NOAA's cast-net gear description](https://media.fisheries.noaa.gov/dam-migration/2015_cmp_opinion.pdf),
the [NOAA cast-net construction guide](https://spo.nmfs.noaa.gov/sites/default/files/legacy-pdfs/leaflet579.pdf),
and the [FAO's individual cast-net handling account](https://www.fao.org/4/AC674E/AC674E03.htm).
These sources describe the gear and its operation; they do not prove an exact
900–1400 Mediterranean crew layout. A longer gill/trammel/seine net would need
a different deployment and multi-sailor hauling action.

For our five deck positions, preserve five **independent, staggered** casts.
The owner of each cast net gathers his own line. A free nearby sailor can help
lift a particularly heavy pouch; all five should not tug a single cast net.
The next review sequence must show: rim drawing closed in the water; taut line
pulled hand-over-hand with planted feet, hips and shoulders contributing;
closed pouch lifted over the rail; catch emptied into the tub; empty net
gathered on deck. Do not visually award fish before the haul completes.

The headless `render_tartane_haul_r7.py` probe reused the R6 crew/hull and
added 12 brail lines, but reversed UAL2 `OverhandThrow` for the pull. It ran
seven sampled frame audits and rendered six close frames under ignored
`art/out/tartane_haul_r7_probe/`. The line stayed attached to the hand and
all sampled foot bones stayed on deck, but the net looked like a spherical
wire cage, the hand did not pull hand-over-hand, and the catch was absent.
Numerical checks did not make that motion convincing. This probe is retained
only so another agent does not repeat the same shortcut. A proper haul needs
a suitable full-body donor action or filmed reference and a clothlike net
silhouette; no R7 sprite or install should be produced from this code.
