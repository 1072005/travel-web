param([Parameter(Mandatory)][string]$Source)
# Only run on a new Compose project with empty volumes.
$ErrorActionPreference='Stop'
if(!(Test-Path "$Source/complete") -or !(Test-Path "$Source/images")){throw 'Incomplete backup'}
if(docker compose ps -aq api){throw 'Use a new Compose project'}
function Invoke-Compose {docker compose @args; if($LASTEXITCODE){throw 'Compose operation failed'}}
Invoke-Compose up -d --wait sqlserver
Invoke-Compose cp "$Source/travel.bak" sqlserver:/var/opt/mssql/data/restore.bak
"IF DB_ID('Travel') IS NOT NULL THROW 50000, 'Database already exists', 1; RESTORE DATABASE [Travel] FROM DISK='/var/opt/mssql/data/restore.bak' WITH CHECKSUM;" | docker compose exec -T sqlserver sh -c 'SQLCMDPASSWORD=$MSSQL_SA_PASSWORD /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b'
if($LASTEXITCODE){throw 'SQL restore failed'}
Invoke-Compose run --rm --no-deps -v "$($Source):/backup:ro" --entrypoint sh api -c 'cp -r /backup/images/. /images/'
Invoke-Compose up -d --wait
