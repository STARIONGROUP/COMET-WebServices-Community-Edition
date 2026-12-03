-- populate all the "current thing tables" with data from the audit tables for a given partition and instant
-- the insert audit records logged by the replay are removed when the row still has an open insert audit record, so every thing keeps its original Actor
CREATE OR REPLACE FUNCTION "SiteDirectory".insert_data_from_audit(partition_name text, instant timestamp without time zone)
RETURNS void LANGUAGE plpgsql
AS $BODY$
DECLARE
  sql_column text;
  current_table text;
  current_audit_table text;
  audit_offset smallint;
  transaction_instant timestamp without time zone;
  audit_tables CURSOR FOR
    SELECT table_name
    FROM information_schema.tables
    WHERE table_schema = partition_name
    AND right(table_name, 6) = '_Audit';
BEGIN
    audit_offset = 5;
    transaction_instant = "SiteDirectory".get_transaction_time();

    SET CONSTRAINTS ALL DEFERRED;
    FOR audit_table_name IN audit_tables LOOP
        current_table = substr(audit_table_name.table_name, 0, length(audit_table_name.table_name) - audit_offset);
        current_audit_table = audit_table_name.table_name;
        sql_column = '';

        SELECT array_to_string(ARRAY(SELECT '"' || c.column_name || '"'
            FROM information_schema.columns As c
                WHERE table_name = current_audit_table
                AND table_schema = partition_name
                AND c.column_name NOT IN('ValidFrom', 'ValidTo', 'Action', 'Actor')
            ), ',') INTO sql_column;

        EXECUTE format('INSERT INTO %I.%I (%s) SELECT %s FROM %I.%I WHERE "Action" <> $2 AND "ValidFrom" < $1 AND "ValidTo" >= $1', partition_name, current_table, sql_column, sql_column, partition_name, current_audit_table) USING instant, 'I';

        IF EXISTS (SELECT 1 FROM information_schema.columns AS c WHERE c.table_schema = partition_name AND c.table_name = current_audit_table AND c.column_name = 'Iid') THEN
            EXECUTE format('DELETE FROM %I.%I AS replayed WHERE replayed."Action" = ''I'' AND replayed."ValidFrom" = $1 AND EXISTS (SELECT 1 FROM %I.%I AS original WHERE original."Iid" = replayed."Iid" AND original."Action" = ''I'' AND original."ValidTo" = ''infinity'' AND original."ValidFrom" < $1)', partition_name, current_audit_table, partition_name, current_audit_table) USING transaction_instant;
        END IF;
    END LOOP;
END $BODY$;
