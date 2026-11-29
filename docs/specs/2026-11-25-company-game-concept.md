# Spatium — the builder (concept, draft 4: the hybrid)

> **Status: proposal, not approved.** 2026-11-28. After playing the flight slice the GM found *watching missions is
> fun, operating them is not*. A risk-and-testing concept was rejected as unexciting; a pure builder (draft 3) was
> red-teamed as "a pretty map with a lot of spectating". The GM chose the **hybrid**: a network builder in which each
> new frontier is opened by a challenge flight. This draft folds in both red-team reviews. If approved it supersedes
> "sandbox first" in the game design spec and reopens docking (ADR-0023); both need ADRs.

## 1. The game

**You run a launch company. You design rockets, win each new frontier with a flight the whole company is watching,
and then turn that flight into a route on a network you shape — while two rivals do the same.**

The game has two gears, and the player moves between them all the time:

- **The frontier — a challenge flight.** A named job with a deadline and a rival bidding for it: *"3 t to a polar
  orbit, under 40 M, from this pad, before June."* You design or adapt a rocket, prove it, and watch it fly — live,
  uncertain, with the margins on screen. Winning it opens something: a market, a capability, a place.
- **The network — what you won keeps working.** The proven flight becomes a route. Satellites earn, a station
  consumes, a depot extends reach. You decide where things go and what gets the pads, the factory and the cash.

What it should feel like: *go on, go on…* (a first flight) · *my network is growing* · *my new rocket just made
everything cheaper* · *they got there first — not next time.*

**Pillars**

1. **Every frontier is a flight.** New things are won by flying them, watched, with a real chance of falling short.
2. **What you launch stays and works** — and each kind of asset changes what you have to manage.
3. **Never enough of everything.** Pads, production lines, cash and launch windows are short; every choice costs
   another.
4. **A network you shape.** Where depots sit, which planes a constellation flies, which site a base takes: yours.
5. **Rivals that act.** They fly on the same map, bid for the same jobs, take sites and firsts, and fail.
6. **Honest physics on the strategy map.** Payloads, windows and costs come from the simulation.

Hand-flying survives in a separate **Test Range** (today's sandbox).

## 2. A session, in plain words

*Year one.* A small rocket, cash for two failures. Three jobs are open and you can fly two before the rival does:
a swarm of small satellites to low orbit (easy, pays little); an imaging satellite to a polar orbit (your site makes
that expensive); a comsat to high orbit, just beyond your rocket. Your chief engineer offers three ways to stretch
the rocket — cheap, capable, reliable. You pick, press **Prove**, and watch: upper-stage reserve 2.1 %… 1.4 %… orbit.
The polar job is yours; a line appears on the map.

*Hour 5.* One engine design flies on all three of your rockets — cheap to build, and when it fails on a routine
flight, **everything is grounded** for three weeks while the rival's rockets keep flying. Do you pay for a second
engine line? Meanwhile the station contract opens: the challenge flight is the first automatic docking, and you have
one pad free in the window.

*Hour 20.* The map is a network: tankers to a depot you placed in low orbit, a tug across to lunar orbit, a lander
down to the rim site you took before the rival did. The factory builds four cores a year and five routes want them.
The last frontier is a flight: a crew landing at your own base, on propellant made there.

## 3. Where the decisions are

- **Which jobs to chase.** Named contracts and firsts with deadlines; you cannot fly them all, and the rival takes
  what you leave.
- **What gets the pad, the line and the money.** A factory builds engines and stages at a limited rate; pads turn
  around in days; windows are real. A route, a challenge flight and a research demonstration compete.
- **One engine or several.** Building more of one design makes it cheaper; one failure then grounds every rocket
  that uses it.
- **Where things go.** The board has a second layer — the **network**: destinations as nodes (low orbit, polar orbit,
  high orbit, lunar orbit, the surface), links with a real cost and window rhythm and a **capacity** set by the
  vehicles you assign. Depots are placed on nodes; tugs and tankers are assigned to links; links congest.
  A constellation's orbital planes are dragged over a map of where the customers are. Lunar sites differ in
  sunlight and ice, and there are only a few.
- **How to build it.** Engines (propellant, cycle, pressure, nozzle, thrust) and rockets on a sheet (per stage:
  diameter, tank length, engine and count, recovery). A booster engine, an upper stage, a lander and a tug want
  different things. The chief engineer proposes; the player tunes. The assembly hall stays as the detailed editor.

Cost per kilogram to each destination is the read-out that shows a design got better — beside the previous block and
the rival's — not the goal of the game.

## 4. Watching

Every frontier is flown live: a director camera, a webcast strip with the margins moving, real variation on a first
flight. **Each step up the ladder opens a new kind of shot** — a launch, a booster under parachutes, a satellite
ring forming, a docking, a tanker at your depot, a landing at your base. Routine flights run on the map and in a
corner "pad cam"; anything can be replayed as highlights. "Launch day" — several flights in one window — is an event.

## 5. The ladder, as frontiers

| Frontier (the challenge flight) | Opens | Changes how you play |
|---|---|---|
| Reach orbit | customers | cash and cadence |
| A polar orbit; a high orbit | imaging; comsats | the same rocket costs more to different places |
| Many satellites on one flight | your own constellation | planes over a coverage map; assets wear out |
| Bring a booster back (parachutes) | reuse | a fleet that needs turning round |
| Dock, unattended | a station, crews | the first asset that **consumes** — resupply |
| Refuel in orbit | depots, tankers, a tug | the network: reach by flights, not by size |
| Land on the Moon | sites, a base | windows the real Moon dictates; sites the rival wants |
| Make propellant there | a self-fuelling Moon | the summit: a crewed landing on local propellant |

Research opens the next frontier's design space (a new engine cycle, hydrogen, deep throttling, long coasts,
docking, refuelling) and often ends in the challenge flight itself. Beyond 1.0: Mars on its 26-month windows.

## 6. People, failure, replay

- **A few named voices, no faces:** a chief engineer (the Prove report is in their words), a flight director on the
  webcast, customers, a rival founder in the news wire. Serious, not impersonal. (A step beyond ADR-0017.)
- **Failure is a turn in the story.** A first flight can fall short and the report shows how close each margin came.
  A routine failure names a part and a cause, grounds what shares it, and costs weeks — and happens to rivals too.
  A crew is never lost without a choice the player made.
- **Replay:** the launch site (latitude changes every polar and high-orbit price), the starting rocket, the rivals'
  temperaments, challenge rules ("no hydrogen").

## 7. What it takes

**The question that decides it:** can the ascent autopilot fly rockets the player designs? Today it is hand-tuned on
two vehicles. **Spike result (2026-11-28, branch `spike/autopilot-design-sweep`, 49 generated designs):** today's
program flies 3–6 of them; a short search of the open-loop settings on the real simulation (about 75 flights,
seconds on threads) flies **all 25 that can fly**; the other 24 are bad designs the hall wrongly approves (a weak
upper stage, or a thin margin at high thrust). So the design game is possible with a per-design "trim" search
(2–3 days), a fix to the guidance's early "not enough Δv" verdict, and a hall estimate that knows about upper
stages. A real Prove took 4–5 flights, 4–8 s, within 4 % of the hall. Ascents cost 0.7–2 s each and run correctly
in parallel. Limits found: the smallest rocket the current parts allow is about 206 t; stock adapters and
interstages break under many new shapes.

**Simulation:** a headless world builder; **Prove** (fly once, read the reserve, refine — about 15–30 s in the
background); a mission director in the step; assets as light records drawn analytically (a full vehicle only while
flown or watched); route repeats replayed from the proven flight, which is honest because the simulation is
deterministic; later — plane-targeted launch and phasing, automatic rendezvous with a timed final kilometre, docked
stacks as one body, orbits that drift with the Earth's bulge, a booster on parachutes.
**Game:** company state in a pure assembly; the board with its network layer; contracts and the rivals; factory and
pads; the sheets; research. **Content:** thirty to forty new parts across the whole ladder; tanks and modules
generated, engines and ports authored.

**Steps.** (0) *Days:* the autopilot spike; a paper version of year one for the GM to play; then spikes for Prove
timing, 300 objects, a booster on chutes, a board mock. (1) **Prototype — year one (≈ 4–5 sprints):** a small rocket
from existing parts, the three conflicting jobs, a rival that flies and bids, the rocket sheet with three engine
choices, the one-engine-or-two decision with grounding, Prove with live margins, the board with one thing to place.
Measured with the GM: ten or more choices he hesitates over in half an hour; he chooses to watch the second and
third first flights; he opens the design desk unprompted; he asks for one more year. If not, fall back to challenge
flights with a light company. (2) Vertical slice — to the station. (3) Early access — the Moon.

## 8. Decisions for the GM

1. **Docking back in scope**, always automatic. 2. **Parachute recovery first;** propulsive landing later.
3. **Named voices** (engineer, flight director, rival founder). 4. **Start on a small rocket built from existing
parts** — subject to the autopilot spike. 5. **The summit:** a crewed landing at your own base on local propellant.
6. **No hand-flying in company flights;** the Test Range keeps it.
