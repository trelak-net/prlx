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
