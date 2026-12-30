# Compile the service traces off to the side, then replace only the named
# project assets. User saves and the installed application are untouched.
param([string]$Directory)
. "$PSScriptRoot\Environment.ps1"
if(-not $Directory){$Directory=Join-Path $work 'geonet\africa'}
$source=(Resolve-Path -LiteralPath $Directory).Path
if([IO.Path]::GetPathRoot($source) -ne 'E:\'){throw 'Stage updated map data on E first.'}
$expected=@('network.bin','network_main.bin','buildings.idx','buildings.bin','urban.idx','urban.bin','places.tsv','signals.tsv','NETWORK.txt')
foreach($name in $expected){
    $item=Get-Item -LiteralPath (Join-Path $source $name)
    if($item.Length -eq 0){throw "Empty network component $name"}
}
$network=Join-Path $source 'network.bin'
if((Get-Item -LiteralPath $network).Length -lt 90000000){throw 'Expected the continent archive'}
$env:OPENBLAS_NUM_THREADS='2'
$env:OMP_NUM_THREADS='2'
python -B -u "$PSScriptRoot\world\trace.py" --network $network --output $source
if($LASTEXITCODE -ne 0){throw 'Matching freight corridors failed'}
$expected+=@('corridors.bin','CORRIDORS.txt')
foreach($name in $expected){
    $from=Join-Path $source $name
    $to=Join-Path "$project\data" $name
    if($from -ne $to){
        Copy-Item -LiteralPath $from -Destination $to -Force
        if((Get-FileHash -LiteralPath $from).Hash -ne (Get-FileHash -LiteralPath $to).Hash){throw "Atlas copy differs: $name"}
    }
}
Get-Content -LiteralPath "$project\data\CORRIDORS.txt" -TotalCount 1
Get-ChildItem -LiteralPath "$project\data" -File | Format-Table Name,Length
