-- Database user for the CI identity that applies EF Core migrations (the `migrate` job in
-- .github/workflows/deploy.yml). Committed, no secrets. Re-runnable: every step checks first.
--
-- Run against sqldb-zgloszenia-mvp as the Entra admin, only after the user's approval
-- (identity and RBAC change). The command sequence is in context/deployment/runbook.md.
--
-- The CI identity gets DDL rights (create tables, write __EFMigrationsHistory). The app
-- identity [ca-zgloszenia-api-mvp] stays on db_datareader and db_datawriter only.

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'gh-zgloszenia-deploy-mvp')
    CREATE USER [gh-zgloszenia-deploy-mvp] FROM EXTERNAL PROVIDER;
-- If this fails with "Principal could not be resolved", replace the line above with:
--  CREATE USER [gh-zgloszenia-deploy-mvp] FROM EXTERNAL PROVIDER
--      WITH OBJECT_ID = 'ed943472-1384-466a-aeb5-cb0395ca2446';   -- service principal object id
GO

-- ALTER ROLE ... ADD MEMBER is a no-op when the user is already a member, so re-runs are safe.
ALTER ROLE db_ddladmin ADD MEMBER [gh-zgloszenia-deploy-mvp];
ALTER ROLE db_datareader ADD MEMBER [gh-zgloszenia-deploy-mvp];
ALTER ROLE db_datawriter ADD MEMBER [gh-zgloszenia-deploy-mvp];
GO

-- Verify: expect three rows (db_datareader, db_datawriter, db_ddladmin).
SELECT r.name AS role_name, m.name AS member_name
FROM sys.database_role_members AS drm
JOIN sys.database_principals AS r ON r.principal_id = drm.role_principal_id
JOIN sys.database_principals AS m ON m.principal_id = drm.member_principal_id
WHERE m.name = N'gh-zgloszenia-deploy-mvp'
ORDER BY r.name;
GO
