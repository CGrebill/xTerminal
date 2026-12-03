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
| Window | Performance mode by default: tint, no desktop blur. Glass mode is optional and blurs the desktop (D-014) |
| Floating surfaces | In-app blur ("glass") for floating panels, palette and popups, in both modes (D-014) |
| UI font | Inter (D-025) |
| Code/monospace font | JetBrains Mono (D-025) |
| Status colours | Success green, failure red, background-finished amber, needs-approval blue, plus purple (was "bell"; to be reassigned) (D-017) |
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
- **Shape:** moderate corner radius (about 6–8 px), 1 px low-contrast borders, soft shadows
  only on floating surfaces.
- **Density:** compact by default (developer tool), with a comfortable option.
- **Motion:** expressive but never in the way (D-054). The edge pulse breathes while attention
  is needed, and block state changes animate. Typing is never animated. Everything respects
  reduce-motion.
- **Icons:** Fluent UI System Icons (MIT) (D-054).
- **Voice:** plain, short, specific. Messages say what happened and what to do next. No blame,
  no jokes in errors.

## Owner answers (D-054)

- **DL-01 References:** no specific reference app. Judge by the style board.
- **DL-02 Accent:** **cyan**.
- **DL-03 Light theme:** **dark only**.
- **DL-06 Glass amount:** **strong, see-through glass**, with a legibility safeguard (minimum tint
  behind text).
- **DL-07 Motion:** **expressive** (breathing pulse, animated state changes), with reduce-motion
  respected.
- **DL-08 Icons:** **Fluent UI System Icons**.

## Still open

- **DL-04 Shape** and **DL-05 Density:** proposed medium radius (6–8 px) and compact. Confirm
  with the style board.
- **DL-09 Status colours vs. cyan:** "needs approval" was blue, too close to cyan. Proposal:
  make "needs approval" violet or magenta, and reassign the old "bell" purple to "AI is working".
