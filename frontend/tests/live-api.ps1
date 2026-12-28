$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot '../../backend')
$binary = Resolve-Path 'src/HomeVision.WebApi/bin/Debug/net10.0/HomeVision.WebApi.dll'
if (Get-NetTCPConnection -LocalPort 5000 -State Listen -ErrorAction SilentlyContinue) {throw 'Port 5000 is occupied'}
$env:POSTGRES_PASSWORD=[Guid]::NewGuid().ToString('N')
$env:JWT_KEY=[Guid]::NewGuid().ToString('N')+[Guid]::NewGuid().ToString('N')
$env:POSTGRES_PORT='55432'
$env:POSTGRES_DB='homevision'
$env:POSTGRES_USER='homevision'
$env:COMPOSE_DISABLE_ENV_FILE='1'
$project='hvcheck'+[Guid]::NewGuid().ToString('N').Substring(0,8)
$files=@('-p',$project,'-f','docker-compose.yml','-f','docker-compose.dev.yml')
try {
docker compose @files up -d --wait postgres
if($LASTEXITCODE){throw 'Database not available'}
$env:ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=55432;Database=homevision;Username=homevision;Password=$env:POSTGRES_PASSWORD;GSS Encryption Mode=Disable"
$env:Database__MigrateOnStartup='true'
$env:Jwt__Key=$env:JWT_KEY
$env:Jwt__Issuer='HomeVision'
$env:Jwt__Audience='HomeVisionClients'
$env:Jwt__ExpireMinutes='60'
$env:Cors__Origins__0='http://localhost:5173'
$env:App__FrontendBaseUrl='http://localhost:5173'
$env:ASPNETCORE_ENVIRONMENT='LocalCheck'
$env:DOTNET_ENVIRONMENT='LocalCheck'
$env:ASPNETCORE_URLS='http://localhost:5000'
$env:Logging__LogLevel__Default='Warning'
Push-Location (Split-Path $binary)
try {dotnet $binary} finally {Pop-Location}
} finally {
docker compose @files stop postgres
}