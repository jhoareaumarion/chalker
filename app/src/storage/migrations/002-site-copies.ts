/** The last copy of the history from the site (#1090): one row at most. It goes with the data that it brought. */
export const siteCopies: readonly string[] = [
  `create table site_copies (
  id text not null primary key,
  copied_at text not null check (copied_at is strftime('%Y-%m-%dT%H:%M:%fZ', copied_at)),
  figures text not null check (json_valid(figures)),
  differences text not null check (json_valid(differences))
) strict`,
];
