# Design language

> **Draft, under discussion.** Visual and verbal identity for xTerminal. Items marked
> **Decided** trace to `decisions.md`. Everything else is a proposal.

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
  panels) are frosted. Docked areas are solid, for speed and legibility.
- **Blocks:** a quiet card with a thin left "status rail" coloured by state (running, success,
  failed). The edge pulse uses the same colours, so meaning is consistent from block to window.
- **Shape:** moderate corner radius (about 6–8 px), 1 px low-contrast borders, soft shadows
  only on floating surfaces.
- **Density:** compact by default (developer tool), with a comfortable option.
- **Motion:** quick and functional (about 100–200 ms ease-out). The edge pulse is a soft glow,
  not a flash. Everything respects reduce-motion.
- **Icons:** one open-source icon set with a GPL-compatible licence (e.g. Fluent UI System Icons, MIT).
- **Voice:** plain, short, specific. Messages say what happened and what to do next. No blame,
  no jokes in errors.

## Open questions

- **DL-01 References:** which apps feel closest to what you want?
- **DL-02 Accent:** a signature colour (blue, violet, teal, ...), or follow the Windows accent colour?
- **DL-03 Light theme:** dark only, or also light?
- **DL-04 Shape:** sharp, subtle, or rounded?
- **DL-05 Density:** compact or comfortable by default?
- **DL-06 Glass amount:** subtle frosting, or strong translucent glass?
- **DL-07 Motion personality:** minimal, or a bit expressive (e.g. the edge pulse breathing)?
- **DL-08 Icons:** Fluent (Windows-native look), Lucide, Phosphor, or other?
