// What is typed of a session before it is saved: "new", or the id of the session it corrects. It is no change of the
// athlete's data, and stays on this phone: neither `changed_at` nor a mark when it goes.
export const sessionDrafts: readonly string[] = [
  `create table session_drafts (
  id text not null primary key,
  content text not null check (json_valid(content))
) strict`,
];
