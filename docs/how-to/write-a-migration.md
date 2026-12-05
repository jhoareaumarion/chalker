# Write a migration

Chalker's schema changes ship as EF Core migrations. The `migrate` init container applies them before the new pod starts, and the new pod is not ready until no migration is pending ([ADR 0003](../explanation/adr/0003-postgresql-ef-core-and-migrations.md)). During a rollout, and after a failed migration, the previous release keeps serving on the new schema. So every migration must leave the previous release working.

## 1. Change the model, then add the migration

```sh
dotnet ef migrations add <Name> --project src/Chalker.Web --output-dir Data/Migrations
```

Read the generated `Up` method before committing. Update `docs/reference/data-model.md` in the same commit.

## 2. Keep it safe for the previous release

Safe in one release:

- add a table;
- add a nullable column, or a column with a default;
- add an index;
- widen a column (longer text, larger number).

Not safe in one release: drop or rename a column or table, make a column `NOT NULL` without a default, narrow a type. Split these into two releases:

1. **Expand**: the first release adds the new shape (for a rename, the new column), writes to it and stops reading the old one. Copy existing data in the migration with `migrationBuilder.Sql(...)`.
2. **Contract**: a later release, once the first is deployed everywhere, drops the old column or table.

EF Core generates a rename as `RenameColumn`. Replace it with the two steps above.

## 3. Check it

`dotnet test` applies every migration to an empty database. CI also runs `migrate` from the image against PostgreSQL before publishing it. A migration that fails stops the deployment at the init container; the previous pods keep serving. Fix it with a new migration, never by editing one that has been deployed.
