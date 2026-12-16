param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference='Stop'
if(Test-Path $Destination){throw 'Choose a new private directory outside the repository'}
$dir=(New-Item -ItemType Directory -Path $Destination).FullName
if($dir.StartsWith((Get-Location).Path,[StringComparison]::OrdinalIgnoreCase)){throw 'Use external storage'}
function Invoke-Compose {docker compose @args; if($LASTEXITCODE){throw 'Compose operation failed'}}
Invoke-Compose stop api
try{
  "BACKUP DATABASE [Travel] TO DISK='/var/opt/mssql/data/travel.bak' WITH INIT,CHECKSUM; RESTORE VERIFYONLY FROM DISK='/var/opt/mssql/data/travel.bak' WITH CHECKSUM;" | docker compose exec -T sqlserver sh -c 'SQLCMDPASSWORD=$MSSQL_SA_PASSWORD /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b'
  if($LASTEXITCODE){throw 'SQL backup failed'}
  Invoke-Compose cp sqlserver:/var/opt/mssql/data/travel.bak "$dir/travel.bak"
  Invoke-Compose cp api:/images "$dir/images"
  Set-Content -Path "$dir/complete" -Value (Get-Date -Format o)
}finally{
  Invoke-Compose start api
}
