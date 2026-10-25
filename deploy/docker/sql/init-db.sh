#!/bin/bash
# Creates the Umbraco database and its app login. Safe to re-run.
set -euo pipefail

sa_password="$(cat /run/secrets/sql_sa_password)"
app_password="$(cat /run/secrets/sql_app_password)"

/opt/mssql-tools18/bin/sqlcmd -C -b -S sql -U sa -P "$sa_password" \
  -v DbName="$DB_NAME" AppLogin="$APP_LOGIN" AppPassword="$app_password" \
  -Q "
SET NOCOUNT ON;
IF DB_ID(N'\$(DbName)') IS NULL CREATE DATABASE [\$(DbName)];
IF SUSER_ID(N'\$(AppLogin)') IS NULL
  CREATE LOGIN [\$(AppLogin)] WITH PASSWORD = N'\$(AppPassword)', CHECK_POLICY = ON, DEFAULT_DATABASE = [\$(DbName)];
ELSE
  ALTER LOGIN [\$(AppLogin)] WITH PASSWORD = N'\$(AppPassword)';
EXEC (N'USE [\$(DbName)];
  IF USER_ID(N''\$(AppLogin)'') IS NULL CREATE USER [\$(AppLogin)] FOR LOGIN [\$(AppLogin)];
  ALTER ROLE db_owner ADD MEMBER [\$(AppLogin)];');
PRINT 'Database and app login ready.';
"
