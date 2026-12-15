# Amend the board name filter

A photo of a board is read into movements whose names are written with words around them: `Max DOUBLE UNDERS`, `2DB/2KB LUNGES*`, `6 offset push-ups (gauche)` ([ADR 0041](../explanation/adr/0041-whiteboard-photo-reading.md), #489). The filter that reduces such a name to the movement alone grows with every board photographed. It is amended with data and test cases, not with code.

How a name is read, in order:

1. The instructions to the model ask for the movement alone in `name`, with `max`, `unit` and `side` apart (`PhotoReader.Instructions`). The model does not always follow them.
2. The server cleans the name with the rules of `seed/board-name-rules.json` (embedded, validated at load: an empty pattern, one that does not compile or one that matches the empty text stops the application from starting).
3. The cleaned name is matched to the catalogue by its own name, then by `seed/movement-aliases.json`, with or without a plural. A name still unknown is offered to the athlete as cleaned.

## Print the reading of a photo

`read-photo` is a mode of `Chalker.Web`, like `migrate`: it reads one photo with the code and the instructions of the application, cleans and matches each name as the application does (against the seeded catalogue, so no database), and prints the result. Run it on your workstation, not in the cluster: it needs a route to the reading service (the LiteLLM address, for example through `kubectl port-forward`) and its key.

1. Give it the service, with the variables of the application, or with user secrets (once, they stay out of the repository):

   ```sh
   export Chalker__PhotoReading__BaseUrl=http://localhost:4000
   export Chalker__PhotoReading__ApiKey=...      # never printed, never written to disk
   export Chalker__PhotoReading__Model=gemini-flash   # optional

   # or, once:
   dotnet user-secrets set Chalker:PhotoReading:BaseUrl http://localhost:4000 --project src/Chalker.Web
   dotnet user-secrets set Chalker:PhotoReading:ApiKey ... --project src/Chalker.Web
   ```

2. Run it with the photo (JPEG, PNG or WebP):

   ```sh
   dotnet run --project src/Chalker.Web -- read-photo board.jpg          # JSON: blocks, then for each movement read, cleaned, matched, options
   dotnet run --project src/Chalker.Web -- read-photo board.jpg --table  # the table of the board-names issue, one row per name
   ```

   `matched` is the catalogue movement, or `unknown`; `options` lists the movements offered when the name has several meanings. In the table, the right column is what the application would match: correct it by hand to the movement expected.

The photo is read from where it is and kept nowhere: the command writes nothing to disk, does not send the first name of anyone, and does not log the photo or the answer. The photo stays on your workstation and goes to the reading service only.

## Add a board

1. Print the reading of the photo (above) and open an issue from the `board-names` template: the date of the board, and the table of names with the movement expected for each. Never attach the photo (it carries other people's names).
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
