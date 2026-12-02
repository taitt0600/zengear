using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZenGear.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase1_Store_Audit_ActivityEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // EF Core cannot express PARTITION BY (DEC-134 (3)): the table, its indexes and the partition function are the
            // SQL of api/db/zengear_02_schema_phase1_store.sql. The function body is compared with api/db character for
            // character (tools/schema_snapshot.sql hashes it), so its line endings are LF whatever the checkout of this file.
            migrationBuilder.Sql(
                """
                CREATE TABLE activity_events (
                  id            uuid        NOT NULL DEFAULT uuidv7(),
                  occurred_at   timestamptz NOT NULL DEFAULT now(),
                  actor_user_id uuid,
                  action        varchar(64) NOT NULL,
                  area          varchar(32) NOT NULL,
                  target_type   varchar(32),
                  target_id     uuid,
                  request_id    uuid,
                  metadata      jsonb,
                  CONSTRAINT pk_activity_events PRIMARY KEY (id, occurred_at)
                ) PARTITION BY RANGE (occurred_at);
                CREATE INDEX ix_activity_events_actor_user_id_occurred_at ON activity_events (actor_user_id, occurred_at DESC, id);
                CREATE INDEX ix_activity_events_target_id_occurred_at ON activity_events (target_id, occurred_at DESC, id);
                """.ReplaceLineEndings("\n"));

            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION fn_activity_events_partitions() RETURNS void
                LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
                DECLARE
                  v_month date;
                  v_name  text;
                  v_role  text;
                  v_part  record;
                BEGIN
                  FOR v_offset IN 0..1 LOOP
                    v_month := (date_trunc('month', now() AT TIME ZONE 'UTC') + make_interval(months => v_offset))::date;
                    v_name := 'activity_events_' || to_char(v_month, 'YYYY_MM');
                    IF to_regclass(v_name) IS NULL THEN
                      -- The bounds are written as UTC text, so the caller's DateStyle and TimeZone cannot move them.
                      EXECUTE format('CREATE TABLE %I PARTITION OF activity_events FOR VALUES FROM (%L) TO (%L)', v_name,
                                     to_char(v_month, 'YYYY-MM-DD') || ' 00:00:00+00',
                                     to_char(v_month + interval '1 month', 'YYYY-MM-DD') || ' 00:00:00+00');
                      FOREACH v_role IN ARRAY ARRAY['zengear_app', 'zengear_jobs', 'zengear_readonly'] LOOP
                        IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = v_role) THEN
                          EXECUTE format('REVOKE ALL ON %I FROM %I', v_name, v_role);
                        END IF;
                      END LOOP;
                    END IF;
                  END LOOP;

                  -- A partition's month is read from its name, never from its bound as text, which follows the caller's DateStyle.
                  FOR v_part IN
                    SELECT c.relname
                    FROM pg_inherits i JOIN pg_class c ON c.oid = i.inhrelid
                    WHERE i.inhparent = 'activity_events'::regclass AND c.relname ~ '^activity_events_[0-9]{4}_[0-9]{2}$'
                  LOOP
                    IF to_date(right(v_part.relname, 7), 'YYYY_MM') + interval '1 month'
                       <= (now() AT TIME ZONE 'UTC') - interval '2 years' THEN
                      EXECUTE format('DROP TABLE %I', v_part.relname);
                    END IF;
                  END LOOP;
                END
                $$;
                """.ReplaceLineEndings("\n"));

            migrationBuilder.Sql("SELECT fn_activity_events_partitions();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION fn_activity_events_partitions();");

            migrationBuilder.DropTable(
                name: "activity_events");
        }
    }
}
