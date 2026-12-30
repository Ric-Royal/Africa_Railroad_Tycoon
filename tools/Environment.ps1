$ErrorActionPreference = 'Stop'
$root = 'E:\Africa_Railroad_Tycoon'
if(!(Test-Path -LiteralPath "$root\game\project.godot" -PathType Leaf)){
    throw 'The Africa by Rail workspace on drive E is unavailable.'
}
# A caller may have used an old directory link on D. Resolve tools, builds
# and relative data paths on E before launching any child processes.
Set-Location -LiteralPath $root
$work = "$root\.build"
$project = "$root\game"
$engineDir = "$work\Godot_v4.8-stable_mono_win64"
$engine = "$engineDir\Godot_v4.8-stable_mono_win64_console.exe"
if(!(Test-Path -LiteralPath "$engineDir\_sc_") -or !(Test-Path -LiteralPath "$work\sdk\dotnet.exe")){
    throw 'Portable Godot and the project SDK on E are required.'
}
foreach($path in @($root,$work,$project,"$root\play","$root\play\Saves","$work\temp","$work\home","$work\packages","$work\cache","$work\downloads")){
    if(!(Test-Path -LiteralPath $path)){New-Item -ItemType Directory -Path $path -Force|Out-Null}
    if((Get-Item -Force -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint){
        throw "Redirected development path $path. Keep the game on E."
    }
}
$env:DOTNET_ROOT = "$work\sdk"
if(!$env:Path.StartsWith("$env:DOTNET_ROOT;")){$env:Path = "$env:DOTNET_ROOT;$env:Path"}
$env:DOTNET_CLI_HOME = "$work\home"
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
$env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = "$work\cache\dotnet"
$env:NUGET_PACKAGES = "$work\packages"
$env:NUGET_HTTP_CACHE_PATH = "$work\cache\nuget-http"
$env:NUGET_PLUGINS_CACHE_PATH = "$work\cache\nuget-plugins"
$env:NUGET_SCRATCH = "$work\temp\nuget"
$env:MSBUILDUSEREXTENSIONSPATH = "$work\home\MSBuild"
$env:MSBUILDDISABLENODEREUSE = '1'
$env:PIP_CACHE_DIR = "$work\cache\pip"
$env:PYTHONPYCACHEPREFIX = "$work\cache\pycache"
$env:PYTHONUSERBASE = "$work\home\python"
$env:npm_config_cache = "$work\cache\npm"
$env:npm_config_prefix = "$work\home\npm"
$env:XDG_CACHE_HOME = "$work\cache"
$env:AFRICA_RAIL_DOWNLOADS = "$work\downloads"
$env:TMP = "$work\temp"
$env:TEMP = $env:TMP
$env:TMPDIR = $env:TMP
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
