# Amend the board name filter

A photo of a board is read into movements whose names are written with words around them: `Max DOUBLE UNDERS`, `2DB/2KB LUNGES*`, `6 offset push-ups (gauche)` ([ADR 0041](../explanation/adr/0041-whiteboard-photo-reading.md), #489). The filter that reduces such a name to the movement alone grows with every board photographed. It is amended with data and test cases, not with code.

How a name is read, in order:

1. The instructions to the model ask for the movement alone in `name`, with `max`, `unit` and `side` apart (`PhotoReader.Instructions`). The model does not always follow them.
2. The server cleans the name with the rules of `seed/board-name-rules.json` (embedded, validated at load: an empty pattern, one that does not compile or one that matches the empty text stops the application from starting).
3. The cleaned name is matched to the catalogue by its own name, then by `seed/movement-aliases.json`, with or without a plural. A name still unknown is offered to the athlete as cleaned.

## Add a board

1. Open an issue from the `board-names` template: the date of the board, and for each name read the movement expected. Never attach the photo (it carries other people's names).
2. Add one row per name to `tests/Chalker.Web.Tests/BoardNames/board-names.json`:

   ```json
   { "board": "2026-12-15", "name": "Max DOUBLE UNDERS", "expected": "Double under" }
   ```

   `expected` is the catalogue name, or `"unknown"`. Optional fields: `context` (the text of the block, which settles an abbreviation with several meanings; the name alone by default), `cleaned` (the name expected after cleaning) and `options` (the movements offered when the name has several meanings).
3. Run `dotnet test --filter BoardName`. For each row that fails:
   - a word or a quantity left around the movement: add a pattern to `seed/board-name-rules.json`. `leadingPatterns` are removed at the start of the name, one after the other (`Max`, `Min 2)`); `removePatterns` are removed anywhere (`20 kg`, `2DB`, `12 cal`); `trailingParentheses` removes a part in parentheses at the end. Patterns are regular expressions, case insensitive.
   - a name the catalogue does not know under that spelling: add an alias to `seed/movement-aliases.json` (one movement, or several with the words of the block that point to each).
   - a movement missing from the catalogue: [add it to the seed](add-a-movement-to-the-seed.md).
4. Nothing else changes: when the rows pass, the pull request is done. Run the whole suite to check that an earlier row still passes.
