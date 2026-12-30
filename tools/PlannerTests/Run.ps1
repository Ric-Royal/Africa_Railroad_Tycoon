param([string]$Archive="")

. "$PSScriptRoot\..\Environment.ps1"
if(-not $Archive){$Archive="$project\data"}
if(!(Test-Path -LiteralPath "$Archive\network_main.bin")){throw "Missing railway and road archive in $Archive"}
# Reuse the actual archive reader without starting the game or a window.
$reader=Get-Content -Raw -LiteralPath "$project\Archive.cs"
$offset=$reader.IndexOf("internal sealed class Neighbourhood")
if($offset -lt 0){throw "Could not locate RoadTiles in Archive.cs"}
New-Item -Path "$PSScriptRoot\obj" -ItemType Directory -Force | Out-Null
Set-Content -LiteralPath "$PSScriptRoot\obj\RoadTiles.cs" -Value $reader.Substring(0,$offset) -Encoding UTF8
dotnet run --project "$PSScriptRoot\PlannerTests.csproj" --configuration Release "-p:GodotSharpPath=$engineDir\GodotSharp\Api\Debug\GodotSharp.dll" -- "$Archive" "$project\data\ground.bin"
if($LASTEXITCODE -ne 0){throw "Planner tests failed."}
