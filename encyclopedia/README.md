# Onboard encyclopedia

Polish player text, edition 1.1. Run `python3 encyclopedia/check.py` from the repository root. See the [information panel design](../docs/09-onboard-information.md). The game embeds the Polish Markdown and the concise English edition in `en.tsv` (slug, title, text). Both editions share the same graph. The reader maps the five body articles to catalog IDs in `Encyclopedia.cs`. They do not change simulation rules or unlock discoveries.

Each file under `<language>/<kind>/` contains one article. Between the entry markers, read the H3 title, fenced JSON metadata, first paragraph as summary and remaining Markdown as body. Upsert by (id, lang), then resolve links within that language. The keys under links name directed relationships. Replace outgoing links only for imported keys. Separate industrial proposals from M17 hardware and scientific references using origin. Relative source names refer to the M17 Orbital design kit.

## 01 · Statki z programu M17

- [Kepler](pl/ship_model/kepler.md)
- [Polaris](pl/ship_model/polaris.md)
- [Manta](pl/ship_model/manta.md)
- [Gemini](pl/ship_model/gemini.md)

## 02 · Flota naukowa

- [Statek ekspedycyjny](pl/ship_class/expedition.md)
- [Lądownik terenowy](pl/ship_class/lander.md)
- [Statek badań atmosferycznych](pl/ship_class/skimmer.md)
- [Statek instalacyjny](pl/ship_class/installer.md)
- [Kartograf orbitalny](pl/ship_class/mapper.md)
- [Laboratorium kwarantannowe](pl/ship_class/lab.md)

## 03 · Transport i zestawy modułowe

- [Ciągnik międzyorbitalny](pl/ship_class/tractor.md)
- [Rudowiec](pl/ship_class/ore.md)
- [Kontenerowiec liniowy](pl/ship_class/container.md)
- [Transportowiec ponadgabarytowy](pl/ship_class/heavy.md)
- [Transportowiec zakładów przemysłowych](pl/ship_class/factory.md)
- [Zbiornikowiec kriogeniczny](pl/ship_class/cryo.md)
- [Wodowiec](pl/ship_class/water.md)
- [Chłodniowiec](pl/ship_class/cold.md)
- [Kurier priorytetowy](pl/ship_class/courier.md)
- [Lichtuga orbitalna](pl/ship_class/lighter.md)

## 04 · Ładunki odłączane

- [Rama kontenerowa](pl/module/rack.md)
- [Barka fabryczna](pl/module/modulebarge.md)
- [Kaseta urobku](pl/module/silo.md)

## 05 · Wydobycie, budowa i utrzymanie

- [Prospektor](pl/ship_class/prospector.md)
- [Statek wydobywczy](pl/ship_class/miner.md)
- [Kruszarka orbitalna](pl/ship_class/crusher.md)
- [Statek do pozyskiwania lodu](pl/ship_class/ice.md)
- [Mobilna huta](pl/ship_class/smelter.md)
- [Statek montażowy](pl/ship_class/builder.md)
- [Holownik portowy](pl/ship_class/tug.md)
- [Warsztat mobilny](pl/ship_class/workshop.md)
- [Statek odzysku](pl/ship_class/salvage.md)

## 06 · Załogi i ratownictwo

- [Prom załogowy](pl/ship_class/ferry.md)
- [Liniowiec międzyplanetarny](pl/ship_class/liner.md)
- [Statek ratowniczy](pl/ship_class/rescue.md)
- [Statek szpitalny](pl/ship_class/hospital.md)

## 07 · Sondy i pojazdy bezzałogowe

- [Sonda przelotowa](pl/probe_class/flyby.md)
- [Orbiter pomiarowy](pl/probe_class/orbiter.md)
- [Sonda atmosferyczna](pl/probe_class/drop.md)
- [Sonda rdzeniowa](pl/probe_class/core.md)
- [Kapsuła powrotna próbek](pl/probe_class/return.md)
- [Łazik badawczy](pl/probe_class/rover.md)
- [Dron inspekcyjny](pl/probe_class/inspector.md)
- [Przekaźnik orbitalny](pl/probe_class/relay.md)

## 08 · Stacje orbitalne M17

- [Hestia](pl/station_class/hestia.md)
- [Vulcan](pl/station_class/vulcan.md)
- [Argus](pl/station_class/argus.md)
- [Nereus](pl/station_class/nereus.md)

## 09 · Porty i placówki powierzchniowe

- [Terminal ram ładunkowych](pl/station_class/terminal.md)
- [Stacja hydroponiczna](pl/station_class/farm.md)
- [Kopalnia powierzchniowa](pl/station_class/pit.md)
- [Kosmodrom powierzchniowy](pl/station_class/port.md)
- [Obserwatorium ciszy radiowej](pl/station_class/quiet.md)

## 10 · Typy widmowe gwiazd

- [O · gwiazdy błękitne](pl/astro_class/sp_o.md)
- [B · gwiazdy błękitnobiałe](pl/astro_class/sp_b.md)
- [A · gwiazdy białe](pl/astro_class/sp_a.md)
- [F · gwiazdy żółtobiałe](pl/astro_class/sp_f.md)
- [G · gwiazdy typu słonecznego](pl/astro_class/sp_g.md)
- [K · gwiazdy pomarańczowe](pl/astro_class/sp_k.md)
- [M · gwiazdy czerwone](pl/astro_class/sp_m.md)

## 11 · Klasy jasności MK

- [I · nadolbrzymy](pl/astro_class/lum_i.md)
- [II · jasne olbrzymy](pl/astro_class/lum_ii.md)
- [III · olbrzymy](pl/astro_class/lum_iii.md)
- [IV · podolbrzymy](pl/astro_class/lum_iv.md)
- [V · gwiazdy ciągu głównego](pl/astro_class/lum_v.md)

## 12 · Obiekty podgwiazdowe i pozostałości gwiazd

- [Brązowy karzeł](pl/astro_class/brown.md)
- [Biały karzeł](pl/astro_class/white.md)
- [Gwiazda neutronowa](pl/astro_class/neutron.md)
- [Czarna dziura o masie gwiazdowej](pl/astro_class/blackhole.md)

## 13 · Status obiektów w Układzie Słonecznym

- [Planeta Układu Słonecznego](pl/astro_class/planet.md)
- [Planeta karłowata](pl/astro_class/dwarf.md)
- [Małe ciało Układu Słonecznego](pl/astro_class/small.md)
- [Satelita naturalny](pl/astro_class/moon.md)

## 14 · Budowa planet i terminy używane przy egzoplanetach

- [Planeta skalista](pl/astro_class/rocky.md)
- [Gazowy olbrzym](pl/astro_class/gas.md)
- [Lodowy olbrzym](pl/astro_class/icegiant.md)
- [Superziemia](pl/astro_class/super.md)
- [Minineptun](pl/astro_class/mini.md)
- [Gorący jowisz](pl/astro_class/hot.md)

## 15 · Planetoidy, komety i drobna materia

- [Planetoida](pl/astro_class/asteroid.md)
- [Planetoida typu C](pl/astro_class/type_c.md)
- [Planetoida typu S](pl/astro_class/type_s.md)
- [Planetoida typu M](pl/astro_class/type_m.md)
- [Kometa](pl/astro_class/comet.md)
- [Meteoroid](pl/astro_class/meteoroid.md)

## 16 · Populacje orbitalne

- [Pas główny planetoid](pl/astro_class/mainbelt.md)
- [Trojańczyk](pl/astro_class/trojan.md)
- [Obiekt Pasa Kuipera](pl/astro_class/kuiper.md)
- [Plutino](pl/astro_class/plutino.md)
- [Obiekt dysku rozproszonego](pl/astro_class/scattered.md)

## 17 · Atlas obiektów rzeczywistych

- [Słońce](pl/body/sun.md)
- [Mars](pl/body/mars_body.md)
- [Deimos](pl/body/deimos.md)
- [Ceres](pl/body/ceres_body.md)
- [Pluton](pl/body/pluto.md)

## 18 · Producenci statków

- [Stocznia Przesilenie](pl/manufacturer/zenith.md)
- [Odrzańskie Zakłady Lotnicze](pl/manufacturer/odra.md)
- [Cirrus Aeroworks](pl/manufacturer/cirrus.md)
- [Bifora Robotics](pl/manufacturer/bifold.md)
- [Stocznia Klin](pl/manufacturer/klin.md)
- [Basalt Heavy Industries](pl/manufacturer/kiln.md)
- [Brina Cryosystems](pl/manufacturer/brina.md)
- [Portico Transit Works](pl/manufacturer/portico.md)

## 19 · Korporacje i operatorzy

- [Biuro Probiercze Perygeum](pl/corporation/assay.md)
- [Konsorcjum Siódmej Żyły](pl/corporation/seam.md)
- [Huty Półcienia](pl/corporation/ember.md)
- [Łącznik Interorbitalny](pl/corporation/chain.md)
- [Wodociągi Dalekiego Pasa](pl/corporation/spring.md)
- [Próg Paliwowy](pl/corporation/sill.md)
- [Ogrody Długiej Nocy](pl/corporation/orchard.md)
- [Remora Odzysk Orbitalny](pl/corporation/remora.md)

## 20 · Kopaliny i materiały konstrukcyjne

- [Urobek skalny](pl/resource/rawore.md)
- [Koncentrat żelazowo-niklowy](pl/resource/concentrate.md)
- [Złom segregowany](pl/resource/scrap.md)
- [Stop konstrukcyjny Fe–Ni](pl/resource/alloy.md)
- [Regolit budowlany](pl/resource/regolith.md)
- [Spieki regolitowe](pl/resource/ceramic.md)

## 21 · Woda, gazy i materiały napędowe

- [Lód surowy](pl/resource/waterice.md)
- [Woda oczyszczona](pl/resource/purified.md)
- [Dwutlenek węgla](pl/resource/co2.md)
- [Ciekły tlen · LOX](pl/resource/lox.md)
- [Ciekły wodór · LH₂](pl/resource/lh2.md)
- [Ciekły metan · LCH₄](pl/resource/lch4.md)
- [Ksenon · Xe](pl/resource/xe.md)
- [Krypton · Kr](pl/resource/kr.md)
- [Azot sprężony · N₂](pl/resource/n2.md)

## 22 · Obieg biologiczny

- [Sole nawozowe](pl/resource/nutrients.md)
- [Biomasa spożywcza](pl/resource/biomass.md)

## 23 · Napędy chemiczne

- [Silnik metanowo-tlenowy](pl/propulsion/methalox.md)
- [Silnik wodorowo-tlenowy](pl/propulsion/hydrolox.md)

## 24 · Napędy elektryczne

- [Silnik Halla](pl/propulsion/hall.md)
- [Silnik jonowy z siatkami](pl/propulsion/grid.md)
- [Elektrotermiczny silnik wodny](pl/propulsion/steam.md)

## 25 · Precyzyjne manewry

- [Dysze na zimny gaz](pl/propulsion/coldgas.md)

## 26 · Napędy z reaktorem

- [Napęd jądrowy termiczny](pl/propulsion/ntr.md)
- [Napęd jądrowy elektryczny](pl/propulsion/nep.md)

## 27 · Napęd fotonowy

- [Żagiel słoneczny](pl/propulsion/sail.md)
