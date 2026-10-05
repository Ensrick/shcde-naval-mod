# Fishing Wharf shoreline 0.2.1: native evidence

Source commit: `67c43385573ceced85486c6f195035b8396840c3`.
Installed plugin SHA-256: `7B9ABA13F1E3222DEBAF126D82C6F438435C87D49E1DEC3A6EB6A90C34A4D1FD`.
The installed receipt is `runtime/installed.json`; the previous 0.2.0 install
is archived by `runtime/install.ps1` and can be restored with
`runtime/rollback.ps1` when the game is closed.

- `archipelago-result.txt` and `archipelago-clicks.txt`: a hidden native
  editor load of the author's Archipelago map, with shoreline clicks copied
  from the prior failed skirmish log. Ten of 23 clicks resolved to a land
  carrier and full 69-cell sea berth. At `(490,338)`, native Hunter creation
  succeeded at `(492,336)` and its worker entrance `(493,339)` was walkable.
  This audit ran against a candidate before the final facing-preservation
  adjustment; that adjustment does not change site eligibility.
- `installed-fishing-result.txt`, `installed-fishing-trace.txt`, and
  `installed-plugin.sha256`: the final 0.2.1 package passed a paid water-click
  build, five-worker boarding, two Fish deliveries, and actual native
  save/load. Ordinary Hunters and military collision behavior remained intact.

These automated checks establish the native contracts. They do not prove the
visible skirmish cursor, structure art, or Granary label is satisfactory;
the author's in-game QA is pending. The shore structure still displays
temporary Hunter Hut art, and Fish is separate stock rather than edible food.
