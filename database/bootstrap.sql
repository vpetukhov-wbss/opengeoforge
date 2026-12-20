-- Development/CI cluster administration only; application processes never run this.
\getenv migration_password MIGRATION_PASSWORD
\getenv app_writer_password APP_WRITER_PASSWORD
\getenv render_reader_password RENDER_READER_PASSWORD
\getenv query_reader_password QUERY_READER_PASSWORD
\getenv workspace_directory_password WORKSPACE_DIRECTORY_PASSWORD
\getenv audit_api_password AUDIT_API_PASSWORD
BEGIN;
SET LOCAL lock_timeout = '10s';
SELECT pg_advisory_xact_lock(684319001);

-- Existing passwords are deliberately preserved. This is not a rotation mechanism.
SELECT format('CREATE ROLE opengeoforge_migrator LOGIN NOINHERIT PASSWORD %L', :'migration_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'opengeoforge_migrator') \gexec
SELECT format('CREATE ROLE opengeoforge_app_writer LOGIN NOINHERIT PASSWORD %L', :'app_writer_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'opengeoforge_app_writer') \gexec
SELECT format('CREATE ROLE opengeoforge_render_reader LOGIN NOINHERIT PASSWORD %L', :'render_reader_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'opengeoforge_render_reader') \gexec
SELECT format('CREATE ROLE opengeoforge_query_reader LOGIN NOINHERIT PASSWORD %L', :'query_reader_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'opengeoforge_query_reader') \gexec
SELECT format('CREATE ROLE opengeoforge_workspace_directory LOGIN INHERIT PASSWORD %L', :'workspace_directory_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'opengeoforge_workspace_directory') \gexec
SELECT format('CREATE ROLE opengeoforge_audit_api LOGIN INHERIT PASSWORD %L', :'audit_api_password')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'opengeoforge_audit_api') \gexec
SELECT 'CREATE ROLE opengeoforge_audit_writer NOLOGIN NOINHERIT'
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'opengeoforge_audit_writer') \gexec
SELECT 'CREATE ROLE opengeoforge_audit_reader NOLOGIN NOINHERIT'
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'opengeoforge_audit_reader') \gexec

ALTER ROLE opengeoforge_migrator NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
ALTER ROLE opengeoforge_app_writer NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
ALTER ROLE opengeoforge_render_reader NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
ALTER ROLE opengeoforge_query_reader NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
ALTER ROLE opengeoforge_workspace_directory INHERIT NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
ALTER ROLE opengeoforge_audit_api LOGIN INHERIT NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
ALTER ROLE opengeoforge_audit_api SET default_transaction_read_only = on;
ALTER ROLE opengeoforge_audit_api SET search_path = pg_catalog;
ALTER ROLE opengeoforge_audit_writer NOLOGIN NOINHERIT NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
ALTER ROLE opengeoforge_audit_reader NOLOGIN NOINHERIT NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
ALTER ROLE opengeoforge_query_reader SET search_path = pg_catalog, public;
ALTER ROLE opengeoforge_query_reader SET default_transaction_read_only = on;
ALTER ROLE opengeoforge_query_reader SET statement_timeout = '2s';
ALTER ROLE opengeoforge_query_reader SET lock_timeout = '500ms';
ALTER ROLE opengeoforge_migrator SET search_path = pg_catalog, public;
ALTER ROLE opengeoforge_app_writer SET search_path = pg_catalog, public;
ALTER ROLE opengeoforge_render_reader SET search_path = pg_catalog, public;
ALTER ROLE opengeoforge_workspace_directory SET search_path = pg_catalog;
ALTER ROLE opengeoforge_app_writer SET statement_timeout = '30s';
ALTER ROLE opengeoforge_render_reader SET statement_timeout = '30s';

REVOKE ALL ON DATABASE opengeoforge FROM PUBLIC;
GRANT CONNECT ON DATABASE opengeoforge TO opengeoforge_migrator,
    opengeoforge_app_writer, opengeoforge_render_reader, opengeoforge_query_reader, opengeoforge_workspace_directory;
GRANT CONNECT ON DATABASE opengeoforge TO opengeoforge_audit_api;
GRANT opengeoforge_audit_reader TO opengeoforge_audit_api;
GRANT opengeoforge_audit_writer TO opengeoforge_workspace_directory;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
CREATE EXTENSION IF NOT EXISTS postgis;

CREATE SCHEMA IF NOT EXISTS migrations AUTHORIZATION opengeoforge_migrator;
CREATE SCHEMA IF NOT EXISTS features AUTHORIZATION opengeoforge_migrator;
CREATE SCHEMA IF NOT EXISTS rendering AUTHORIZATION opengeoforge_migrator;
CREATE SCHEMA IF NOT EXISTS api_reference AUTHORIZATION opengeoforge_migrator;
CREATE SCHEMA IF NOT EXISTS administrative_audit AUTHORIZATION opengeoforge_migrator;
CREATE SCHEMA IF NOT EXISTS workspace_directory AUTHORIZATION opengeoforge_migrator;
REVOKE ALL ON SCHEMA migrations, features, rendering, api_reference, administrative_audit, workspace_directory FROM PUBLIC;
GRANT USAGE ON SCHEMA features TO opengeoforge_app_writer;
GRANT USAGE ON SCHEMA rendering TO opengeoforge_render_reader;
GRANT USAGE ON SCHEMA api_reference TO opengeoforge_query_reader;
-- No automatic grants to future tables/views: every publication is explicit.
ALTER DEFAULT PRIVILEGES FOR ROLE opengeoforge_migrator REVOKE EXECUTE ON FUNCTIONS FROM PUBLIC;
COMMIT;
