-- The dedicated audit API login can check the live workspace administrator assignment
-- in the same read snapshot as the journal. It cannot change membership or audit rows.
GRANT USAGE ON SCHEMA workspace_directory TO opengeoforge_audit_api;
GRANT SELECT (workspace_id, state) ON workspace_directory.workspaces TO opengeoforge_audit_api;
GRANT SELECT (workspace_id, role, issuer, subject, identity_key)
    ON workspace_directory.members TO opengeoforge_audit_api;
GRANT EXECUTE ON FUNCTION workspace_directory.member_identity_key(text, text) TO opengeoforge_audit_api;
