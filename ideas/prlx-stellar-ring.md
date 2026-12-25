# prlx • A world above the horizon

**Future design proposal** · Optional exploration destination · No change to current milestones

A stellar-scale rotating habitat inspired by the physical premise of Larry Niven’s *Ringworld*. The dimensions are a scale study. Geography, infrastructure, history and encounters belong to the prlx setting. Keep the identity of the builders open.

## First sight

The pilot emerges well above the plane of a star system. A narrow bright line crosses the forward camera. It holds its shape when the pilot changes exposure. A telescope resolves coastlines. A sequence of observations reveals that all of them share the same angular speed.

Later, on the ground, the pilot can trace a continuous band of terrain rising on two sides of the sky. Parallel to the spin axis the ideal surface is flat. Along the direction of rotation it curves upward. At this radius the rise above a local tangent after 1,000 km is only about 3.27 m. Preserve the nearly flat foreground and let the remote arc convey the scale. In the middle of the band the star stays near the zenith. Moving shades can create nights independently of the rotation period.

## The first playable experiment

Start above an exposed maintenance deck on the inner face, away from the atmosphere. The pilot has already matched its angular speed. The task is to touch down gently with a ship rated for 1 standard gravity. The critical instrument is the remaining radial braking acceleration.

Use a circular cylinder around a fixed, solar-mass star. Neglect ring self-gravity, structural deformation and drag. Treat material strength and active centering as capabilities of the fictional builders. These inputs are configurable.

| Input or result | Value |
| --- | ---: |
| Inner radius R | 153,000,000 km |
| Axial width | 1,600,000 km |
| Rotation period T | 810,000 s, or 9.375 Earth days |
| Surface speed | 1,186.82 km/s |
| Free circular speed at R, for comparison | 29.45 km/s |
| Effective weight at the deck | 9.20055 m/s², about 0.9382 g |
| Remaining radial braking acceleration at full thrust | 0.60610 m/s² |

Use SI units. Let ω = 2π/T and μ = 1.32712440041279419 × 10²⁰ m³/s². At the inner equator, effective acceleration toward the deck is ω²R − μ/R². Thrust for hover points toward the star. The circular-orbit speed difference is a local comparison, not a transfer solution.

### Three regression cases

All cases start with local corotation at radius R − h. A positive closing speed points radially outward toward the deck. Apply any thrust exactly toward the star. The limits below assume zero input latency and no safety allowance.

| Initial condition | Expected outcome |
| --- | --- |
| 100 m clearance, zero closing speed, engines off | Contact in about 4.66 s at 42.90 m/s. |
| 100 m clearance, 10 m/s closing, immediate 1 g thrust | Radial closure stops after about 16.50 s with 17.51 m remaining. |
| 80 m clearance, 10 m/s closing, immediate 1 g thrust | Contact at about 1.74 m/s despite full thrust. |

For a first check allow 0.02 s, 0.05 m and 0.05 m/s differences. The short-range estimate is v² divided by twice the available braking acceleration. Verify with a free trajectory in the inertial frame. Under purely radial forces, specific angular momentum stays constant. Never add centrifugal acceleration to an inertial integrator.

## Fit with prlx

- Keep one gate in the system. Explore two designs before choosing a location. A free gate preserves the long rendezvous challenge. A gate fixed to a rim facility inherits the local speed through the existing velocity mapping. An unpowered craft that exits in step with the deck will immediately start drifting toward it.
- Treat the habitat as one rotating frame. Use a cylindrical surface coordinate, a wrapped azimuth, an axial coordinate and a local height. Present the port's actual velocity at its contact point. Reuse docking cameras and telemetry.
- Prototype a single deck, one distant analytic ring and a local patch. Keep the body state in double precision. Use local coordinates for ground contact and graphics. Test tile continuity across the azimuth seam.
- Leave a clue for the pilot. At several sites the pattern of light and shade follows a calendar that no longer agrees with anything in the system. What was it keeping time with?

## References

- [The Universe of Larry Niven, Megastructures](https://www.larryniven.net/?q=megastructures) for the illustrative scale and rotation period.
- [JPL, Astrodynamic Parameters](https://ssd.jpl.nasa.gov/astro_par.html) for the solar gravitational parameter.
- [NIST, standard acceleration of gravity](https://physics.nist.gov/cgi-bin/cuu/Value?gn=) for the 1 g thrust reference.
