# Fish beside native Granary foods, and first Market integration

State: **PROPOSED**. The 26-fish R10 salt-lined tray is unchanged. The local comparison at `../review/fish_granary_native_comparison.png` places its 64×32 transparent sprite at the same unscaled floor datum as locally extracted native Bread (`anim_goods 3`), Apples (`155`), Cheese (`163`) and Meat (`184`). It is a scale and palette mockup, **not** a screenshot or a live Granary placement. The Fish tray reads as a short, flat stockpile beside the taller foods. Author visual review is still needed. The native food sprites and the comparison stay in the ignored `review/` folder; Firefly art is not checked into this mod.

Rebuild the comparison without launching the game:

```powershell
py -3.13 art/tools/preview_fish_granary_context.py --game 'C:\Program Files (x86)\Steam\steamapps\common\Stronghold Crusader Definitive Edition'
```

The R7 two-mackerel 48×32 icon is promoted to embedded normal/hover Market art by `art/tools/build_fish_market_icons.py`. Its fish is Randibu's CC BY 4.0 European mackerel; see `CREDITS.md` and `MACKEREL_R7.md`. The runtime source adds a native-styled Fish button/count to Trading Food, a price entry, and manual trading through the game's existing trade view. It does not use native Fish goods IDs; the Market command temporarily uses a visible native food to enter the panel, but redirects Fish Buy/Sell to the mod's saved ledger. All native controls are restored on exit; the read-only icon is restored if the Fish Market extension fails. The Market source is **installed as 0.2.7, but not visually accepted**. The author has not yet launched the game to test it.

Offline validation: plugin compile with zero warnings, Fish buy/sell atomicity, no partial sale on shortage, owner and duplicate-Granary checks, save/load retention, and 31,941 total offline assertions. These do not prove the Noesis command path, Medium armor hook coexistence, world pile placement, or gameplay balance. Fish still does not count toward meals, rationing, variety or shared Granary capacity. World art will need a scoped native Granary allocation/render route; simply substituting an existing food frame would overwrite that food.
