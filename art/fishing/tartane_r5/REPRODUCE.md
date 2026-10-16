# Reproduce the R5 casting review

Run from the naval repository root with Blender 4.4, Python/Pillow, the
author-supplied Tartane source at `art/fishing/assets/fan3d_tartane/tartaneV2.blend`,
the preserved R12 fisherman scene, and the Quaternius UAL1/UAL2 GLBs recorded
in `art/fishing/SOURCES.md`. The `.blend` source is loaded headlessly and never
saved. The ignored `art/out/` folders hold large intermediate frames and audits.

```powershell
$blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
$boat = 'art/fishing/assets/fan3d_tartane/tartaneV2.blend'
$individual = 'art/fishing/tools/render_tartane_five_stations_r5.py'
$combined = 'art/fishing/tools/render_tartane_crew_cast_r5.py'

& $blender -b $boat -t 2 --factory-startup --python-exit-code 3 --python $individual -- 'art/out/tartane_r5_audit_final' overview ((0..69) -join ',') no-render
& $blender -b $boat -t 2 --factory-startup --python-exit-code 3 --python $individual -- 'art/out/tartane_r5_overview' overview '0,8,16,24,30,35,43,52,61,69'
& $blender -b $boat -t 2 --factory-startup --python-exit-code 3 --python $individual -- 'art/out/tartane_r5_starboard' starboard '24,43,61' render '2,4'
& $blender -b $boat -t 2 --factory-startup --python-exit-code 3 --python $individual -- 'art/out/tartane_r5_port' port '61' render '1,3,5'
& $blender -b $boat -t 2 --factory-startup --python-exit-code 3 --python $combined -- 'art/out/tartane_r5_crew_audit' ((0..101) -join ',') no-render
& $blender -b $boat -t 2 --factory-startup --python-exit-code 3 --python $combined -- 'art/out/tartane_r5_crew_review' ((0..100 | Where-Object { $_ % 4 -eq 0 }) -join ',')
py -3 'art/fishing/tools/make_tartane_r5_review.py' 'art/out/tartane_r5_overview' 'art/fishing/tartane_r5'
py -3 'art/fishing/tools/make_tartane_r5_crew_gif.py' 'art/out/tartane_r5_crew_review' 'art/fishing/tartane_r5/crew_cast_staggered.gif'
py -3 'art/fishing/tools/make_tartane_r5_manifest.py'
```

Copy the chosen side and full-resolution proof frames into this round after
visual inspection. `manifest.json` pins their hashes. The current review uses
the R3 Cycles concept lighting/camera, not the final eight-facing atlas setup;
the manifest records that renderer gate as pending. No game install is involved.
