# Rebuild with the project-local SDK, offline package cache and Godot 4.8 .NET.
param([switch]$Stage)
. "$PSScriptRoot\Environment.ps1"
$ErrorActionPreference = 'Stop'
$release = Join-Path $root 'play'
if($Stage){$release=Join-Path $work 'staging'}
$program = Join-Path $release 'Africa by Rail.exe'
$headless = Join-Path $engineDir 'Godot_v4.8-stable_mono_win64.exe'
$log = Join-Path $work 'windows-build.log'
$maps=@('ground.bin','cover.bin','network.bin','network_main.bin','buildings.idx','buildings.bin','urban.idx','urban.bin','places.tsv','corridors.bin','GROUND.txt','NETWORK.txt','CORRIDORS.txt')
if(!$Stage -or (Test-Path -LiteralPath "$project\data\signals.tsv")){$maps+='signals.tsv'}
foreach($file in $maps){
    if(!(Test-Path -LiteralPath "$project\data\$file")){throw "Missing map component $file"}
}
if(!$Stage -and (Get-Item "$project\data\network.bin").Length -lt 90000000){
    throw 'Full Africa archive required for installation. Use -Stage for a country test.'
}
if ((Get-Process -Name 'Africa by Rail' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $program })) {
    throw 'Close the running game before rebuilding.'
}
New-Item -ItemType Directory -Force -Path $release,"$release\data","$release\licenses" | Out-Null
$arguments=@('--headless','--path',('"{0}"' -f $project),'--log-file',('"{0}"' -f $log),'--export-release','"Windows Desktop"',('"{0}"' -f $program))
$exporter=Start-Process -FilePath $headless -WorkingDirectory $project -WindowStyle Hidden -ArgumentList $arguments -PassThru
if (-not $exporter.WaitForExit(420000)) {throw 'Build timeout'}
if ($exporter.ExitCode -ne 0 -or (Select-String -Path $log -Pattern 'ERROR:|error (CS|NU|MSB)[0-9]+' -Quiet)) {
    Get-Content -LiteralPath $log -Tail 45
    throw 'Export reported errors.'
}
foreach ($file in @('Africa by Rail.exe','Africa by Rail.pck','data_AfricaRail_windows_x86_64\AfricaRail.dll','data_AfricaRail_windows_x86_64\coreclr.dll')){
    if(-not (Test-Path -LiteralPath (Join-Path $release $file))) {throw "Missing $file"}
}
foreach($file in @('CREDITS.txt','world.json','terrain.bin')){
    Copy-Item -LiteralPath "$project\data\$file" -Destination "$release\data\$file" -Force
    if(-not(Select-String -Path $log -Pattern "res://data/$file" -SimpleMatch -Quiet)){ throw "Missing game content $file" }
}
# The large historical files are seekable companions outside the main PCK.
foreach($file in $maps){
    $from=Get-Item -LiteralPath "$project\data\$file"
    $to=Join-Path "$release\data" $file
    if(!(Test-Path -LiteralPath $to) -or (Get-Item -LiteralPath $to).LastWriteTimeUtc -ne $from.LastWriteTimeUtc -or (Get-Item -LiteralPath $to).Length -ne $from.Length){
        Copy-Item -LiteralPath $from.FullName -Destination $to -Force
    }
    if((Get-Item -LiteralPath $to).Length -ne $from.Length){throw "Map copy failed for $file"}
}
Copy-Item -LiteralPath "$env:DOTNET_ROOT\LICENSE.txt" -Destination "$release\licenses\dotnet-LICENSE.txt" -Force
Copy-Item -LiteralPath "$env:DOTNET_ROOT\ThirdPartyNotices.txt" -Destination "$release\licenses\dotnet-ThirdPartyNotices.txt" -Force
Copy-Item -LiteralPath "$PSScriptRoot\release\How to play.txt" -Destination $release -Force
Copy-Item -LiteralPath "$PSScriptRoot\release\Godot-LICENSE.txt","$PSScriptRoot\release\Godot-COPYRIGHT.txt" -Destination "$release\licenses" -Force
Get-Item -LiteralPath $program,"$release\Africa by Rail.pck","$release\data_AfricaRail_windows_x86_64\AfricaRail.dll" | Select-Object FullName,Length,LastWriteTime
