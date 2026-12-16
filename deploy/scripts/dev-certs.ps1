$ErrorActionPreference='Stop'
if (!(Test-Path .env)) { throw 'Configure .env first' }
$env:CERT_PASSWORD=((Get-Content .env | Where-Object {$_ -match '^CERT_PASSWORD='}) -split '=',2)[1]
if (!$env:CERT_PASSWORD) {throw 'Missing CERT_PASSWORD'}
$openssl=if(Test-Path 'C:/Program Files/Git/usr/bin/openssl.exe'){'C:/Program Files/Git/usr/bin/openssl.exe'}else{'openssl'}
foreach ($name in 'signing','encryption','tls') {
  $dir=if($name -eq 'tls'){'deploy/tls'}else{'deploy/certs'}
  New-Item -ItemType Directory -Force -Path $dir | Out-Null
  if(Test-Path "$dir/$name.pfx"){throw 'Certificate already exists'}
  if($name -eq 'tls' -and ((Test-Path "$dir/privkey.pem") -or (Test-Path "$dir/fullchain.pem"))){throw 'TLS files exist'}
  $key="$dir/$name.key"
  $crt="$dir/$name.pem"
  & $openssl req -x509 -nodes -newkey rsa:3072 -keyout $key -out $crt -subj /CN=localhost -addext 'subjectAltName=DNS:localhost' -days 30
  if($LASTEXITCODE){throw 'OpenSSL failed'}
  if($name -eq 'tls'){
    Move-Item -LiteralPath $key -Destination "$dir/privkey.pem"
    Move-Item -LiteralPath $crt -Destination "$dir/fullchain.pem"
  }else{
    & $openssl pkcs12 -export -inkey $key -in $crt -out "$dir/$name.pfx" -passout env:CERT_PASSWORD
    if($LASTEXITCODE){throw 'PKCS12 failed'}
    Remove-Item -LiteralPath $key,$crt
  }
}
