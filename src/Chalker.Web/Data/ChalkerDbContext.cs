using System.Text;
using Chalker.Domain;
using Chalker.Web.Security;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Chalker.Web.Data;

/// <summary>
/// What the site was receiving for an athlete has no place any more: they reset their account, or the site deleted their
/// logbook (#1141). The work stops for them alone, and nothing is wrong.
/// </summary>
internal sealed class LogbookGoneException() : Exception("The site has no logbook for this athlete any more.");

/// <summary>
/// The one DbContext. Athlete-owned entities carry the <c>Ownership</c> query filter, and a save sets their
/// athlete on insert and refuses a change to another athlete's row (ADR 0005). Without a current athlete
/// (<c>migrate</c>, a user outside the group) the filter matches nothing and owned rows cannot be saved.
/// </summary>
internal sealed class ChalkerDbContext(DbContextOptions<ChalkerDbContext> options, CurrentAthlete? currentAthlete = null, SiteRules? rules = null)
    : DbContext(options), IDataProtectionKeyContext
{
    public const string OwnershipFilter = "Ownership";

    public DbSet<Athlete> Athletes => Set<Athlete>();

    public DbSet<Movement> Movements => Set<Movement>();

    public DbSet<RepMaxRecord> RepMaxRecords => Set<RepMaxRecord>();

    public DbSet<PrAttemptDismissal> PrAttemptDismissals => Set<PrAttemptDismissal>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<SessionPart> SessionParts => Set<SessionPart>();

    public DbSet<StrengthSet> StrengthSets => Set<StrengthSet>();

    public DbSet<PartMovement> PartMovements => Set<PartMovement>();

    public DbSet<PlannedSet> PlannedSets => Set<PlannedSet>();

    public DbSet<LineQuantity> LineQuantities => Set<LineQuantity>();

    public DbSet<SkillAchievement> SkillAchievements => Set<SkillAchievement>();

    public DbSet<BodyWeight> BodyWeights => Set<BodyWeight>();

    public DbSet<WearableRecord> WearableRecords => Set<WearableRecord>();

    public DbSet<Workout> Workouts => Set<Workout>();

    public DbSet<Night> Nights => Set<Night>();

    public DbSet<AppliedOperation> AppliedOperations => Set<AppliedOperation>();

    public DbSet<DeviceSubscription> PushSubscriptions => Set<DeviceSubscription>();

    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Athlete>(athlete =>
        {
            athlete.ToTable(t =>
            {
                t.HasCheckConstraint("ck_athletes_sex", "sex in ('women', 'men')");
                t.HasCheckConstraint("ck_athletes_weekly_target", "weekly_target between 1 and 7");
                t.HasCheckConstraint("ck_athletes_polar_sensor", $"polar_sensor in ('{Workout.Chest}', '{Workout.Wrist}')");
                t.HasCheckConstraint("ck_athletes_garmin_sensor", $"garmin_sensor in ('{Workout.Chest}', '{Workout.Wrist}')");
                t.HasCheckConstraint("ck_athletes_height", $"height_cm between {Athlete.MinHeightCm} and {Athlete.MaxHeightCm}");
                t.HasCheckConstraint("ck_athletes_default_box", "default_box_cm in (50, 60, 75)");
                t.HasCheckConstraint("ck_athletes_default_dumbbell", "default_dumbbell_kg in (10, 12.5, 15, 17.5, 20, 22.5)");
                t.HasCheckConstraint("ck_athletes_default_kettlebell", "default_kettlebell_kg in (4, 8, 12, 16, 20, 24, 32)");
                t.HasCheckConstraint("ck_athletes_switch", "switched_at is not null or (switch_backup_id is null and deletion_from is null and site_deleted_at is null)");
            });
            athlete.Property(a => a.TimeZone).HasMaxLength(Athlete.TimeZoneMaxLength);
            athlete.Property(a => a.DefaultBoxCm).HasPrecision(5, 2).HasDefaultValue(Standards.DefaultBoxCm);
            athlete.Property(a => a.DefaultDumbbellKg).HasPrecision(5, 2).HasDefaultValue(Standards.DefaultDumbbellKg);
            athlete.Property(a => a.DefaultKettlebellKg).HasPrecision(5, 2).HasDefaultValue(Standards.DefaultKettlebellKg);
            athlete.Property(a => a.CountdownSeconds).HasDefaultValue(Athlete.Countdowns[0]);
            athlete.Property(a => a.BarKg).HasDefaultValue(Athlete.Bars[0]);
            athlete.Property(a => a.Sex).HasColumnName("sex")
                .HasConversion(s => s == null ? null : SexKey.Of(s.Value), k => k == null ? null : (Sex?)(k == "men" ? Sex.Men : Sex.Women));
            athlete.Property(a => a.WeeklyTarget).HasColumnName("weekly_target");
            athlete.Property(a => a.PolarSensor).HasMaxLength(5);
            athlete.Property(a => a.GarminSensor).HasMaxLength(5);
            athlete.Property(a => a.PartRestSeconds).HasDefaultValue(Athlete.PartRests[1]);
            // On for every athlete already there (#890); a new one is inserted with its value, false included.
            athlete.Property(a => a.ShowsWeightWithPrs).HasDefaultValue(true).ValueGeneratedNever();
            athlete.ToTable("athletes");
            athlete.Property(a => a.Id).ValueGeneratedNever();
            athlete.Property(a => a.DisplayName).HasMaxLength(Athlete.DisplayNameMaxLength);
            athlete.HasIndex(a => new { a.Issuer, a.Subject }).IsUnique();
            athlete.HasIndex(a => a.WearablesUserId).IsUnique();
            // Written by the previous release too, during a rollout or after a rollback: it does not know them (#1139).
            athlete.Property(a => a.SiteRevision).HasDefaultValue(0L);
            athlete.Property(a => a.AppLaterCount).HasDefaultValue((short)0);
        });

        modelBuilder.Entity<Movement>(movement =>
        {
            movement.ToTable("movements");
            movement.Property(m => m.Id).ValueGeneratedNever();
            movement.Property(m => m.Name).HasMaxLength(Movement.NameMaxLength);
            movement.Property(m => m.NameKey).HasMaxLength(Movement.NameMaxLength);
            movement.HasIndex(m => m.NameKey).IsUnique();
            movement.HasOne<Athlete>().WithMany().HasForeignKey(m => m.CreatedByAthleteId).OnDelete(DeleteBehavior.Restrict);
            movement.ToTable(t => t.HasCheckConstraint("ck_movements_name_length", "char_length(btrim(name)) between 2 and 60"));
        });

        modelBuilder.Entity<RepMaxRecord>(record =>
        {
            record.ToTable("rep_max_records", t =>
            {
                t.HasCheckConstraint("ck_rep_max_records_reps", "reps between 1 and 20");
                t.HasCheckConstraint("ck_rep_max_records_load", "load_kg > 0 and load_kg <= 500");
            });
            record.Property(r => r.Id).ValueGeneratedNever();
            record.Property(r => r.LoadKg).HasPrecision(5, 2);
            record.Property(r => r.Note).HasMaxLength(RepMaxRecord.NoteMaxLength);
            record.HasOne<Athlete>().WithMany().HasForeignKey(r => r.AthleteId).OnDelete(DeleteBehavior.Restrict);
            record.HasOne<Movement>().WithMany().HasForeignKey(r => r.MovementId).OnDelete(DeleteBehavior.Restrict);
            record.HasOne<Session>().WithMany().HasForeignKey(r => r.SessionId).OnDelete(DeleteBehavior.Cascade);
            record.HasIndex(r => r.SessionId);
            record.HasIndex(r => new { r.AthleteId, r.MovementId, r.Reps, r.PerformedOn, r.CreatedAt });
            record.HasQueryFilter(OwnershipFilter, r => r.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<PrAttemptDismissal>(dismissal =>
        {
            dismissal.ToTable("pr_attempt_dismissals", t => t.HasCheckConstraint("ck_pr_attempt_dismissals_reps", "reps in (1, 3, 5)"));
            dismissal.Property(d => d.Id).ValueGeneratedNever();
            dismissal.Property(d => d.EstimateKg).HasPrecision(5, 2);
            dismissal.HasOne<Athlete>().WithMany().HasForeignKey(d => d.AthleteId).OnDelete(DeleteBehavior.Restrict);
            dismissal.HasOne<Movement>().WithMany().HasForeignKey(d => d.MovementId).OnDelete(DeleteBehavior.Restrict);
            dismissal.HasIndex(d => new { d.AthleteId, d.MovementId, d.Reps }).IsUnique();
            dismissal.HasQueryFilter(OwnershipFilter, d => d.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<Session>(session =>
        {
            session.ToTable("sessions", t =>
            {
                t.HasCheckConstraint("ck_sessions_rpe", "rpe is null or (rpe between 1 and 10 and not is_planned)");
                t.HasCheckConstraint("ck_sessions_duration", "(duration_seconds is null and duration_source is null) or (duration_seconds between 1 and 86400 and duration_source in ('run', 'typed') and not is_planned)");
            });
            session.Property(s => s.DurationSource).HasConversion(d => d == null ? null : d == DurationSource.Run ? "run" : "typed", t => t == null ? null : t == "run" ? DurationSource.Run : DurationSource.Typed).HasMaxLength(5);
            session.Property(s => s.Id).ValueGeneratedNever();
            session.Property(s => s.Notes).HasMaxLength(Session.NotesMaxLength);
            session.Property(s => s.IsPlanned).HasDefaultValue(false);
            session.Property(s => s.AreaKey).HasMaxLength(Session.AreaKeyMaxLength);
            session.Property(s => s.PerformedAt).HasDefaultValue(TimeOnly.MinValue).ValueGeneratedNever();
            session.HasOne<Athlete>().WithMany().HasForeignKey(s => s.AthleteId).OnDelete(DeleteBehavior.Restrict);
            session.HasMany(s => s.Parts).WithOne().HasForeignKey(p => p.SessionId).OnDelete(DeleteBehavior.Cascade);
            session.HasMany(s => s.PlannedSets).WithOne().HasForeignKey(p => p.SessionId).OnDelete(DeleteBehavior.Cascade);
            session.HasIndex(s => new { s.AthleteId, s.PerformedOn, s.PerformedAt, s.CreatedAt }).IsDescending(false, true, true, true);
            session.HasQueryFilter(OwnershipFilter, s => s.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<SessionPart>(part =>
        {
            part.ToTable("session_parts", t =>
            {
                t.HasCheckConstraint("ck_session_parts_position", "position between 0 and 9");
                t.HasCheckConstraint("ck_session_parts_warmup", "type not in ('free_form', 'rest') or not is_warmup");
                t.HasCheckConstraint("ck_session_parts_times", "times between 1 and 10 and (type not in ('free_form', 'rest') or times = 1)");
                t.HasCheckConstraint("ck_session_parts_type", "type in ('free_form', 'amrap', 'for_time', 'emom', 'strength', 'accessory', 'rest')");
                t.HasCheckConstraint("ck_session_parts_description", "(type not in ('strength', 'rest') or description is null) and (type <> 'free_form' or description is not null) and (description is null or char_length(description) between 1 and 2000)");
                t.HasCheckConstraint("ck_session_parts_source", "(source_kind = 'manual' and source_text is null) or (source_kind in ('text', 'image') and source_text is not null)");
                // ADR 0049: the shape of a score, not its presence. A plan's AMRAP and For Time have none yet; that a done
                // session has one is a rule of the form, since it depends on the clock. Each branch says "is not null" of
                // what it compares, since a comparison with null is unknown, which a check lets through.
                t.HasCheckConstraint(
                    "ck_session_parts_amrap",
                    "(type = 'amrap') = (duration_seconds is not null)"
                    + " and (type = 'amrap' or (rounds is null and extra_reps is null))"
                    + " and (type <> 'amrap' or (duration_seconds between 1 and 7200"
                    + " and ((rounds is null and extra_reps is null and last_round_reps is null)"
                    + " or (rounds is not null and extra_reps is not null and rounds >= 0 and extra_reps >= 0 and rounds + extra_reps > 0))))");
                t.HasCheckConstraint(
                    "ck_session_parts_for_time",
                    "(type = 'for_time' or (outcome is null and time_cap_seconds is null and time_seconds is null and reps_at_cap is null and reps_missing is null))"
                    + " and (type <> 'for_time' or ((time_cap_seconds is null or time_cap_seconds between 1 and 7200)"
                    + " and ((outcome is null and time_seconds is null and reps_at_cap is null and reps_missing is null)"
                    + " or (outcome is not null and outcome = 'finished' and time_seconds is not null and time_seconds between 1 and 35999 and reps_at_cap is null and reps_missing is null and (time_cap_seconds is null or time_seconds <= time_cap_seconds))"
                    + " or (outcome is not null and outcome = 'capped' and time_cap_seconds is not null and time_seconds is null and num_nonnulls(reps_missing, reps_at_cap) = 1 and (reps_missing is null or reps_missing >= 1) and (reps_at_cap is null or reps_at_cap >= 0)))))");
                t.HasCheckConstraint(
                    "ck_session_parts_emom",
                    "(type = 'emom') = (interval_seconds is not null and interval_count is not null)"
                    + " and (type <> 'emom' or (interval_seconds between 10 and 600 and interval_count between 1 and 120))");
                // #490: the total of reps of an EMOM in max reps, optional whatever the result.
                t.HasCheckConstraint("ck_session_parts_emom_total", "total_reps is null or (type = 'emom' and total_reps between 1 and 99999)");
                // #521: what was done of each line in an AMRAP's last round, one entry per line; a tile is at most its line's
                // count, which the form checks: metres and seconds count too, so an entry can pass 999.
                t.HasCheckConstraint("ck_session_parts_last_round", "last_round_reps is null or (type = 'amrap' and cardinality(last_round_reps) between 1 and 15 and 0 <= all(last_round_reps) and 99999 >= all(last_round_reps))");
                // ADR 0053: the rounds of the blocks of a part done once.
                t.HasCheckConstraint(
                    "ck_session_parts_block_rounds",
                    "block_rounds is null or (cardinality(block_rounds) between 1 and 15 and 1 <= all (block_rounds) and 99 >= all (block_rounds) and times = 1)");
                // ADR 0053: a rest between two parts, in the bounds of a rest line.
                t.HasCheckConstraint("ck_session_parts_rest", "(type = 'rest') = (rest_seconds is not null) and (rest_seconds is null or rest_seconds between 5 and 1800)");
                // ADR 0047: an attempt of a benchmark version is an AMRAP, For Time or EMOM part with both columns set.
                t.HasCheckConstraint(
                    "ck_session_parts_benchmark",
                    "(benchmark_key is null) = (benchmark_version is null)"
                    + " and (benchmark_key is null or (type in ('amrap', 'for_time', 'emom') and benchmark_version in ('rx', 'scaled', 'beginner')))");
                t.HasCheckConstraint(
                    "ck_session_parts_strength",
                    "(type = 'strength') = (cap_seconds is not null) and (cap_seconds is null or cap_seconds between 1 and 7200) and (type = 'strength' or note is null) and (note is null or char_length(note) <= 300)");
            });
            part.HasDiscriminator<string>("Type").HasValue<FreeFormPart>("free_form").HasValue<AmrapPart>("amrap").HasValue<ForTimePart>("for_time").HasValue<EmomPart>("emom").HasValue<StrengthPart>("strength").HasValue<AccessoryPart>("accessory").HasValue<RestPart>("rest");
            part.Property<string>("Type").HasColumnType("text");
            part.Property(p => p.Id).ValueGeneratedNever();
            part.Property(p => p.Description).HasMaxLength(SessionPart.DescriptionMaxLength);
            part.Property(p => p.SourceKind).HasConversion(k => SourceText(k), s => ParseSource(s));
            part.Property(p => p.SourceText).HasMaxLength(SessionPart.DescriptionMaxLength);
            part.HasOne<Athlete>().WithMany().HasForeignKey(p => p.AthleteId).OnDelete(DeleteBehavior.Restrict);
            part.HasIndex(p => new { p.SessionId, p.Position }).IsUnique();
            part.Property(p => p.Times).HasDefaultValue((short)1);
            part.Property(p => p.IsWarmup).HasDefaultValue(false);
            part.Property(p => p.BlockRounds).HasColumnType("smallint[]");
            part.Property(p => p.BenchmarkKey).HasColumnType("text");
            part.Property(p => p.BenchmarkVersion).HasColumnType("text")
                .HasConversion(new ValueConverter<BenchmarkLevel, string>(v => BenchmarkCatalogue.Code(v), s => BenchmarkCatalogue.LevelFromCode(s)!.Value));
            part.HasIndex(p => new { p.AthleteId, p.BenchmarkKey });
            modelBuilder.Entity<StrengthPart>(strength =>
            {
                strength.Property(p => p.Note).HasMaxLength(StrengthPart.NoteMaxLength);
                strength.Property(p => p.FirstPrSearch).HasDefaultValue(false);
                strength.HasMany(p => p.Sets).WithOne().HasForeignKey(s => s.PartId).OnDelete(DeleteBehavior.Cascade);
            });
            // Null, for a part of a plan (ADR 0049), is stored as null without the conversion.
            modelBuilder.Entity<ForTimePart>().Property(p => p.Outcome).HasColumnType("text")
                .HasConversion(new ValueConverter<ForTimeOutcome, string>(o => o == ForTimeOutcome.Finished ? "finished" : "capped", s => s == "finished" ? ForTimeOutcome.Finished : ForTimeOutcome.Capped));
            part.HasQueryFilter(OwnershipFilter, p => p.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<SessionPart>()
            .HasMany(p => p.Movements).WithOne().HasForeignKey(m => m.PartId).OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PartMovement>(listed =>
        {
            listed.ToTable("part_movements", t =>
            {
                t.HasCheckConstraint("ck_part_movements_position", "position between 0 and 14");
                t.HasCheckConstraint("ck_part_movements_set_position", "set_position between 0 and 19");
                t.HasCheckConstraint("ck_part_movements_reps", "reps is null or reps between 1 and 999");
                t.HasCheckConstraint("ck_part_movements_interval", "interval_seconds is null or interval_seconds between 10 and 600");
                t.HasCheckConstraint("ck_part_movements_block", "block between 0 and 14");
                t.HasCheckConstraint("ck_part_movements_rest", "rest_seconds is null or (rest_seconds between 5 and 1800 and reps is null)");
            });
            listed.Property(m => m.Id).ValueGeneratedNever();
            listed.HasOne<Athlete>().WithMany().HasForeignKey(m => m.AthleteId).OnDelete(DeleteBehavior.Restrict);
            listed.HasOne(m => m.Movement).WithMany().HasForeignKey(m => m.MovementId).OnDelete(DeleteBehavior.Restrict);
            listed.HasIndex(m => new { m.PartId, m.Position, m.SetPosition }).IsUnique();
            listed.Property(m => m.SetPosition).HasDefaultValue((short)0);
            listed.Property(m => m.IsWarmup).HasDefaultValue(false);
            listed.Property(m => m.PrDeclined).HasDefaultValue(false);
            listed.Property(m => m.IsBuyIn).HasDefaultValue(false);
            listed.Property(m => m.Block).HasDefaultValue((short)0);
            listed.HasIndex(m => m.MovementId);
            listed.HasMany(m => m.Quantities).WithOne().HasForeignKey(q => q.LineId).OnDelete(DeleteBehavior.Cascade);
            listed.HasQueryFilter(OwnershipFilter, m => m.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<LineQuantity>(quantity =>
        {
            quantity.ToTable("part_movement_quantities", t =>
            {
                t.HasCheckConstraint("ck_part_movement_quantities_unit", "unit in ('kg', 'cal', 'cal/h', 'm', 'cm', 's', 'min')");
                t.HasCheckConstraint("ck_part_movement_quantities_value", "value > 0 and (unit <> 'kg' or value <= 500) and (unit <> 'cm' or value <= 200)");
                t.HasCheckConstraint("ck_part_movement_quantities_pair", "unit = 'kg' or not pair");
            });
            quantity.Property(q => q.Id).ValueGeneratedNever();
            quantity.Property(q => q.LineId).HasColumnName("part_movement_id");
            quantity.Property(q => q.Unit).HasColumnType("text").HasConversion(u => Quantity.Code(u), s => Quantity.FromCode(s)!.Value);
            quantity.Property(q => q.Value).HasPrecision(7, 2);
            quantity.HasOne<Athlete>().WithMany().HasForeignKey(q => q.AthleteId).OnDelete(DeleteBehavior.Restrict);
            quantity.HasIndex(q => new { q.LineId, q.Unit }).IsUnique();
            quantity.HasQueryFilter(OwnershipFilter, q => q.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<StrengthSet>(set =>
        {
            set.ToTable("strength_sets", t =>
            {
                t.HasCheckConstraint("ck_strength_sets_position", "position between 0 and 19");
                t.HasCheckConstraint("ck_strength_sets_reps", "reps between 1 and 100");
                t.HasCheckConstraint("ck_strength_sets_load", "load_kg >= 0 and load_kg <= 500");
                t.HasCheckConstraint("ck_strength_sets_reps_in_reserve", "reps_in_reserve is null or reps_in_reserve between 0 and 5");
                t.HasCheckConstraint("ck_strength_sets_prescribed_percent", "prescribed_percent is null or prescribed_percent between 1 and 150");
            });
            set.Property(s => s.Id).ValueGeneratedNever();
            set.Property(s => s.LoadKg).HasPrecision(5, 2);
            set.Property(s => s.IsWarmup).HasDefaultValue(false);
            set.Property(s => s.PrDeclined).HasDefaultValue(false);
            set.Property(s => s.Failed).HasDefaultValue(false);
            set.HasOne<Athlete>().WithMany().HasForeignKey(s => s.AthleteId).OnDelete(DeleteBehavior.Restrict);
            set.HasIndex(s => new { s.PartId, s.Position }).IsUnique();
            set.HasOne(s => s.Lift).WithMany().HasForeignKey(s => s.MovementId).OnDelete(DeleteBehavior.Restrict);
            set.HasQueryFilter(OwnershipFilter, s => s.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<PlannedSet>(planned =>
        {
            planned.ToTable("planned_sets");
            planned.Property(p => p.Id).ValueGeneratedNever();
            planned.Property(p => p.LoadKg).HasPrecision(5, 2);
            planned.HasOne<Athlete>().WithMany().HasForeignKey(p => p.AthleteId).OnDelete(DeleteBehavior.Restrict);
            planned.HasOne<Movement>().WithMany().HasForeignKey(p => p.MovementId).OnDelete(DeleteBehavior.Restrict);
            planned.HasIndex(p => new { p.SessionId, p.Position }).IsUnique();
            planned.HasIndex(p => new { p.AthleteId, p.MovementId });
            planned.HasQueryFilter(OwnershipFilter, p => p.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<SkillAchievement>(achievement =>
        {
            achievement.ToTable("skill_achievements", t => t.HasCheckConstraint("ck_skill_achievements_level", "level >= 1"));
            achievement.Property(a => a.Id).ValueGeneratedNever();
            achievement.Property(a => a.SkillKey).HasMaxLength(SkillAchievement.KeyMaxLength);
            achievement.Property(a => a.Note).HasMaxLength(SkillAchievement.NoteMaxLength);
            achievement.HasOne<Athlete>().WithMany().HasForeignKey(a => a.AthleteId).OnDelete(DeleteBehavior.Restrict);
            achievement.HasIndex(a => new { a.AthleteId, a.SkillKey }).IsUnique();
            achievement.HasQueryFilter(OwnershipFilter, a => a.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<BodyWeight>(weight =>
        {
            weight.ToTable("body_weights", t =>
            {
                t.HasCheckConstraint("ck_body_weights_weight", $"weight_kg between {BodyWeightInput.MinKg} and {BodyWeightInput.MaxKg}");
                t.HasCheckConstraint("ck_body_weights_fat_mass", $"fat_mass_kg between 0 and {BodyWeightInput.MaxKg}");
                t.HasCheckConstraint("ck_body_weights_muscle_mass", $"muscle_mass_kg between 0 and {BodyWeightInput.MaxKg}");
                t.HasCheckConstraint("ck_body_weights_source", $"source in ('{BodyWeight.Withings}')");
                // A typed weight always has a weight, and nothing received (ADR 0058).
                t.HasCheckConstraint("ck_body_weights_typed", "source is not null or (weight_kg is not null and source_at is null and fat_mass_kg is null and muscle_mass_kg is null)");
                t.HasCheckConstraint("ck_body_weights_received", "source is null or source_at is not null");
                // A received weigh-in deleted in Chalker keeps no value.
                t.HasCheckConstraint("ck_body_weights_deleted", "weight_kg is not null or (fat_mass_kg is null and muscle_mass_kg is null)");
            });
            weight.Property(w => w.Id).ValueGeneratedNever();
            weight.Property(w => w.WeightKg).HasPrecision(5, 2);
            weight.Property(w => w.FatMassKg).HasPrecision(5, 2);
            weight.Property(w => w.MuscleMassKg).HasPrecision(5, 2);
            weight.Property(w => w.Source).HasMaxLength(16);
            weight.HasOne<Athlete>().WithMany().HasForeignKey(w => w.AthleteId).OnDelete(DeleteBehavior.Restrict);
            // One typed weight a day; received weigh-ins are not counted (ADR 0058).
            weight.HasIndex(w => new { w.AthleteId, w.MeasuredOn }).IsUnique().HasFilter("source is null");
            // A weigh-in is received once: two pods reading at once add it once.
            weight.HasIndex(w => new { w.AthleteId, w.Source, w.SourceAt }).IsUnique();
            weight.HasQueryFilter(OwnershipFilter, w => w.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<WearableRecord>(record =>
        {
            record.ToTable("wearable_records", t =>
            {
                t.HasCheckConstraint("ck_wearable_records_provider", $"provider in ('{WearableRecord.Polar}', '{WearableRecord.Garmin}')");
                t.HasCheckConstraint("ck_wearable_records_kind", $"kind in ('{WearableRecord.Workout}', '{WearableRecord.Night}')");
            });
            record.Property(r => r.Id).ValueGeneratedNever();
            record.Property(r => r.Provider).HasMaxLength(16);
            record.Property(r => r.Kind).HasMaxLength(16);
            record.Property(r => r.SourceId).HasMaxLength(WearableRecord.SourceIdMaxLength);
            record.Property(r => r.Data).HasColumnType("jsonb");
            record.HasOne<Athlete>().WithMany().HasForeignKey(r => r.AthleteId).OnDelete(DeleteBehavior.Restrict);
            // Received once: two pods reading at once add it once (#877).
            record.HasIndex(r => new { r.AthleteId, r.Provider, r.Kind, r.SourceId }).IsUnique();
            record.HasQueryFilter(OwnershipFilter, r => r.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<Workout>(workout =>
        {
            workout.ToTable("workouts", t =>
            {
                t.HasCheckConstraint("ck_workouts_provider", $"provider in ('{WearableRecord.Polar}', '{WearableRecord.Garmin}')");
                t.HasCheckConstraint("ck_workouts_times", "duration_seconds >= 0 and ends_at >= starts_at");
                t.HasCheckConstraint("ck_workouts_heart_rate_source", $"heart_rate_source in ('{Workout.Chest}', '{Workout.Wrist}')");
                // The zones come whole, or not at all (ADR 0061).
                t.HasCheckConstraint("ck_workouts_zones", $"(zone_seconds is null and zone_lower_limits is null and zone_upper_limits is null) or (cardinality(zone_seconds) = {Workout.Zones} and cardinality(zone_lower_limits) = {Workout.Zones} and cardinality(zone_upper_limits) = {Workout.Zones})");
            });
            workout.Property(w => w.Id).ValueGeneratedNever();
            workout.Property(w => w.Provider).HasMaxLength(16);
            workout.Property(w => w.SourceId).HasMaxLength(WearableRecord.SourceIdMaxLength);
            workout.Property(w => w.Sport).HasMaxLength(Workout.SportMaxLength);
            workout.Property(w => w.HeartRateSource).HasMaxLength(5);
            workout.Property(w => w.Device).HasMaxLength(Workout.DeviceMaxLength);
            workout.HasOne<Athlete>().WithMany().HasForeignKey(w => w.AthleteId).OnDelete(DeleteBehavior.Restrict);
            // Deleting a session takes away its link and its dismissed proposal, never the workout.
            workout.HasOne<Session>().WithMany().HasForeignKey(w => w.SessionId).OnDelete(DeleteBehavior.SetNull);
            workout.HasOne<Session>().WithMany().HasForeignKey(w => w.DismissedSessionId).OnDelete(DeleteBehavior.SetNull);
            // Drawn once: two pods drawing at once add it once.
            workout.HasIndex(w => new { w.AthleteId, w.Provider, w.SourceId }).IsUnique();
            // One workout per session.
            workout.HasIndex(w => w.SessionId).IsUnique();
            workout.HasIndex(w => w.DismissedSessionId);
            workout.HasIndex(w => new { w.AthleteId, w.StartsAt });
            workout.HasQueryFilter(OwnershipFilter, w => w.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<Night>(night =>
        {
            night.ToTable("nights", t =>
            {
                t.HasCheckConstraint("ck_nights_provider", $"provider in ('{WearableRecord.Polar}', '{WearableRecord.Garmin}')");
                t.HasCheckConstraint("ck_nights_times", "duration_seconds >= 0 and ends_at >= starts_at");
            });
            night.Property(n => n.Id).ValueGeneratedNever();
            night.Property(n => n.Provider).HasMaxLength(16);
            night.HasOne<Athlete>().WithMany().HasForeignKey(n => n.AthleteId).OnDelete(DeleteBehavior.Restrict);
            // One night per athlete, provider and day of waking up: two pods drawing at once add it once.
            night.HasIndex(n => new { n.AthleteId, n.Provider, n.WakeDate }).IsUnique();
            night.HasQueryFilter(OwnershipFilter, n => n.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<AppliedOperation>(operation =>
        {
            operation.ToTable("applied_operations");
            // One athlete's identifiers never collide with another's.
            operation.HasKey(o => new { o.AthleteId, o.Id });
            operation.Property(o => o.Id).ValueGeneratedNever();
            operation.HasOne<Athlete>().WithMany().HasForeignKey(o => o.AthleteId).OnDelete(DeleteBehavior.Restrict);
            operation.HasQueryFilter(OwnershipFilter, o => o.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<DeviceSubscription>(subscription =>
        {
            subscription.ToTable("push_subscriptions");
            subscription.Property(s => s.Id).ValueGeneratedNever();
            subscription.Property(s => s.Endpoint).HasMaxLength(DeviceSubscription.EndpointMaxLength);
            subscription.HasOne<Athlete>().WithMany().HasForeignKey(s => s.AthleteId).OnDelete(DeleteBehavior.Restrict);
            subscription.HasIndex(s => new { s.AthleteId, s.Endpoint }).IsUnique();
            subscription.HasQueryFilter(OwnershipFilter, s => s.AthleteId == CurrentAthleteId);
        });

        modelBuilder.Entity<AuthSession>(session =>
        {
            session.ToTable("auth_sessions");
            session.HasOne<Athlete>().WithMany().HasForeignKey(s => s.AthleteId).OnDelete(DeleteBehavior.Cascade);
            session.HasIndex(s => s.ExpiresAt);
        });

        modelBuilder.Entity<DataProtectionKey>().ToTable("data_protection_keys");

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(SnakeCase(property.Name));
            }
        }

        // The column keeps the name it had when skillsets were called families (#350): a rename takes two releases.
        modelBuilder.Entity<Athlete>().Property(a => a.SkillsetOrder).HasColumnName("family_order");
    }

    /// <summary>
    /// What a request saves without changing the athlete's logbook. Any other table counts, a new one included: its change
    /// makes an earlier copy of the logbook out of date (#1139).
    /// </summary>
    private static readonly HashSet<Type> OutsideTheLogbook = [typeof(AppliedOperation), typeof(DeviceSubscription), typeof(AuthSession), typeof(DataProtectionKey)];

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        CheckOwnership();
        if (AthleteChanging() is not { } athlete)
        {
            return OwnedRowsChange() && CurrentAthleteId is { } owner
                ? await SaveReceived(owner, acceptAllChangesOnSuccess, cancellationToken)
                : await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        // Counted first, and with the change or not at all. This holds the athlete's row until the commit: whoever reads the
        // count to act on it (the switch) takes that row too, so no change can come in between. The row is read once it is
        // held: a switch made since the request came in is seen, and this change goes back.
        await using var transaction = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(cancellationToken) : null;
        await Athletes.Where(a => a.Id == athlete).ExecuteUpdateAsync(set => set.SetProperty(a => a.SiteRevision, a => a.SiteRevision + 1), cancellationToken);
        await RefuseIfReadOnly(athlete, cancellationToken);
        var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return saved;
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        CheckOwnership();
        return AthleteChanging() is null && !OwnedRowsChange()
            ? base.SaveChanges(acceptAllChangesOnSuccess)
            : throw new InvalidOperationException("A change of an athlete is saved with SaveChangesAsync, which counts it.");
    }

    /// <summary>
    /// Saves what does not count as a change of the athlete: the nights, workouts and weigh-ins that the site receives, above
    /// all. Their row is held first here too, without counting, and nothing is written once the site has deleted their logbook
    /// (#1141): a work begun before would otherwise bring rows back, since the athlete's own row stays.
    /// </summary>
    private async Task<int> SaveReceived(Guid athlete, bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
    {
        await using var transaction = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(cancellationToken) : null;
        var held = await Athletes.Where(a => a.Id == athlete).ExecuteUpdateAsync(set => set.SetProperty(a => a.TimeZone, a => a.TimeZone), cancellationToken);
        var ofRequest = currentAthlete!.IsOfRequest;
        if (held == 0 && !ofRequest)
        {
            throw new LogbookGoneException();
        }

        if (await Athletes.AnyAsync(a => a.Id == athlete && a.SiteDeletedAt != null, cancellationToken))
        {
            throw ofRequest ? new SiteIsReadOnlyException() : new LogbookGoneException();
        }

        var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return saved;
    }

    private bool OwnedRowsChange() =>
        ChangeTracker.Entries().Any(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && IsOwned(e.Metadata));

    private static bool IsOwned(IReadOnlyEntityType entity) => entity.GetRootType().GetDeclaredQueryFilters().Any(f => f.Key == OwnershipFilter);

    /// <summary>
    /// Refuses a change of the athlete's when the site is read only for them (#1139). For what holds their row already, and
    /// goes round the save: the reset.
    /// </summary>
    public async Task RefuseIfReadOnly(Guid athlete, CancellationToken cancellationToken)
    {
        var held = await Athletes.AsNoTracking().SingleOrDefaultAsync(a => a.Id == athlete, cancellationToken);
        if (held is not null && !(rules ?? throw new InvalidOperationException("A change of an athlete needs the rules of the site.")).Allows(held, currentAthlete!.Change))
        {
            throw new SiteIsReadOnlyException();
        }
    }

    /// <summary>The athlete whose request is about to change their logbook. Null for the work of the site itself, which receives nights, workouts and weigh-ins.</summary>
    private Guid? AthleteChanging() =>
        currentAthlete is { IsOfRequest: true, Id: { } athlete }
            && ChangeTracker.Entries().Any(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && !OutsideTheLogbook.Contains(e.Metadata.GetRootType().ClrType))
            ? athlete
            : null;

    private Guid? CurrentAthleteId => currentAthlete?.Id;

    private static string SourceText(PartSource source) => source switch
    {
        PartSource.Manual => "manual",
        PartSource.Image => "image",
        _ => throw new ArgumentOutOfRangeException(nameof(source)),
    };

    private static PartSource ParseSource(string text) => text switch
    {
        "manual" => PartSource.Manual,
        "image" => PartSource.Image,
        _ => throw new ArgumentOutOfRangeException(nameof(text)),
    };

    private void CheckOwnership()
    {
        foreach (var entry in ChangeTracker.Entries().Where(e => IsOwned(e.Metadata)))
        {
            var athlete = entry.Property("AthleteId");
            if (entry.State == EntityState.Added)
            {
                athlete.CurrentValue = CurrentAthleteId ?? throw new InvalidOperationException("An athlete-owned row needs a signed-in athlete.");
            }
            else if (entry.State is EntityState.Modified or EntityState.Deleted
                && (!Equals(athlete.OriginalValue, CurrentAthleteId) || athlete.IsModified))
            {
                throw new InvalidOperationException("A row of another athlete cannot be changed.");
            }
        }
    }

    private static string SnakeCase(string name)
    {
        var builder = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
            {
                builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(name[i]));
        }

        return builder.ToString();
    }
}
