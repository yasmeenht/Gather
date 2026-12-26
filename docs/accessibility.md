# Accessibility

Goal: WCAG 2.2 level AA. Checked 26 December 2026 on every page for a visitor, a member, each partner type and an administrator, on a computer and a phone width.
The check was a script in a real browser and use by keyboard. **Nobody has tested Gather with a screen reader or with people who depend on one yet.**

| Topic | State |
|---|---|
| Keyboard | Everything that reacts to a click can be reached and used with Tab, Enter and Space, also photos and the empty photo wall. The focus is always visible |
| Skip link | The first Tab on every page offers "Skip to the content" |
| Dialogs | Every dialog has a name, the focus goes in, Tab stays inside, Escape closes it, the focus returns to the button |
| Headings | One main heading per page, no skipped level. Where the look needs a smaller tag, `aria-level` gives the real level |
| Contrast | Text reaches 4.5 : 1. Warning text uses `--coral-t`, the darker step of the coral |
| Size of targets | At least 24 px |
| Zoom | The main pages fit into 320 px, which is 400 % zoom on a normal screen |
| Movement | Animations stop when the computer asks for less movement |
| Messages | Notes that appear for a moment are announced |

Known exceptions: two rows of cards fade in, so their text is pale for a moment; the big "gather" word in the footer is decoration.

For new pages: one `<main id="app">`, one main heading, a label for every field, and `gatherDialog.hold` for a new dialog. `WebAppLocalDbTests` fails when a page loses its skip link,
its main area or its main heading.
