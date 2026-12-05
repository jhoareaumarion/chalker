# Display font: Barlow Condensed Bold (Latin subset)

| | |
| --- | --- |
| File | `barlow-condensed-700-latin.woff2` (22,444 bytes) |
| Family, style | Barlow Condensed, Bold (weight 700), by Jeremy Tribby and the Barlow Project Authors |
| Licence | SIL Open Font License 1.1, full text in `OFL.txt` (copied from the font's repository). No Reserved Font Name is declared. |
| Project | https://github.com/jpt/barlow |
| Obtained from | Google Fonts, which distributes the family: `https://fonts.gstatic.com/s/barlowcondensed/v13/HTxwL3I-JCGChYJ8VI-L6OO_au7B46r2z3bWuQ.woff2` (the "latin" subset of weight 700), fetched on 2026-12-04 |
| SHA-256 | `3787a5a419171630e6890cfa47c4da067474d005cd0ff8dc11ec090fdc3ee2b8` |
| Covers | U+0000-00FF, U+0131, U+0152-0153 (Œ, œ), U+02BB-02BC, U+02C6, U+02DA, U+02DC, U+0304, U+0308, U+0329, U+2000-206F (spaces, dashes, quotes, ellipsis), U+20AC, U+2122, U+2191, U+2193, U+2212, U+2215, U+FEFF, U+FFFD. Enough for French. |

The font is used for headings, buttons, tags, tab labels, scores and loads. Body text and form fields stay on the system font. Only one weight is shipped; the stylesheet never asks the display face for another one.

## What was verified, and what was not

Verified on the downloaded file: WOFF2 signature, TrueType flavour, declared length equal to the file size, 17 tables including `GSUB`, `GPOS`, `glyf` and `cmap`, 272 glyphs.

Verified on the unsubsetted `BarlowCondensed-Bold.ttf` of the project repository (commit `dc2940e2e04ef4ec96c07e23e0f02aefbddd343b`, version 1.422, git blob `041f0df7ae88a2d536f3ae18e0dfc2bda9bdba24`): the licence fields, the presence of every accented letter and punctuation mark French needs, and the `tnum` (tabular figures) feature. The default digits are proportional (the "1" is narrower), so the stylesheet asks for `font-variant-numeric: tabular-nums` wherever numbers are compared.

Not verified: that the subset file kept the `tnum` feature. The WOFF2 payload could not be decompressed on the authoring machine. It keeps a `GSUB` table and more glyphs than characters, which is consistent with the feature being present, but check it in a browser (digits of equal width in the PR board) or with `fonttools ttx`.

## Rebuilding the subset from the project's source

If the file has to be reproduced or the feature turns out to be missing, build it from the pinned TTF with fonttools:

```
pyftsubset BarlowCondensed-Bold.ttf \
  --unicodes="U+0000-00FF,U+0131,U+0152-0153,U+02BB-02BC,U+02C6,U+02DA,U+02DC,U+2000-206F,U+20AC,U+2122,U+2191,U+2193,U+2212,U+2215,U+FEFF,U+FFFD" \
  --layout-features="kern,liga,locl,ccmp,mark,mkmk,tnum,pnum" \
  --flavor=woff2 --output-file=barlow-condensed-700-latin.woff2
```
