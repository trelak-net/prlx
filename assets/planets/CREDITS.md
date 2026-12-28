# Planetary map credits

Keep this notice with distributions. The project MIT license covers original code. The upstream imagery and measurements retain their own terms.

* Mercury, Venus atmosphere, Earth day, Mars, Jupiter, Saturn, Uranus and Neptune — [Solar System Scope / INOVE, Solar Textures](https://www.solarsystemscope.com/textures/), [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Original 2K JPEGs, renamed. These are visualization composites with adjusted color and inferred detail, including NASA Blue Marble imagery for Earth. In-game projections, illumination and filtering are derived. Gas giant maps depict cloud tops.
* Moon — [NASA Scientific Visualization Studio, CGI Moon Kit 4720](https://svs.gsfc.nasa.gov/4720/), Ernie Wright, NASA/GSFC, Arizona State University and MIT. LRO LROC WAC color composite with polar fill, 1K. LOLA 16 samples/degree displacement, unsigned half metres with −10,000 m offset. The strip retains the source quantization.
* Mars elevation — [NASA MGS MOLA MEGDR](https://pds-geosciences.wustl.edu/missions/mgs/megdr.html), MOLA Science Team and NASA PDS Geosciences Node, MEGT90N000EB, signed big-endian metres above the areoid. Both elevation strips contain rows 1392 through 1487, north first.
* Mimas — [PIA11118](https://science.nasa.gov/photojournal/map-of-mimas-june-2008/), NASA/JPL/Space Science Institute, Cassini and Voyager. The renderer extracts the cylindrical map inside the frame.
* [Tethys (PIA12560)](https://science.nasa.gov/photojournal/map-of-tethys-february-2010/), [Dione (PIA08413)](https://science.nasa.gov/photojournal/map-of-dione-may-2008/), [Rhea (PIA12561)](https://science.nasa.gov/photojournal/map-of-rhea-february-2010/), [Enceladus (PIA08417)](https://science.nasa.gov/photojournal/map-of-enceladus/), [Iapetus (PIA11116)](https://science.nasa.gov/photojournal/map-of-iapetus-may-2008/) — NASA/JPL/Space Science Institute, Cassini and Voyager mosaics. The renderer removes sheet margins where present.
* Vesta — [PIA14703](https://science.nasa.gov/photojournal/map-of-vestas-equatorial-latitudes-and-southern-hemisphere/), NASA/JPL-Caltech/UCLA/MPS/DLR/IDA, Dawn framing camera. The renderer uses an approximate south-aligned cylindrical placement and fills missing polar coverage and the caption area procedurally.

The two global elevation grids use the same NASA LOLA and MOLA products as the equatorial strips. Each sample is the mean height in metres of an 8 × 8 source block. The [conversion tool](../../tools/prepare_relief.py) checks each input against sources.tsv.

The renderer blends the longitude edges of the Saturn satellite and Vesta sheets to remove the printed borders before mipmap generation.

NASA and JPL material is credited under the [NASA media guidelines](https://www.nasa.gov/nasa-brand-center/images-and-media/) and [JPL image policy](https://www.jpl.nasa.gov/jpl-image-use-policy/). Retain third-party credits and check separate rights for redistribution outside those policies. No endorsement is implied. See sources.tsv in the repository for the input URLs and SHA-256 values.
