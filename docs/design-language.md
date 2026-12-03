# Design language

> **Draft, under discussion.** Visual and verbal identity for xTerminal. Items marked
> **Decided** trace to `decisions.md`. Everything else is a proposal.
>
> Visual style board (private to the owner): https://claude.ai/artifact/2Cq438b3MDBdQXcCtsbQ2Q.
> It has three artboards: foundations, the app window, and components.

## Already decided

| Area | Decision |
| --- | --- |
| Overall feel | Dark, modern, sleek, glassy (original notes) |
| Platform | Windows 11 only, so Windows 11 visuals (Mica and acrylic backdrops) can be relied on with no Windows 10 fallbacks (D-068) |
| Window | Performance mode by default: tint, no desktop blur. Glass mode is optional and blurs the desktop. Glass falls back Mica → Acrylic → tint → opaque (D-014); the order is open (AQ-94, below) |
| Floating surfaces | In-app blur ("glass") for floating panels, palette and popups, in both modes (D-014) |
| UI font | Inter (D-025) |
| Code/monospace font | JetBrains Mono (D-025) |
| Accent | Cyan, for focus, selection, links and the brand (D-054) |
| Theme | Dark only; the high-contrast theme stays (D-054, D-038) |
| Status colours | Success green, failure red, background-finished amber (D-017). Needs approval and needs input: **violet**. AI is working: **purple** (D-067, AQ-38). Exact hues are theme tokens |
| Shape and density | Corner radius about 6–8 px; compact density by default, with a comfortable option (AQ-39, accepted as recommended under D-067) |
| Glass | Strong, see-through glass for floating surfaces, with a minimum tint behind text (D-054) |
| Motion | Expressive; never on the typing path; reduce motion turns it down (D-054) |
| Icons | Fluent UI System Icons (D-054) |
| Accessibility | High-contrast theme, honour "reduce motion" (D-038) |
| Language | Self-descriptive, task-centric command names (D-045, D-049, D-053) |

## Proposed starting direction: "quiet dark glass"

- **Neutrals:** near-black, slightly cool (blue-grey) backgrounds in 3–4 elevation steps;
  surfaces get lighter as they come forward.
- **Colour is for meaning:** one signature accent for focus, selection and links. Status
  colours appear only when something has a status. Content stays calm.
- **Glass where it earns it:** things that float over content (palette, popups, floating
  panels) are strong see-through glass (D-054). Docked areas are solid, for speed and
  legibility.
- **Blocks:** a quiet card with a thin left "status rail" coloured by state (running, success,
  failed). The edge pulse uses the same colours, so meaning is consistent from block to window.
  One table maps each block state to its rail colour, pulse, announcement and RPC event
  (`architecture.md` §6.6).
- **Running:** the rail uses a `status.running` token. It defaults to the cyan accent (animated),
  and a theme can set it apart so "running" and "focused" look different (`architecture.md` §6.6,
  AQ-38).
- **Warnings:** a warning rail colour of its own, distinct from the amber background-finished
  pulse (AQ-38). The hue is not chosen yet.
- **Shape:** moderate corner radius (about 6–8 px), 1 px low-contrast borders, soft shadows
  only on floating surfaces.
- **Density:** compact by default (developer tool), with a comfortable option.
- **Motion:** expressive but never in the way (D-054). The edge pulse breathes while attention
  is needed, and block state changes animate. Typing is never animated. Everything respects
  reduce-motion.
- **Icons:** Fluent UI System Icons (MIT) (D-054).
- **Voice:** plain, short, specific. Messages say what happened and what to do next. No blame,
  no jokes in errors.

## Owner answers (D-054, D-067)

- **DL-01 References:** no specific reference app. Judge by the style board.
- **DL-02 Accent:** **cyan**.
- **DL-03 Light theme:** **dark only**.
- **DL-04 Shape** and **DL-05 Density:** **corner radius about 6–8 px** and **compact by default**,
  with a comfortable option. These are AQ-39's recommendation, accepted under D-067's default
  rule, and can be revisited. The owner was content with the style board's radius and density.
- **DL-06 Glass amount:** **strong, see-through glass**, with a legibility safeguard (minimum tint
  behind text).
- **DL-07 Motion:** **expressive** (breathing pulse, animated state changes), with reduce-motion
  respected.
- **DL-08 Icons:** **Fluent UI System Icons**.
- **DL-09 Status colours vs. cyan:** **violet** for "needs approval" and "needs input", **purple**
  for "AI is working" (D-067, AQ-38). This moves "needs approval" away from D-017's blue, which
  was too close to the cyan accent, and reassigns the old "bell" purple.

## Still open

- **AQ-94 Glass fallback order** (architecture §13.9, open). D-014's chain starts with Mica, which
  isn't see-through, and on Windows 11 Mica always succeeds, so Glass mode would never reach
  Acrylic. D-054 asks for strong, see-through glass. Recommendation: Glass mode uses Acrylic →
  tint → opaque, with Mica offered as a "subtle" glass style. This would amend D-014. Spike S-08
  tests in-app blur over both.
