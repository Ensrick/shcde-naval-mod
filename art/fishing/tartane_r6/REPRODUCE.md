# Reproduce the R6 deck-motion review

Run these commands from the naval repo root with Blender 4.4 and Python/Pillow. The author-supplied Tartane `.blend`, R12 fisherman `.blend` and Quaternius CC0 UAL1/UAL2 GLBs are recorded in `art/fishing/SOURCES.md`. The headless scripts load the source hull without saving over it. Intermediate frames go under the ignored `art/out/` tree.

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
$boat = 'art/fishing/assets/fan3d_tartane/tartaneV2.blend'
& $blender -b $boat -t 2 --factory-startup --python-exit-code 3 --python 'art/fishing/tools/audit_tartane_walk_source_r6.py' -- 'art/out/tartane_r6_walk_source.json'
& $blender -b $boat -t 2 --factory-startup --python-exit-code 3 --python 'art/fishing/tools/audit_tartane_locomotion_r6.py' -- 'art/out/tartane_r6_locomotion_audit.json'
& $blender -b $boat -t 2 --factory-startup --python-exit-code 3 --python 'art/fishing/tools/render_tartane_crew_cast_r6.py' -- 'art/out/tartane_r6_full_audit' ((0..131) -join ',') no-render overview
& $blender -b $boat -t 4 --factory-startup --python-exit-code 3 --python 'art/fishing/tools/render_tartane_crew_cast_r6.py' -- 'art/out/tartane_r6_overview' ((0..126 | Where-Object { $_ % 6 -eq 0 }) -join ',') render overview
& $blender -b $boat -t 4 --factory-startup --python-exit-code 3 --python 'art/fishing/tools/render_tartane_crew_cast_r6.py' -- 'art/out/tartane_r6_close' '20,32,44,56,62,68,74,80,88' render close
& $blender -b $boat -t 4 --factory-startup --python-exit-code 3 --python 'art/fishing/tools/render_tartane_crew_cast_r6.py' -- 'art/out/tartane_r6_close' '24,28,36,40,48,52,60,64,72,76,84' render close
py -3 'art/fishing/tools/make_tartane_r6_review.py' 'art/out/tartane_r6_overview' 'art/out/tartane_r6_close' 'art/fishing/tartane_r6'
```

Read `art/out/tartane_r6_locomotion_audit.json` for the failed baseline and candidate comparison, and `art/out/tartane_r6_full_audit/crew_cast_r6_audit.json` for the full synchronized five-sailor sequence. The review media do not establish game readiness or author approval.
