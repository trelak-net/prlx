# T1 • Atlas terrain data

Run `python3 tools/prepare_atlas.py` from the checkout on a little-endian host. Python 3.10 or later is sufficient. The importer checks SHA-256 digests of the source labels, header and data ranges. It uses HTTP range requests for the large products. An incomplete response, a digest mismatch or an invalid elevation stops the import. Use `--offline` to repeat it with the local cache.

All heights are radial metres above a sphere of radius 1,737,400 m. Vertical scale is 1:1. The source rasters use east longitude, planetocentric latitude and pixel centers. Pixel spacing describes the grid and does not specify vertical accuracy.

| Layer | Source and conversion |
| --- | --- |
| Local | [LROC NAC_DTM_ATLAS](https://data.lroc.im-ldi.com/lroc/view_rdr_product/NAC_DTM_ATLAS), v1.9. The equirectangular projection uses 47° N as the standard parallel and 180° E as the central meridian. The northwest corner is at (−2,810,388 m, 1,448,438 m). The uncompressed GeoTIFF stores little-endian float32 metres, with scale 1, offset 0 and NoData near −3.40282266 × 10³⁸. |
| Region | [SLDEM2015](https://pgda.gsfc.nasa.gov/products/54), V2.0, 0–60° N and 0–120° E, 256 pixels per degree. Extract 2,049 × 1,537 samples from column 10,328 and row 2,708. Convert little-endian float32 kilometres to metres. |
| Globe | [NASA SVS CGI Moon Kit](https://svs.gsfc.nasa.gov/4720/), product 4720. Use the unsigned 16-pixel-per-degree LOLA map. Multiply by 0.5 and subtract 10,000 m. The 1,024 × 512 color map uses the same central meridian of 0°. |

The local grid starts at column 1,472 and row 19,456, counting from zero. The center is at 46.41561636° N, 44.34571911° E. Each of the 64 tiles has 257 × 257 samples. Adjacent tiles share one row or column. Together they cover 4,096 × 4,096 m in the map plane. The importer rejects values outside the open interval from −12,000 to +12,000 m in both crops.

The local manifest records the input URLs, hashes, byte ranges, grid metadata, sample comparisons and output hashes. The comparison reads five original floats from the source rows and checks them against the packed tiles. This checks conversion and indexing. It does not measure instrument error.

See [source credits and terms](../THIRD_PARTY.md) and [the trial criteria](../tasks/T1.md).

## Camera and surface

`AtlasSurface` returns the radial height in metres and the position in an east, up, south frame. Both the camera and the meshes use the same height query. Sample the local grid out to 1,536 m in the map plane. Blend to SLDEM2015 from 1,536 to 2,048 m and to LOLA from 70 to 80 km. The distances use the larger absolute map coordinate. The layers share the same reference radius. The two transition bands smooth differences between the products.

The client uses ten nested grids with steps from 2,048 m down to 2 m. The outer edge of each finer grid shares the samples of the adjacent coarse grid. Each level stores its maximum midpoint deviation from the parent triangles. The refinement estimate projects that deviation or half a grid step, whichever is larger, at the camera clearance. The client adds detail above two pixels and removes it below 1.5 pixels. The displayed step applies to the visible grid directly below the camera. The meshes stay in memory for the whole pass.

The client subtracts the crop center in double precision before it builds the meshes. It translates that origin relative to the camera each frame. The camera uses a constant exposure. The two Sun elevations are 40° and 10°. The client generates the rock positions near the center and the surface grain from fixed seeds. These details serve as visual scale cues. The height query returns the terrain under the rocks.

## Check the terrain transitions

Press **6** or run `tools/play.sh res://Atlas.tscn -- --atlas-ridge`. The ridge path starts 2,100 m south of the center and ends 2,100 m north of it. The camera turns with the path and looks down at 14°. The height data field shows the source of the clearance reading. The grid step shows the mesh spacing in the map plane.

Use **←** and **→** to inspect the following positions. Press **L** to change the sunlight while the camera remains still.

| Time (s) | Height data | Grid step at 1080p |
| --- | --- | --- |
| 0 and 40 | SLDEM2015 | 32 m |
| 1 to 5 and 35 to 39 | NAC and SLDEM2015 | 16 m |
| 6 and 34 | LROC NAC | 16 m |
| 20 | LROC NAC | 2 m |

## Frame times

Run either command on a desktop GPU. Each command repeats 240 fixed positions four times. The first uses the descent. The second uses the ridge pass.

```bash
tools/play.sh --resolution 1920x1080 --disable-vsync res://Atlas.tscn -- --atlas-benchmark
tools/play.sh --resolution 1920x1080 --disable-vsync res://Atlas.tscn -- --atlas-benchmark --atlas-ridge
```

The setup log starts at entry to `Atlas._Ready`. It reports the time for each stage, total elapsed time and managed allocations since the previous stage. The first two frame callbacks mark `first-frame-start` and `after-first-frame`. These times exclude engine startup and do not measure display latency.

The first high and low passes are labeled cold. The repeats are labeled warm. This is the first use of each lighting condition in the process. The benchmark leaves the driver's shader cache in place. It measures wall time between frame callbacks, including first-frame work after scene setup. It reports nearest-rank percentiles, maximum frame interval and peak resident memory for the process. The path uses fixed positions per frame, so benchmark duration depends on rendering speed.
