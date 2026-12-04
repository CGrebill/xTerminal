# Proposal: aliases (superseded)

> **Superseded by `proposals/vocabulary.md` (D-072).** Aliases are no longer a separate system.
> Every alias is now an entry in the **other spellings** column of the Vocabulary table, next to
> each command's default word and the user's own word. Teaching packs, pack switches, the `→`
> arrow and "until learned" are kept (D-049, D-064).

What moved where:

| Was here | Now |
| --- | --- |
| What an alias is, arguments, leftover tokens, no chains | `vocabulary.md` §3 |
| Packs and precedence | `vocabulary.md` §3 (Packs) and §4 |
| The arrow | `vocabulary.md` §3 (The arrow) |
| Teaching rows and coverage (AQ-80, accepted under D-069) | `vocabulary.md` §3 (Teaching rows) |
| Creating and managing aliases (Settings → Aliases, `data/aliases.json`) | Settings → Vocabulary and `data\vocabulary.json` (`vocabulary.md` §5, §11) |
| Rules: no safety bypass, shadowing, the AI | `vocabulary.md` §3, §8 and §9. Shadowing is dropped: a user spelling can never equal a command word. |

The user-facing word stays **alias**: `Create alias gs Status`, `Delete alias gs`,
`Show aliases`, and `git status → Status` in the block header.
